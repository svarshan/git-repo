using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Threading;
using Path=System.IO.Path;
namespace MoOLVa {
sealed class Dial:FrameworkElement {
 public static readonly DependencyProperty ValueProperty=DependencyProperty.Register("Value",typeof(double),typeof(Dial),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
 public double Value{get=>(double)GetValue(ValueProperty);set=>SetValue(ValueProperty,value);}
 public bool Available; public Color Hue; public Brush Ink,Muted; public string Unit="%";
 public Dial(){Height=125;MinWidth=130;SnapsToDevicePixels=true;}
 public void Set(double? x,bool animate){Available=x.HasValue;var target=Math.Max(0,Math.Min(100,x??0));if(animate)BeginAnimation(ValueProperty,new DoubleAnimation(Value,target,TimeSpan.FromMilliseconds(550)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});else{BeginAnimation(ValueProperty,null);Value=target;}InvalidateVisual();}
 void Label(DrawingContext dc,string text,double size,Brush brush,double y,bool bold){
  var ft=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
  dc.DrawText(ft,new Point((ActualWidth-ft.Width)/2,y));
 }
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);double w=ActualWidth,h=ActualHeight;if(w<10||h<10)return;
  double r=Math.Min(w*.45,h*.55);var c=new Point(w/2,h*.57);
  var glow=new RadialGradientBrush();glow.GradientStops.Add(new GradientStop(Color.FromArgb(86,Hue.R,Hue.G,Hue.B),0));glow.GradientStops.Add(new GradientStop(Color.FromArgb(0,Hue.R,Hue.G,Hue.B),1));
  dc.DrawEllipse(glow,null,new Point(c.X,c.Y+8),r*1.3,36);
  for(int i=0;i<43;i++){double f=i/42d,a=(140+260*f)*Math.PI/180;bool on=Available&&f<=Value/100;
   var color=on?Color.FromRgb((byte)(Hue.R+(255-Hue.R)*f*.28),(byte)(Hue.G+(255-Hue.G)*f*.28),(byte)(Hue.B+(255-Hue.B)*f*.28)):Color.FromArgb(72,144,157,189);
   var p=new Pen(new SolidColorBrush(color),on?2.7:1.55){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
   double inner=r*(i%7==0?.79:.85);dc.DrawLine(p,new Point(c.X+inner*Math.Cos(a),c.Y+inner*Math.Sin(a)),new Point(c.X+r*Math.Cos(a),c.Y+r*Math.Sin(a)));
  }
  Label(dc,Available?Math.Round(Value).ToString("0")+Unit:"—",Math.Min(30,r*.58),Ink,c.Y-23,true);
  Label(dc,Available?"нагрузка":"нет данных",11,Muted,c.Y+14,false);
 }
}
sealed class LiveStats {
 [StructLayout(LayoutKind.Sequential)] struct FT{public uint Low,High;public ulong V=>((ulong)High<<32)|Low;}
 [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FT idle,out FT kernel,out FT user);
 [StructLayout(LayoutKind.Sequential)] class Mem {public uint Length=(uint)Marshal.SizeOf(typeof(Mem));public uint Load;public ulong Total,Available,Page,PageAvailable,Virtual,VirtualAvailable,Extended;}
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalMemoryStatusEx([In,Out] Mem m);
 ulong lastIdle,lastTotal; bool first=true;
 public double? Cpu,Memory,Gpu; public long RamTotal,RamFree;public string CpuName="Процессор",GpuName="Графический адаптер",GpuDetail="Счётчик 3D";
 public double? NetDown,NetUp;long lastRx,lastTx;DateTime netAt;
 public void Fast(){
  FT i,k,u;if(GetSystemTimes(out i,out k,out u)){ulong total=k.V+u.V;if(!first&&total>lastTotal&&i.V>=lastIdle){Cpu=100*(1-(double)(i.V-lastIdle)/(total-lastTotal));}lastIdle=i.V;lastTotal=total;first=false;}
  var m=new Mem();if(GlobalMemoryStatusEx(m)){Memory=m.Load;RamTotal=(long)m.Total;RamFree=(long)m.Available;}
  try{long rx=0,tx=0;foreach(var n in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)){var st=n.GetIPv4Statistics();rx+=st.BytesReceived;tx+=st.BytesSent;}var now=DateTime.UtcNow;
   if(netAt!=default(DateTime)&&rx>=lastRx&&tx>=lastTx){double dt=(now-netAt).TotalSeconds;if(dt>0){NetDown=(rx-lastRx)/dt;NetUp=(tx-lastTx)/dt;}}
   lastRx=rx;lastTx=tx;netAt=now;
  }catch{NetDown=NetUp=null;}
 }
 static List<Dictionary<string,string>> Wmi(string scope,string query,params string[] fields){
  var list=new List<Dictionary<string,string>>();try{using(var q=new ManagementObjectSearcher(scope,query)){q.Options.Timeout=TimeSpan.FromSeconds(4);using(var rows=q.Get())foreach(ManagementObject row in rows){using(row){var d=new Dictionary<string,string>();foreach(var key in fields)try{d[key]=Convert.ToString(row[key]);}catch{d[key]="";}list.Add(d);}}}}catch{}return list;
 }
 public static string Names(string query){return String.Join(" / ",Wmi(@"root\cimv2",query,"Name").Select(d=>d["Name"]).Where(s=>!String.IsNullOrWhiteSpace(s)).Distinct());}
 public static double? GpuLoad(){
  var r=Wmi(@"root\cimv2","SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine","Name","UtilizationPercentage");
  if(r.Count==0)return null;double sum=0;bool ok=false;foreach(var d in r.Where(d=>d["Name"].IndexOf("engtype_3D",StringComparison.OrdinalIgnoreCase)>=0)){double v;if(double.TryParse(d["UtilizationPercentage"],NumberStyles.Any,CultureInfo.InvariantCulture,out v)){sum+=v;ok=true;}}return ok?Math.Min(100,sum):(double?)null;
 }
 public static List<Dictionary<string,string>> CoreLoads()=>Wmi(@"root\cimv2","SELECT Name,PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor","Name","PercentProcessorTime");
 public static List<Dictionary<string,string>> Physical()=>Wmi(@"root\Microsoft\Windows\Storage","SELECT DeviceId,FriendlyName,MediaType,BusType,HealthStatus,Size,FirmwareVersion FROM MSFT_PhysicalDisk","DeviceId","FriendlyName","MediaType","BusType","HealthStatus","Size","FirmwareVersion");
 public static List<Dictionary<string,string>> Reliability()=>Wmi(@"root\Microsoft\Windows\Storage","SELECT DeviceId,Temperature,Wear,PowerOnHours,ReadErrorsTotal,WriteErrorsTotal FROM MSFT_StorageReliabilityCounter","DeviceId","Temperature","Wear","PowerOnHours","ReadErrorsTotal","WriteErrorsTotal");
}
partial class Shell {
 LiveStats live=new LiveStats(); DispatcherTimer liveTimer; bool gpuBusy,namesLoaded,closed;int liveTick;Dial cpuDial,ramDial,gpuDial,diskDial;TextBlock cpuText,ramText,gpuText,netText,diskText,liveText;StackPanel dashPanel;
 Brush AuroraBackground(){
  if(theme==1)return new LinearGradientBrush(Color.FromRgb(241,246,252),Color.FromRgb(224,233,248),40);
  if(theme==2)return Brushes.Black;
  var b=new LinearGradientBrush();b.StartPoint=new Point(0,0);b.EndPoint=new Point(1,1);
  b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#080C18"),0));b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#12192D"),.48));b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#241936"),1));return b;
 }
 Brush Glass(string accentColor){
  if(theme==1)return new LinearGradientBrush(Colors.White,Color.FromRgb(232,239,250),25);
  if(theme==2)return B("#101014");
  var c=accentColor.StartsWith("#")?(Color)ColorConverter.ConvertFromString(accentColor):Color.FromRgb(120,147,190);
  var b=new LinearGradientBrush();b.StartPoint=new Point(0,0);b.EndPoint=new Point(1,1);
  b.GradientStops.Add(new GradientStop(Color.FromRgb(24,30,46),0));b.GradientStops.Add(new GradientStop(Color.FromRgb(18,23,37),.68));b.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(18+c.R*.12),(byte)(22+c.G*.12),(byte)(37+c.B*.12)),1));return b;
 }
 Border Frost(UIElement e,string tint,int pad=18){
  var p=Panel(e,pad);p.Background=Glass(tint);p.CornerRadius=new CornerRadius(17);p.BorderBrush=theme==1?B("#D1DCEB"):new SolidColorBrush(Color.FromArgb(45,180,197,225));return p;
 }
 TextBlock Icon(string glyph,string color,double size=17){var t=T(glyph,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;}
 Border Emblem(string glyph,string hue){return new Border{Child=Icon(glyph,hue,18),Width=38,Height=38,Padding=new Thickness(10),CornerRadius=new CornerRadius(11),Background=theme==1?B("#DFE7F5"):new SolidColorBrush(Color.FromArgb(26,190,209,255)),HorizontalAlignment=HorizontalAlignment.Left};}
 void InitLive(){
  if(liveTimer!=null)return;
  live.Fast();liveTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.2)};
  liveTimer.Tick+=(a,e)=>{if((tab!=0&&tab!=11)||closed)return;live.Fast();UpdateLive();if(++liveTick%5==1)SlowLive();};liveTimer.Start();SlowLive();
 }
 async void SlowLive(){
  if(gpuBusy||closed)return;gpuBusy=true;
  try{bool names=!namesLoaded;var values=await Task.Run(()=>new{CPU=names?LiveStats.Names("SELECT Name FROM Win32_Processor"):"",GPU=names?LiveStats.Names("SELECT Name FROM Win32_VideoController"):"",Load=LiveStats.GpuLoad(),Cores=LiveStats.CoreLoads()});
   if(closed)return;if(names){if(values.CPU!="")live.CpuName=values.CPU;if(values.GPU!="")live.GpuName=values.GPU;namesLoaded=true;}live.Gpu=values.Load;UpdateLive();if(tab==11&&coreRows!=null){coreRows.Children.Clear();foreach(var r in values.Cores.Where(r=>val(r,"Name")!="_Total").Take(32)){double v;if(!double.TryParse(val(r,"PercentProcessorTime"),out v))continue;var row=new DockPanel();var label=T("Поток "+val(r,"Name"),font-1,"muted");label.Width=95;DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);var pct=T(v.ToString("0")+"%",font-1,"ink");pct.Width=42;DockPanel.SetDock(pct,Dock.Right);row.Children.Add(pct);row.Children.Add(Bar(v/100,"#43BEFF"));coreRows.Children.Add(row);}if(coreRows.Children.Count==0)coreRows.Children.Add(T("Счётчик отдельных ядер недоступен",font,"muted"));}
  }catch{}finally{gpuBusy=false;}
 }
 void UpdateLive(){
  if((tab!=0&&tab!=11)||cpuDial==null)return;
  liveText.Text="Обновлено "+DateTime.Now.ToString("HH:mm:ss");
  cpuText.Text=live.CpuName;cpuDial.Set(live.Cpu,anim);
  ramText.Text=live.RamTotal>0?Theme.Size(live.RamTotal-live.RamFree)+" / "+Theme.Size(live.RamTotal):"Нет данных";ramDial.Set(live.Memory,anim);
  gpuText.Text=live.GpuName;gpuDial.Set(live.Gpu,anim);
  long total=0,free=0;foreach(var d in Drives())try{total+=d.TotalSize;free+=d.TotalFreeSpace;}catch{}
  diskText.Text=Theme.Size(free)+" свободно";diskDial.Set(total>0?100d*(total-free)/total:(double?)null,anim);
  netText.Text="↓ "+(live.NetDown.HasValue?Theme.Size((long)live.NetDown.Value)+"/с":"—")+"     ↑ "+(live.NetUp.HasValue?Theme.Size((long)live.NetUp.Value)+"/с":"—");
 }
 Border LiveCard(string name,string icon,string hue,string desc,out Dial d,out TextBlock info,Action open){
  var heading=new DockPanel();var emblem=Emblem(icon,hue);DockPanel.SetDock(emblem,Dock.Left);heading.Children.Add(emblem);var title=T(name,font+3,"ink",true);title.Margin=new Thickness(10,0,0,0);heading.Children.Add(title);
  info=T(desc,font-1,"muted");info.TextTrimming=TextTrimming.CharacterEllipsis;info.TextWrapping=TextWrapping.Wrap;info.MaxHeight=font*3;info.Margin=new Thickness(0,8,0,8);
  info.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("Text"){Source=info});
  d=new Dial{Hue=(Color)ColorConverter.ConvertFromString(hue),Ink=B("ink"),Muted=B("muted"),Height=135,MinWidth=105};
  var footer=Btn("Подробнее  ›",open,false);footer.HorizontalAlignment=HorizontalAlignment.Left;footer.Padding=new Thickness(9,5,9,5);footer.Margin=new Thickness(0);
  if((ActualWidth>0?ActualWidth:Width)*100/zoom<880)return Frost(Stack(heading,info,d,footer),hue,11);
  var labels=Stack(heading,info,footer);labels.VerticalAlignment=VerticalAlignment.Center;
  var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.08,GridUnitType.Star)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  g.Children.Add(labels);Grid.SetColumn(d,1);g.Children.Add(d);return Frost(g,hue,14);
 }
 void Dashboard(){
  dashPanel=content;
  var header=new DockPanel{Margin=new Thickness(0,0,8,14)};
  liveText=T("Подключаю счётчики…",12,"muted");DockPanel.SetDock(liveText,Dock.Right);header.Children.Add(liveText);
  header.Children.Add(T("Состояние компьютера",font+9,"ink",true));content.Children.Add(header);
  var metrics=new UniformGrid{Columns=2};
  metrics.Children.Add(LiveCard("Процессор","\uE950","#43BEFF","Процессор",out cpuDial,out cpuText,()=>Select(11)));
  metrics.Children.Add(LiveCard("Память","\uE7F1","#A978FF","Оперативная память",out ramDial,out ramText,()=>Select(11)));
  metrics.Children.Add(LiveCard("Графика","\uE7F4","#F36EAE","Графический адаптер",out gpuDial,out gpuText,()=>Select(11)));
  metrics.Children.Add(LiveCard("Хранилище","\uE7F8","#FFC15D","Все диски",out diskDial,out diskText,()=>Select(7)));
  content.Children.Add(metrics);
  var section=new DockPanel{Margin=new Thickness(0,6,10,7)};var all=Btn("Все накопители  ›",()=>Select(7));DockPanel.SetDock(all,Dock.Right);section.Children.Add(all);section.Children.Add(T("Накопители",font+7,"ink",true));content.Children.Add(section);
  var drives=Drives().ToList();var rack=new UniformGrid{Columns=Math.Max(1,Math.Min(narrow?2:3,drives.Count))};foreach(var d in drives)try{rack.Children.Add(DriveCard(d,()=>{tab=1;BeginScan(d.Name);},false));}catch{}content.Children.Add(rack);
  var actions=new UniformGrid{Columns=narrow?2:3};
  actions.Children.Add(ActionCard("Анализ файлов","Прямоугольная карта и список","\uECA5","#48C4FF",()=>{Select(1);}));
  actions.Children.Add(ActionCard("Очистка",result==null?"Выбор и безопасное удаление":Theme.Size(alive.Where(n=>n.Enabled).Sum(n=>n.Bytes))+" к проверке","\uE74D","#5EE6B1",()=>Select(2)));
  actions.Children.Add(ActionCard("Модели ИИ","Локальные веса и остатки","\uE950","#B18AFF",()=>Select(3)));
  actions.Children.Add(ActionCard("Дубликаты","Сравнение SHA-256","\uE8C8","#EE91D8",()=>Select(4)));
  actions.Children.Add(ActionCard("Восстановление","Карантин и корзина","\uE7A7","#FFC15D",()=>Select(9)));
  netText=T("↓ —     ↑ —",font+2,"ink",true);
  actions.Children.Add(Frost(Stack(T("Сеть",font+2,"muted"),netText),"#48C4FF",15));content.Children.Add(actions);
  content.Children.Add(Row(Btn("Анализ всех дисков",AnalyzeAll,true),Btn(periodic==null?"Мониторинг свободного места":"Отключить мониторинг",()=>{SetMonitoring(periodic==null);Render();},periodic!=null)));
  if(result!=null)content.Children.Add(Frost(Stack(T("Распределение найденных файлов  ·  "+Theme.Size(alive.Sum(n=>n.Bytes)),font+5,"ink",true),Map(alive.ToList(),true)),"#9D72F7"));
  InitLive();UpdateLive();
 }
 Border ActionCard(string title,string sub,string icon,string hue,Action action){
  var row=new DockPanel();var ic=Emblem(icon,hue);DockPanel.SetDock(ic,Dock.Left);row.Children.Add(ic);
  var txt=Stack(T(title,font+1,"ink",true),T(sub,font-2,"muted"));txt.Margin=new Thickness(12,0,0,0);row.Children.Add(txt);
  var button=Btn("",action);button.Content=row;button.Padding=new Thickness(12);button.Margin=new Thickness(0);button.Background=Brushes.Transparent;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;return Frost(button,hue,1);
 }
 FrameworkElement Bar(double value,string hue){
  var g=new Grid{Height=7,Margin=new Thickness(0,9,0,7)};var v=Math.Max(0,Math.Min(1,value));g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(v,GridUnitType.Star)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-v,GridUnitType.Star)});
  var full=new Border{Background=B("line"),CornerRadius=new CornerRadius(4)};Grid.SetColumnSpan(full,2);g.Children.Add(full);
  var brush=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(hue),Color.FromRgb(255,208,99),0);g.Children.Add(new Border{Background=brush,CornerRadius=new CornerRadius(4)});return g;
 }
 Border DriveCard(DriveInfo d,Action open,bool selected){
  long total=d.TotalSize,free=d.AvailableFreeSpace;double used=1d-free/Math.Max(1d,total);string hue=used>.87?"#FF8069":"#55DBC3";
  var label=T(d.Name.TrimEnd('\\')+"   "+(String.IsNullOrWhiteSpace(d.VolumeLabel)?"Локальный диск":d.VolumeLabel),font+2,"ink",true);
  var row=new DockPanel();var percent=T(used.ToString("P0"),font+4,hue,true);DockPanel.SetDock(percent,Dock.Right);row.Children.Add(percent);row.Children.Add(label);
  var sub=T(d.DriveFormat+"   ·   "+Theme.Size(total),font-2,"muted");
  var button=Btn("",open);button.Content=Stack(row,sub,Bar(used,hue),T(Theme.Size(free)+" свободно",font-1,"muted"));button.Background=Brushes.Transparent;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(0);button.Margin=new Thickness(0);
  var box=Frost(button,hue,14);if(selected)box.BorderBrush=B(hue);return box;
 }
 StackPanel coreRows;
 void HardwarePage(){
  liveText=T("Подключаю счётчики…",12,"muted");content.Children.Add(liveText);
  var metrics=new UniformGrid{Columns=2};
  metrics.Children.Add(LiveCard("Процессор","\uE950","#43BEFF","Процессор",out cpuDial,out cpuText,()=>Launch("taskmgr.exe")));
  metrics.Children.Add(LiveCard("Память","\uE7F1","#A978FF","Оперативная память",out ramDial,out ramText,()=>Launch("taskmgr.exe")));
  metrics.Children.Add(LiveCard("Графика","\uE7F4","#F36EAE","Графический адаптер",out gpuDial,out gpuText,()=>Launch("taskmgr.exe")));
  metrics.Children.Add(LiveCard("Хранилище","\uE7F8","#FFC15D","Все диски",out diskDial,out diskText,()=>Select(7)));content.Children.Add(metrics);
  Section(content,"Загрузка потоков процессора","\uE950","#43BEFF");coreRows=new StackPanel();coreRows.Children.Add(T("Получаю данные…",font,"muted"));content.Children.Add(Frost(new ScrollViewer{Content=coreRows,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"#43BEFF"));
  Section(content,"Сетевые интерфейсы","\uE839","#54D7A7");netText=T("↓ —     ↑ —",font+8,"ink",true);
  content.Children.Add(Frost(Stack(T("Суммарный трафик активных интерфейсов",font,"muted"),netText),"#54D7A7"));
  content.Children.Add(T("Температуры CPU/GPU и обороты вентиляторов не отображаются без надёжного источника данных.",font-1,"muted"));
  content.Children.Add(Row(Btn("Диспетчер задач",()=>Launch("taskmgr.exe"),true),Btn("Диски",()=>Select(7))));InitLive();UpdateLive();SlowLive();
 }
 string storageDrive="";
 string val(Dictionary<string,string> r,string k)=>r!=null&&r.ContainsKey(k)&&!String.IsNullOrWhiteSpace(r[k])?r[k]:"н/д";
 string storageType(string s)=>s=="4"?"SSD":s=="3"?"HDD":s=="5"?"SCM":"н/д";
 string busType(string s)=>s=="17"?"NVMe":s=="11"?"SATA":s=="7"?"USB":s=="8"?"RAID":s=="6"?"SAS":s=="1"?"SCSI":"н/д";
 Border InfoCell(string label,string v,string hue){var x=Stack(T(label,font-2,"muted"),T(v,font+1,hue,true));return Frost(x,hue,12);}
 void Section(StackPanel p,string name,string glyph,string hue){
  var row=Row(Icon(glyph,hue,19),T("  "+name,font+5,hue,true));row.Margin=new Thickness(0,13,0,6);p.Children.Add(row);
 }
 async void StoragePage(StackPanel body){
  var ds=Drives().ToList();if(!ds.Any(d=>d.Name==storageDrive))storageDrive=ds.FirstOrDefault()?.Name??"";
  body.Children.Add(Row(Btn("Обновить",()=>Select(7),true),Btn("Управление дисками",()=>Launch("diskmgmt.msc")),Btn("Отчёт WMI",async()=>{var w=new Window{Owner=this,Width=850,Height=650,Title="Диагностика Windows",Background=B("bg"),Resources=Resources};var box=ReadBox("Получаю данные…",540);w.Content=Frost(box,"#47BFFF");w.Show();box.Text=await Task.Run(()=>DiskDiagnostic.Read(CancellationToken.None));})));
  Section(body,"Логические тома","\uE7F8","#FFC15D");
  var rack=new UniformGrid{Columns=Math.Max(1,Math.Min(narrow?2:3,ds.Count))};
  foreach(var d in ds)try{rack.Children.Add(DriveCard(d,()=>{storageDrive=d.Name;Select(7);},d.Name==storageDrive));}catch{}body.Children.Add(rack);
  var current=ds.FirstOrDefault(d=>d.Name==storageDrive);
  if(current!=null)try{
   Section(body,"Ёмкость  ·  "+current.Name,"\uE9D9","#A98AFF");long total=current.TotalSize,free=current.AvailableFreeSpace;
   var stats=new UniformGrid{Columns=3};stats.Children.Add(InfoCell("Всего",Theme.Size(total),"ink"));stats.Children.Add(InfoCell("Занято",Theme.Size(total-free),"#FFC15D"));stats.Children.Add(InfoCell("Свободно",Theme.Size(free),"#56DDB5"));
   body.Children.Add(Frost(Stack(stats,Bar(1d-free/Math.Max(1d,total),"#54D7A7"),Row(Btn("Карта файлов "+current.Name,()=>{tab=1;BeginScan(current.Name);},true),Btn("Открыть в Проводнике",()=>Launch("explorer.exe",current.Name)))),"#A98AFF",12));
  }catch{}
  Section(body,"Физические накопители и состояние","\uE7BA","#54D7A7");
  var loading=T("Получаю показатели Storage / WMI…",font,"muted");body.Children.Add(loading);
  var values=await Task.Run(()=>new{Disks=LiveStats.Physical(),Counters=LiveStats.Reliability()});
  if(closed||!ReferenceEquals(content,body))return;body.Children.Remove(loading);
  if(values.Disks.Count==0){body.Children.Add(Frost(T("Провайдер Storage не вернул сведения о физических дисках. Это не означает неисправность.",font,"muted"),"#54D7A7"));return;}
  foreach(var r in values.Disks){
   string id=val(r,"DeviceId");var c=id=="н/д"?null:values.Counters.FirstOrDefault(x=>val(x,"DeviceId")==id);
   string health=val(r,"HealthStatus");string hs=health=="0"?"Healthy":health=="1"?"Предупреждение":health=="2"?"Неисправность":"н/д";string hc=health=="0"?"#54D7A7":health=="1"||health=="2"?"#FF9B6B":"muted";
   var top=T(val(r,"FriendlyName"),font+4,"ink",true);
   var info=new UniformGrid{Columns=narrow?2:4};info.Children.Add(InfoCell("Тип",storageType(val(r,"MediaType")),"ink"));info.Children.Add(InfoCell("Интерфейс",busType(val(r,"BusType")),"ink"));info.Children.Add(InfoCell("Состояние",hs,hc));info.Children.Add(InfoCell("Прошивка",val(r,"FirmwareVersion"),"ink"));
   var sensors=new UniformGrid{Columns=narrow?2:4};string temp=val(c,"Temperature");sensors.Children.Add(InfoCell("Температура",temp=="н/д"?temp:temp+" °C","#54D7A7"));sensors.Children.Add(InfoCell("Износ",val(c,"Wear")=="н/д"?"н/д":val(c,"Wear")+" %","#FFC15D"));sensors.Children.Add(InfoCell("Наработка, ч",val(c,"PowerOnHours"),"ink"));sensors.Children.Add(InfoCell("Ошибки чтения",val(c,"ReadErrorsTotal"),"ink"));
   body.Children.Add(Frost(Stack(top,T("Физический диск "+id,font-2,"muted"),info,sensors),"#54D7A7",14));
  }
  body.Children.Add(T("Данные зависят от контроллера и драйверов. «н/д» означает отсутствие сведений. Физические диски показаны отдельно от логических томов.",font-2,"muted"));
 }
}
}
