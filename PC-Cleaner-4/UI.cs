using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
[assembly:AssemblyVersion("5.0.0.0")]
[assembly:AssemblyProduct("MoOLVa PC Cleaner")]
[assembly:AssemblyTitle("MoOLVa PC Cleaner 5.0 ULTIMATE")]
namespace MoOLVa {
partial class Shell:Window {
 static string[] titles={"Обзор","Карта диска","Очистка","Модели ИИ","Дубликаты","Программы","Автозагрузка","Накопители","История","Восстановление","Настройки"};
 static string[] glyph={"\uE80F","\uECA5","\uE74D","\uE950","\uE8C8","\uE71D","\uE768","\uE9D9","\uE81C","\uE7A7","\uE713"};
 static string[] colors={"#37D5CC","#7BAFFF","#BE9BFF","#F2AF66","#FB819A"};
 static string[] themes={"Графит","Светлая","AMOLED","Night Drive"};
 static string[] categories={"ИИ и модели","Архивы","Установщики","Кеш и дампы","Диск / образ","Прочее","Фото","Видео","Документы","Аудио"};
 static string[] palette={"#8B43E3","#1677D8","#D77921","#009A91","#CE3974","#536981","#21A85F","#DB5140","#4D5DCB","#B28A22"};
 int theme,accent,zoom=100,font=14,tab,workers=2,epoch;
 bool compact,anim=true,only,cleaning,fullscreen;
 WindowState oldState;
 string root=Path.GetPathRoot(Environment.SystemDirectory),query="",filter="",mapPrefix="",notice="Выберите источник для анализа";
 string config=>Path.Combine(ProConfig.Home,"interface.ini");
 Scan result,running;
 CancellationTokenSource cancel;
 List<Entry> shown=new List<Entry>();
 IEnumerable<Entry> alive=>result==null?Enumerable.Empty<Entry>():result.Files.Where(n=>!n.Removed);
 StackPanel content;TextBlock status,counter;DataGrid grid;Grid frame;WrapPanel tools;Border chart;
 Button start,pause,stop;bool narrow;
 DispatcherTimer resize=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
 Brush B(string key)=>key.StartsWith("#")?(Brush)new BrushConverter().ConvertFromString(key):(Brush)Resources[key];
 TextBlock T(string s,double size=0,string color="ink",bool bold=false){
  return new TextBlock{Text=s,FontSize=size>0?size:font,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
 }
 Button Btn(string label,Action action,bool primary=false,string tip=null){
  var b=new Button{Content=label,ToolTip=tip,HorizontalContentAlignment=HorizontalAlignment.Center,FontSize=font};
  if(primary){b.Background=B("accent");b.Foreground=B("#081626");}
  b.Click+=(s,e)=>{try{action();}catch(Exception x){Error(x);}};return b;
 }
 Border Panel(UIElement child,int pad=18,string bg="surface"){
  return new Border{Child=child,Background=B(bg),CornerRadius=new CornerRadius(14),Padding=new Thickness(pad),BorderThickness=new Thickness(1),BorderBrush=B("line"),Margin=new Thickness(0,0,10,12)};
 }
 StackPanel Stack(params UIElement[] items){var p=new StackPanel();foreach(var x in items)p.Children.Add(x);return p;}
 WrapPanel Row(params UIElement[] items){var p=new WrapPanel{Margin=new Thickness(0,2,0,8)};foreach(var x in items)p.Children.Add(x);return p;}
 void Note(string s){notice=s;if(status!=null)status.Text=s;}
 void Error(Exception x){Note(x.GetBaseException().Message);MessageBox.Show(this,x.GetBaseException().Message,"MoOLVa",MessageBoxButton.OK,MessageBoxImage.Warning);}
 bool Confirm(string msg)=>MessageBox.Show(this,msg,"Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
 void Save(){
  Directory.CreateDirectory(ProConfig.Home);
  if(File.Exists(config))File.Copy(config,config+".bak",true);
  File.WriteAllText(config,String.Join(",",theme,accent,zoom,font,workers,anim?1:0,compact?1:0));
 }
 void LoadConfig(){try{var v=File.ReadAllText(config).Split(',').Select(int.Parse).ToArray();if(v.Length!=7)return;theme=Math.Max(0,Math.Min(3,v[0]));accent=Math.Max(0,Math.Min(4,v[1]));zoom=Math.Max(75,Math.Min(200,v[2]));font=Math.Max(12,Math.Min(21,v[3]));workers=Math.Max(1,Math.Min(4,v[4]));anim=v[5]==1;compact=v[6]==1;}catch{}}
 void Rebuild(){Save();Render();}
 void Scale(int value){zoom=Math.Max(75,Math.Min(200,value));Rebuild();}
 void Full(){if(!fullscreen){oldState=WindowState;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowState=WindowState.Maximized;}else{WindowState=WindowState.Normal;WindowStyle=WindowStyle.SingleBorderWindow;WindowState=oldState;}fullscreen=!fullscreen;}
 public Shell(){
  Title="MoOLVa PC Cleaner 5.0  •  ULTIMATE";Width=Math.Min(1450,SystemParameters.WorkArea.Width*.95);Height=Math.Min(940,SystemParameters.WorkArea.Height*.94);MinWidth=500;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("design"))Resources=(ResourceDictionary)XamlReader.Load(s);
  LoadConfig();Render();
  resize.Tick+=(s,e)=>{resize.Stop();if(!cleaning)Render();};
  SizeChanged+=(s,e)=>{resize.Stop();resize.Start();};
  Closing+=(s,e)=>{if(cleaning){e.Cancel=true;cancel?.Cancel();Note("Завершаю текущую операцию…");return;}epoch++;cancel?.Cancel();running?.Gate.Set();watch?.Dispose();periodic?.Stop();};
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F11){Full();e.Handled=true;}else if(e.Key==Key.Escape&&fullscreen)Full();
   else if(Keyboard.Modifiers==ModifierKeys.Control){if(e.Key==Key.Add||e.Key==Key.OemPlus)Scale(zoom+25);else if(e.Key==Key.Subtract||e.Key==Key.OemMinus)Scale(zoom-25);else if(e.Key==Key.D0)Scale(100);else return;e.Handled=true;}};
 }
 void Select(int i){if(cleaning)return;tab=i;scope="";filter=query=mapPrefix="";only=false;Render();}
 void Render(){
  bool light=theme==1;
  string[] names={"bg","side","surface","alternate","active","line","ink","muted","accent"};
  string[] values=light?new[]{"#F1F5FA","#FFFFFF","#FFFFFF","#EFF4F9","#C2E8EB","#D8E0EA","#142438","#475C73",colors[accent]}:
   new[]{theme==2?"#000000":theme==3?"#080E1C":"#0C111C",theme==2?"#070707":"#101826",theme==2?"#111111":"#161F30",theme==2?"#191919":"#1C283C","#224153","#28364B","#F4F7FF","#ACBCD0",colors[accent]};
  for(int j=0;j<names.Length;j++)Resources[names[j]]=B(values[j]);
  Background=B("bg");Foreground=B("ink");FontSize=font;
  narrow=(ActualWidth>0?ActualWidth:Width)*100/zoom<1070;
  bool collapse=compact||narrow;
  var outer=new Grid{LayoutTransform=new ScaleTransform(zoom/100d,zoom/100d)};
  outer.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(collapse?92:Math.Max(216,font*15))});outer.ColumnDefinitions.Add(new ColumnDefinition());
  var side=new StackPanel{Margin=new Thickness(10,18,8,12)};
  var logo=Btn(collapse?"M":"MoOLVa",()=>{compact=!compact;Rebuild();},false,"Свернуть или раскрыть меню");
  logo.Foreground=light?B("#006865"):B("accent");logo.Background=Brushes.Transparent;logo.FontSize=collapse?20:26;logo.FontWeight=FontWeights.Bold;logo.Padding=new Thickness(4);side.Children.Add(logo);
  if(!collapse){var subtitle=T("PC CLEANER    /    5.0",12,"muted",true);subtitle.HorizontalAlignment=HorizontalAlignment.Center;subtitle.Margin=new Thickness(0,0,0,22);side.Children.Add(subtitle);}
  for(int i=0;i<titles.Length;i++){int j=i;
   var nav=Btn("",()=>Select(j),false,titles[i]);nav.HorizontalContentAlignment=HorizontalAlignment.Left;nav.Padding=collapse?new Thickness(6,11,6,11):new Thickness(14,11,8,11);if(collapse)nav.HorizontalContentAlignment=HorizontalAlignment.Center;
   var p=new StackPanel{Orientation=Orientation.Horizontal};
   var ic=T(glyph[i],18,tab==i&&!light?"accent":"muted");ic.FontFamily=new FontFamily("Segoe MDL2 Assets");p.Children.Add(ic);
   if(!collapse){var lab=T(titles[i],font,tab==i?"ink":"muted",tab==i);lab.Margin=new Thickness(13,0,0,0);p.Children.Add(lab);}
   nav.Content=p;nav.Background=tab==i?B("active"):Brushes.Transparent;side.Children.Add(nav);
   if(i==4||i==9)side.Children.Add(new Border{Height=1,Background=B("line"),Margin=new Thickness(9,12,12,12)});
  }
  outer.Children.Add(new ScrollViewer{Content=side,Background=B("side"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  frame=new Grid{Margin=new Thickness(narrow?12:26,18,narrow?8:18,12)};
  Grid.SetColumn(frame,1);outer.Children.Add(frame);
  frame.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});frame.RowDefinitions.Add(new RowDefinition());frame.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var title=T(titles[tab],font+14,"ink",true);
  tools=Row();var head=new DockPanel{Margin=new Thickness(0,0,0,12)};
  var opts=Row(Btn("−",()=>Scale(zoom-25)),Btn(zoom+"%",()=>Scale(100)),Btn("+",()=>Scale(zoom+25)),Btn("⛶",Full,false,"На весь экран · F11"));
  if(!narrow||zoom<=100&&ActualWidth>850){DockPanel.SetDock(opts,Dock.Right);head.Children.Add(opts);}
  head.Children.Add(title);
  var top=Stack(head,tools);frame.Children.Add(top);
  content=new StackPanel{MinWidth=510};
  var sc=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false};
  Grid.SetRow(sc,1);frame.Children.Add(sc);
  status=T(notice,Math.Max(12,font-1),"muted");status.Margin=new Thickness(2,7,0,0);status.MaxHeight=font*3.2;status.ToolTip=notice;Grid.SetRow(status,2);frame.Children.Add(status);
  outer.MinWidth=660;outer.MinHeight=490;
  outer.Width=Math.Max(660,((ActualWidth>0?ActualWidth:Width)-42)*100/zoom);outer.Height=Math.Max(490,((ActualHeight>0?ActualHeight:Height)-65)*100/zoom);
  Content=new ScrollViewer{Content=outer,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
  grid=null;counter=null;chart=null;start=pause=stop=null;
  if(tab<=4){
   var d=Btn(root.Length>26?"…"+root.Substring(root.Length-25):root,()=>DriveMenu(),false,root+"  ·  Сменить диск");d.Content=d.Content+"   ▾";
   start=Btn("Сканировать",()=>BeginScan(root),true);
   pause=Btn(running!=null&&!running.Gate.IsSet?"Продолжить":"Пауза",()=>{if(running==null)return;if(running.Gate.IsSet){running.Gate.Reset();pause.Content="Продолжить";Note("Сканирование приостановлено");}else{running.Gate.Set();pause.Content="Пауза";}});
   stop=Btn("Стоп",()=>{cancel?.Cancel();running?.Gate.Set();});
   foreach(var b in new[]{d,Btn("Папка…",Choose),start,pause,stop})tools.Children.Add(b);
   pause.Visibility=running==null?Visibility.Collapsed:Visibility.Visible;stop.Visibility=cancel==null?Visibility.Collapsed:Visibility.Visible;start.IsEnabled=cancel==null;
   if(result!=null&&cancel==null)tools.Children.Add(Btn("Быстро обновить",Quick,false,"Проверить изменённые папки. При потере событий запустится полный обход."));
   if(cancel==null)tools.Children.Add(Btn(inventory?"Все крупные":"Только очистка",()=>{inventory=!inventory;BeginScan(root);},inventory,"Режим просмотра включает крупные личные файлы только для чтения."));
  }
  if(tab==0)Overview();else if(tab<=4)Results();else Extra();
  if(anim)content.BeginAnimation(OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(155)));
 }
 IEnumerable<DriveInfo> Drives(){
  foreach(var d in DriveInfo.GetDrives()){bool ok=false;try{ok=(d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable)&&d.IsReady&&d.TotalSize>0;}catch{}if(ok)yield return d;}
 }
 void DriveMenu(){var m=new ContextMenu();foreach(var d in Drives()){try{var i=new MenuItem{Header=d.Name+"     "+Theme.Size(d.AvailableFreeSpace)+" свободно"};i.Click+=(s,e)=>BeginScan(d.Name);m.Items.Add(i);}catch{}}m.IsOpen=true;}
 void Choose(){using(var d=new Forms.FolderBrowserDialog{ShowNewFolderButton=false,Description="Выберите папку для анализа"})if(d.ShowDialog()==Forms.DialogResult.OK)BeginScan(d.SelectedPath);}
 async void BeginScan(string path){
  if(cleaning)return;
  if(alive.Any(n=>n.Mark)&&!Confirm("При смене источника отметки будут сняты. Продолжить?"))return;
  int ticket=++epoch;cancel?.Cancel();running?.Gate.Set();
  var c=cancel=new CancellationTokenSource();var job=running=new Scan{Inventory=inventory};
  watch?.Dispose();watch=null;lastFull=DateTime.Now;
  try{if(Directory.Exists(path)&&!Safety.ProtectedPath(path)){Safety.CheckAncestors(path);watch=new Watch(path);}}catch{}
  root=path;result=null;query=filter=mapPrefix="";only=false;notice="Начинаю сканирование…";if(tab>4)tab=0;
  Render();int threads=workers;
  var progress=new Progress<string>(v=>{if(ticket==epoch&&running==job&&job.Gate.IsSet)Note(v);});
  try{
   await Task.Run(()=>job.Run(path,c.Token,((IProgress<string>)progress).Report,threads));
   if(ticket!=epoch||c.IsCancellationRequested)return;
   result=job;notice="Проверено "+job.Count.ToString("N0")+"  ·  в отчёте "+job.Files.Count.ToString("N0")+"  ·  исключено "+job.Excluded.ToString("N0")+"  ·  пропуски "+job.Skipped;
   try{await Task.Run(()=>{using(var h=new History())h.Save(job);});}catch{if(ticket==epoch)notice+="  ·  история недоступна";}
  }catch(OperationCanceledException){if(ticket==epoch)notice="Сканирование отменено";}catch(Exception x){if(ticket==epoch)notice="Ошибка сканирования. "+x.GetBaseException().Message;}
  finally{if(ticket==epoch){if(result==null){watch?.Dispose();watch=null;}running=null;cancel=null;Render();}c.Dispose();}
 }
 void Overview(){
  var drives=Drives().ToList();
  var cards=new UniformGrid{Columns=Math.Min(narrow?2:3,Math.Max(1,drives.Count))};
  foreach(var d in drives)try{
   long total=d.TotalSize,free=d.TotalFreeSpace;double used=1d-free/(double)total;
   var label=T(d.Name.TrimEnd('\\')+"   "+(String.IsNullOrEmpty(d.VolumeLabel)?"Локальный диск":d.VolumeLabel),font+2,"ink",true);
   var percent=T(used.ToString("P0"),font+9,"ink",true);percent.Margin=new Thickness(0,4,0,5);
   var track=new Grid{Height=7,Margin=new Thickness(0,0,0,10)};
   track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(used,GridUnitType.Star)});track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-used,GridUnitType.Star)});
   var rail=new Border{Background=B("line"),CornerRadius=new CornerRadius(4)};Grid.SetColumnSpan(rail,2);track.Children.Add(rail);track.Children.Add(new Border{Background=used>.85?B("#F3AB54"):B("accent"),CornerRadius=new CornerRadius(4)});
   var card=Panel(Stack(label,percent,track,T(Theme.Size(free)+" свободно из "+Theme.Size(total),font-1,"muted")),12);
   card.Cursor=Cursors.Hand;card.ToolTip="Сканировать "+d.Name;card.MouseLeftButtonUp+=(s,e)=>BeginScan(d.Name);
   if(Path.GetPathRoot(root)==d.Name)card.BorderBrush=B("accent");cards.Children.Add(card);
  }catch{}
  content.Children.Add(cards);content.Children.Add(Row(Btn("Анализ всех дисков",AnalyzeAll,true),Btn(periodic==null?"Мониторинг места":"Отключить мониторинг",()=>{SetMonitoring(periodic==null);Render();},periodic!=null)));
  var summary=new UniformGrid{Columns=3};
  long freeAll=0,totalAll=0;foreach(var d in drives)try{freeAll+=d.AvailableFreeSpace;totalAll+=d.TotalSize;}catch{}
  summary.Children.Add(Metric("Свободно",Theme.Size(freeAll),"#009A91"));
  summary.Children.Add(Metric("Занято",Theme.Size(totalAll-freeAll),"#5269E7"));
  summary.Children.Add(Metric("Найдено",result==null?"—":Theme.Size(alive.Sum(n=>n.Bytes)),"#9B50D7"));
  content.Children.Add(summary);
  if(result==null){
   var hero=Stack(T(running==null?"Что занимает место?":"Анализ файлов",font+10,"ink",true),T(running==null?"Выберите диск или папку. Сканирование не изменяет файлы.":"Можно приостановить поиск или выбрать другой диск.",font,"muted"));
   hero.Children[1].SetValue(FrameworkElement.MarginProperty,new Thickness(0,10,0,18));
   var heroBox=Panel(hero,24);heroBox.Background=new LinearGradientBrush(((SolidColorBrush)B("active")).Color,((SolidColorBrush)B("surface")).Color,15);
   if(theme==3){var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=Assembly.GetExecutingAssembly().GetManifestResourceStream("night");img.EndInit();heroBox.Background=new ImageBrush(img){Stretch=Stretch.UniformToFill,Opacity=.38};}
   if(running!=null)hero.Children.Add(new ProgressBar{IsIndeterminate=true,Height=5,Foreground=B("accent")});
   else hero.Children.Add(Row(Btn("Анализировать "+Path.GetPathRoot(root),()=>BeginScan(Path.GetPathRoot(root)),true),Btn("Выбрать папку",Choose)));
   content.Children.Add(heroBox);
   foreach(int i in new[]{1,3,9}){var a=Btn(new[]{"Карта пространства","Проверка моделей ИИ","Карантин и восстановление"}[i==1?0:i==3?1:2]+"    ➜",()=>Select(i));a.HorizontalAlignment=HorizontalAlignment.Stretch;a.HorizontalContentAlignment=HorizontalAlignment.Left;a.Padding=new Thickness(20,14,20,14);content.Children.Add(a);}
  }else{
   content.Children.Add(Row(Btn("Карта и файлы   →",()=>Select(1),true),Btn("Очистка   ·   "+Theme.Size(alive.Where(n=>n.Enabled).Sum(n=>n.Bytes)),()=>Select(2)),Btn("Модели ИИ   ·   "+Theme.Size(alive.Where(n=>n.Category==categories[0]).Sum(n=>n.Bytes)),()=>Select(3))));
   content.Children.Add(Panel(Stack(T("Найденные файлы   ·   "+Theme.Size(alive.Sum(n=>n.Bytes)),font+4,"ink",true),T("Площадь соответствует логическому размеру. Правый клик по файлу — меню.",font-1,"muted"),Map(alive.ToList(),true))));
  }
 }

 string Group(Entry n)=>filterMode==1?Path.GetExtension(n.Path).ToLowerInvariant():filterMode==2?n.Folder:n.Category;
 int filterMode; int mapView; bool individual=true; bool inventory; string scope="";
 FrameworkElement Map(List<Entry> files,bool overview=false){
  if(mapView==1&&!overview)return Ring(files);if(mapView==2&&!overview)return FolderTree(files);
  var canvas=new Canvas{Height=overview?220:(narrow?310:400),ClipToBounds=true,Margin=new Thickness(0,12,0,4),Background=Brushes.Transparent};
  var groups=files.Where(n=>n.Bytes>0).GroupBy(Group).Select(g=>new{Key=g.Key,Size=g.Sum(n=>n.Bytes),Items=g.ToList()}).OrderByDescending(g=>g.Size).ToList();
  bool single=individual||groups.Count==1||mapPrefix!="";
  var tiles=single?files.Where(n=>n.Bytes>0).OrderByDescending(n=>n.Bytes).Select(n=>new{Label=n.Name,Size=n.Bytes,Key=Group(n),Item=n}).ToList():
   groups.Select(g=>new{Label=g.Key,Size=g.Size,Key=g.Key,Item=(Entry)null}).ToList();
  if(tiles.Count>180)tiles=tiles.Take(179).Concat(new[]{new{Label="Другие",Size=tiles.Skip(179).Sum(n=>n.Size),Key="*",Item=(Entry)null}}).ToList();
  Action paint=()=>{
   canvas.Children.Clear();
   if(tiles.Count==0){canvas.Children.Add(T("Нет файлов для отображения",font,"muted"));return;}
   Action<int,int,double,double,double,double> partition=null;
   partition=(lo,hi,x,y,w,h)=>{
    if(w<3||h<3)return;
    if(hi-lo==1){
     var n=tiles[lo];int index=Array.IndexOf(categories,n.Item?.Category??n.Key);if(index<0)index=lo%palette.Length;
     var box=new Border{Width=w-3,Height=h-3,Background=Gradient(palette[index]),CornerRadius=new CornerRadius(5),ClipToBounds=true,Cursor=Cursors.Hand,ToolTip=n.Label+"\n"+Theme.Size(n.Size)+"\n"+(n.Item?.Path??"Открыть группу")+"\nПравая кнопка — действия"};
     Canvas.SetLeft(box,x);Canvas.SetTop(box,y);
     box.BorderThickness=new Thickness(1.5);box.BorderBrush=n.Item!=null&&n.Item.Mark?Brushes.White:new SolidColorBrush(Color.FromArgb(95,255,255,255));
     if(n.Item!=null){box.Tag=n.Item;box.ContextMenu=FileMenu(n.Item);}
     else if(n.Key!="*"){box.ContextMenu=GroupMenu(n.Key);}
     if(w>66&&h>28){var txt=T(n.Label,font,"#FFFFFF",true);txt.TextWrapping=TextWrapping.NoWrap;txt.TextTrimming=TextTrimming.CharacterEllipsis;
      var s=Stack(txt);s.Margin=new Thickness(10,6,6,2);if(h>58)s.Children.Add(T(Theme.Size(n.Size),font-1,"#FFFFFF"));box.Child=s;}
     box.MouseLeftButtonUp+=(a,e)=>{if(n.Key=="*"){Note("Остальные файлы доступны в таблице");return;}
      if(n.Item==null){mapPrefix=n.Key;tab=1;Render();}
      else if(overview){tab=1;query=n.Item.Name;Render();}
      else{grid.SelectedItem=n.Item;grid.ScrollIntoView(n.Item);if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&n.Item.Enabled){n.Item.Mark=!n.Item.Mark;grid.Items.Refresh();Counts();box.BorderBrush=n.Item.Mark?Brushes.White:B("line");}Note(n.Item.Path);}};
     box.MouseEnter+=(a,e)=>{box.Opacity=.86;box.BorderBrush=Brushes.White;Note(n.Item?.Path??n.Label);};box.MouseLeave+=(a,e)=>{box.Opacity=1;box.BorderBrush=n.Item!=null&&n.Item.Mark?Brushes.White:new SolidColorBrush(Color.FromArgb(95,255,255,255));};
     box.MouseWheel+=(a,e)=>{if(e.Delta>0&&n.Key!="*"&&mapPrefix==""){mapPrefix=n.Key;tab=1;Render();e.Handled=true;}else if(e.Delta<0&&mapPrefix!=""){mapPrefix="";Render();e.Handled=true;}};
     canvas.Children.Add(box);return;
    }
    double sum=0,left=0;for(int i=lo;i<hi;i++)sum+=tiles[i].Size;int mid=lo;
    while(mid<hi-1&&left<sum*.5)left+=tiles[mid++].Size;double ratio=left/sum;
    if(w>h){partition(lo,mid,x,y,w*ratio,h);partition(mid,hi,x+w*ratio,y,w*(1-ratio),h);}
    else{partition(lo,mid,x,y,w,h*ratio);partition(mid,hi,x,y+h*ratio,w,h*(1-ratio));}
   };
   partition(0,tiles.Count,0,0,canvas.ActualWidth,canvas.Height);
  };canvas.SizeChanged+=(s,e)=>paint();return canvas;
 }
 bool IsAI(Entry n)=>n.Category==categories[0]||new[]{"ollama","openclaw","lmstudio","lm-studio","inkling","comfyui","llama.cpp","huggingface","stable-diffusion","gpt4all","anythingllm","docker","jan.ai"}.Any(k=>n.Name.ToLowerInvariant().Contains(k));
 void Results(){
  if(result==null){content.Children.Add(Panel(T(running!=null?"Поиск выполняется…":"Выберите диск и нажмите «Сканировать».",font+3)));return;}
  if(tab==2||tab==3){var filters=Row();foreach(var f in new[]{"","ИИ и модели","Кеш и дампы","Установщики","Архивы","Диск / образ","Фото","Видео","Браузеры","Игры"}){string v=f;filters.Children.Add(Btn(f==""?"Все":f,()=>{scope=v;Render();},scope==f));}content.Children.Add(filters);}
  if(tab==3)content.Children.Add(Panel(T("Общие веса и кеши доступны для просмотра. Для их удаления используйте менеджер моделей. Автозапуск и программы проверяются отдельно.",font,"muted")));
  if(tab==4)content.Children.Add(Row(Btn("Найти одинаковые по SHA-256",Duplicates,true),T("Файлы с общим номером образуют группу.",font-1,"muted")));
  var search=new TextBox{Text=query,Width=220,ToolTip="Имя или часть пути"};
  var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(270)};
  search.TextChanged+=(s,e)=>{delay.Stop();delay.Start();};delay.Tick+=(s,e)=>{delay.Stop();if(search.IsLoaded){query=search.Text;Refresh();}};
  var line=Row(T("Поиск  ",font,"muted"),search,Btn("Сбросить",()=>{query=mapPrefix=filter="";only=false;Render();}),Btn(only?"Показать все":"Отмеченные",()=>{only=!only;Render();}),Btn("CSV",Export),Btn("HTML",()=>ExportMore(true)),Btn("JSON",()=>ExportMore(false)));
  content.Children.Add(line);
  if(tab==1){
   content.Children.Add(Row(Btn("▦ Блоки",()=>{mapView=0;Refresh();},mapView==0),Btn("◉ Круг",()=>{mapView=1;Refresh();},mapView==1),Btn("☷ Дерево",()=>{mapView=2;Refresh();},mapView==2),Btn(individual?"Файлы":"Группы",()=>{individual=!individual;Render();},individual)));
   content.Children.Add(Row(Btn("По типу",()=>GroupBy(0),filterMode==0),Btn("По расширению",()=>GroupBy(1),filterMode==1),Btn("По папке",()=>GroupBy(2),filterMode==2),Btn("↑ Все группы",()=>{mapPrefix="";Refresh();})));
   chart=Panel(new Grid(),8);content.Children.Add(chart);content.Children.Add(T("Правая кнопка на блоке или строке — меню файла. Колесо — переход в группу.",font-1,"muted"));
  }
  counter=T("",font,"muted",true);content.Children.Add(counter);
  grid=new DataGrid{Height=tab==1?340:410,Margin=new Thickness(0,10,10,10),RowHeight=font+27,SelectionMode=DataGridSelectionMode.Extended};
  var cell=new FrameworkElementFactory(typeof(CheckBox));cell.SetBinding(ToggleButton.IsCheckedProperty,new Binding("Mark"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});cell.SetBinding(IsEnabledProperty,new Binding("Enabled"));cell.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
  cell.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>Dispatcher.BeginInvoke(new Action(()=>{if(only)Refresh();else Counts();}))));
  grid.Columns.Add(new DataGridTemplateColumn{CellTemplate=new DataTemplate{VisualTree=cell},Header="✓",Width=44});
  Action<string,string,int,string> col=(label,key,w,sort)=>grid.Columns.Add(new DataGridTextColumn{Header=label,Binding=new Binding(key),Width=w,SortMemberPath=sort});
  col("Файл","Display",250,"Name");col("Размер","Amount",110,"Bytes");col("Проверка","CleanupReason",228,"CleanupReason");col("Изменён","Date",130,"Modified");col("Папка","Folder",440,"Folder");
  grid.SelectionChanged+=(s,e)=>{var n=grid?.SelectedItem as Entry;if(n!=null)Note(n.Path);};
  grid.MouseDoubleClick+=(s,e)=>OpenCurrent();
  grid.LoadingRow+=(s,e)=>{var r=e.Row;r.ContextMenu=FileMenu((Entry)r.Item);};
  grid.UnloadingRow+=(s,e)=>e.Row.ContextMenu=null;
  grid.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Space){Toggle();e.Handled=true;}};
  content.Children.Add(Row(Btn("Отметить выделение",Toggle),Btn("Отметить временные",()=>{foreach(var n in shown.Where(n=>n.Enabled&&n.CleanupReason=="Старые временные"))n.Mark=true;Refresh();}),Btn("Снять все",()=>{foreach(var n in alive)n.Mark=false;Refresh();}),Btn("Проводник",OpenCurrent)));
  content.Children.Add(Row(Btn("Проверить и очистить",Preview,true),Btn("Открыть корзину",()=>Launch("explorer.exe","shell:RecycleBinFolder")),Btn("Карантин",()=>Select(9))));
  content.Children.Add(grid);
  Refresh();
 }
 void GroupBy(int mode){filterMode=mode;individual=false;mapPrefix="";Render();}
 void Toggle(){
  var list=grid.SelectedItems.Cast<Entry>().Where(x=>x.Enabled).ToList();bool value=list.Any(n=>!n.Mark);foreach(var n in list)n.Mark=value;Refresh();
 }
 void OpenCurrent(){var n=grid?.SelectedItem as Entry;if(n!=null&&File.Exists(n.Path))Launch("explorer.exe","/select,\""+n.Path+"\"");}
 void Refresh(){
  if(grid==null)return;
  var q=alive.Where(n=>(!only||n.Mark)&&(query==""||n.Path.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0));
  if(tab==1&&mapPrefix!="")q=q.Where(n=>Group(n)==mapPrefix);
  if(tab==2)q=q.Where(n=>n.Enabled||result.Inventory);if((tab==2||tab==3)&&scope!=""){q=q.Where(n=>scope=="Браузеры"?new[]{"chrome","edge","firefox","opera","brave"}.Any(k=>n.Path.ToLowerInvariant().Contains(k)):scope=="Игры"?new[]{"steam","epic games","battle.net","gog","ea desktop"}.Any(k=>n.Path.ToLowerInvariant().Contains(k)):n.Category==scope);}if(tab==3)q=q.Where(IsAI);if(tab==4)q=q.Where(n=>n.DuplicateGroup!=0).OrderBy(n=>n.DuplicateGroup);
  shown=q.ToList();grid.ItemsSource=shown;
  if(chart!=null)chart.Child=Map(shown);Counts();
 }
 void Counts(){
  if(counter==null)return;var m=alive.Where(n=>n.Mark).ToList();
  counter.Text="В списке  "+shown.Count.ToString("N0")+"  ·  "+Theme.Size(shown.Sum(n=>n.Bytes))+"      Отмечено  "+m.Count+"  ·  "+Theme.Size(m.Sum(n=>n.Bytes))+"      Вне фильтра  "+(m.Count-shown.Count(n=>n.Mark));
 }
 async void Duplicates(){
  if(cancel!=null||result==null)return;var c=cancel=new CancellationTokenSource();int id=++epoch;var list=result.Files;
  var p=new Progress<string>(v=>{if(epoch==id&&cancel==c)Note(v);});Render();
  try{int n=await Task.Run(()=>Scan.Duplicates(list,c.Token,((IProgress<string>)p).Report));if(id==epoch)notice="Найдено групп  "+n;}
  catch(Exception x){if(id==epoch)notice=x.Message;}
  finally{if(id==epoch){cancel=null;Render();}c.Dispose();}
 }
 void Export(){
  var dlg=new SaveFileDialog{FileName="MoOLVa-report.csv",Filter="CSV|*.csv"};if(dlg.ShowDialog(this)!=true)return;
  Func<string,string> quote=s=>"\"'"+s.Replace("\"","\"\"")+"\"";
  File.WriteAllLines(dlg.FileName,new[]{"Файл;Байты;Тип;Проверка"}.Concat(shown.Select(n=>quote(n.Name)+";"+n.Bytes+";"+quote(n.Category)+";"+quote(n.CleanupReason))),new UTF8Encoding(true));Note("Отчёт сохранён без путей. Имена файлов включены.");
 }
 void Preview()=>PreviewFiles(alive.Where(n=>n.Mark&&n.Enabled).ToList());
 void PreviewFiles(List<Entry> list){
  if(cancel!=null||cleaning)return;
  list=list.Where(n=>n.Enabled&&alive.Contains(n)).ToList();if(list.Count==0){Note("Поставьте отметки напротив нужных файлов");return;}
  if(alive.Where(n=>n.DuplicateGroup>0).GroupBy(n=>n.DuplicateGroup).Any(g=>g.All(n=>list.Contains(n)))){Note("Оставьте хотя бы одну копию из каждой группы");return;}
  var dialog=new Window{Owner=this,Title="Проверка перед очисткой",Width=Math.Min(850,ActualWidth),Height=Math.Min(610,ActualHeight),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=B("bg"),Foreground=B("ink"),FontSize=font};
  dialog.Resources=Resources;
  string mode="";
  var paths=ReadBox(String.Join("\r\n\r\n",list.Select(n=>n.Path+"\r\n"+n.CleanupReason+"    "+n.Amount)),270);
  var panel=Stack(T("Выбрано "+list.Count+" файлов   ·   "+Theme.Size(list.Sum(n=>n.Bytes)),font+5,"ink",true),T("Включены отметки за пределами фильтра. Проверьте каждый путь. Карантин сохраняет файлы на диске. Место после переноса в корзину освободится при её очистке.",font,"muted"),paths,Row(Btn("Отмена",()=>dialog.Close()),Btn("В карантин",()=>{mode="Карантин";dialog.Close();},true),Btn("В корзину Windows",()=>{mode="Корзина";dialog.Close();})));
  panel.Margin=new Thickness(22);dialog.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dialog.ShowDialog();
  if(mode==""||!Confirm(mode+" · переместить "+list.Count+" файлов? Проверьте, что они больше не используются. Если Windows предложит безвозвратное удаление, отмените его."))return;
  Apply(list,mode);
 }
 async void Apply(List<Entry> list,string mode){
  cleaning=true;var c=cancel=new CancellationTokenSource();int ok=0;var errors=new List<string>();
  var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
  var win=new Window{Title=mode,Owner=this,Width=450,Height=180,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=B("bg"),Resources=Resources};
  var label=T("Проверка…");win.Content=Panel(Stack(label,Btn("Остановить",()=>c.Cancel())));win.Closing+=(s,e)=>{if(cleaning){c.Cancel();e.Cancel=true;}};
  IsEnabled=false;win.Show();
  try{
   foreach(var n in list){
    await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);if(c.IsCancellationRequested)break;
    label.Text=(ok+errors.Count+1)+" / "+list.Count+"    "+n.Name;
    try{
     if(n.DuplicateGroup>0){
      var keep=alive.FirstOrDefault(x=>x.DuplicateGroup==n.DuplicateGroup&&!list.Contains(x));
      if(keep==null||await Task.Run(()=>Scan.Hash(keep,c.Token)!=Scan.Hash(n,c.Token)))throw new IOException("Сохраняемая копия не подтверждена.");
     }
     if(c.IsCancellationRequested)break;
     Safety.ValidateFile(n);if(mode=="Карантин")Quarantine.Move(n);else Bin.Send(n,hwnd);
     n.Removed=true;n.Mark=false;ok++;Log(mode+"    "+n.Path);
    }catch(Exception x){errors.Add(n.Path+"    "+x.Message);Log("Пропуск    "+n.Path+"    "+x.Message);}
   }
  }finally{cleaning=false;IsEnabled=true;win.Close();cancel=null;c.Dispose();notice="Перемещено "+ok+" из "+list.Count+"  ·  ошибок "+errors.Count;Render();if(errors.Count>0)MessageBox.Show(this,String.Join("\n",errors.Take(5)),"Пропущенные файлы");}
 }

 TextBox ReadBox(string value,int height=410)=>new TextBox{Text=value,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Height=height,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(16),Margin=new Thickness(0,8,10,12)};
 static void Launch(string path,string args=""){Process.Start(new ProcessStartInfo(path,args){UseShellExecute=true});}
 string log=>Path.Combine(ProConfig.Home,"operations.log");
 void Log(string text){try{Directory.CreateDirectory(ProConfig.Home);File.AppendAllText(log,DateTime.Now.ToString("g")+"    "+text+Environment.NewLine);}catch{Note("Журнал недоступен");}}
 async void Extra(){
  int page=tab;var body=content;
  try{
   if(page==5||page==6){
    bool startup=page==6;
    body.Children.Add(Panel(Stack(T(startup?"Запуск вместе с Windows":"Установленные программы",font+4,"ink",true),T(startup?"Показаны ключи Run и папки автозагрузки. Включение и отключение доступно в параметрах Windows.":"Классические приложения из реестра. Размеры указаны издателем. Используйте штатное удаление в Windows.",font,"muted"))));
    var search=new TextBox{Width=240,ToolTip="Название программы"};var box=ReadBox("Загружаю список…");
    body.Children.Add(Row(T("Поиск  "),search,Btn(startup?"Управление автозагрузкой":"Удаление программ в Windows",()=>Launch(startup?"ms-settings:startupapps":"ms-settings:appsfeatures"),true)));
    body.Children.Add(box);var list=await Task.Run(()=>Catalog.Programs(startup));
    Action update=()=>box.Text=String.Join("\r\n\r\n",list.Where(x=>x.IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0));
    search.TextChanged+=(s,e)=>update();update();return;
   }
   if(page==7){
    var box=ReadBox("Опрашиваю накопители…",470);body.Children.Add(Row(Btn("Обновить",()=>Select(7)),Btn("Управление дисками Windows",()=>Launch("diskmgmt.msc"))));body.Children.Add(box);
    box.Text=await Task.Run(()=>DiskDiagnostic.Read(CancellationToken.None));return;
   }
   if(page==8){
    body.Children.Add(Row(Btn("Другой диск",DriveMenu),Btn("Сканировать",()=>BeginScan(root),true)));
    using(var db=new History())body.Children.Add(ReadBox(db.Report(root),390));
    body.Children.Add(T("Журнал операций",font+4,"ink",true));body.Children.Add(ReadBox(File.Exists(log)?String.Join("\r\n",File.ReadLines(log).Reverse().Take(250)):"Нет записей",200));return;
   }
   if(page==9){
    body.Children.Add(Row(Btn("Открыть корзину",()=>Launch("explorer.exe","shell:RecycleBinFolder")),Btn("Обновить",()=>Select(9))));
    body.Children.Add(Panel(T("Карантин версий 3 и 4. Файлы остаются на исходном диске. При совпадении имён восстановление прерывается. Для возврата из корзины используйте Проводник.",font,"muted")));
    var items=Quarantine.List();if(items.Count==0)body.Children.Add(T("Нет доступных файлов карантина.",font+2));
    foreach(var item in items){var n=item;body.Children.Add(Panel(Stack(T(n.Original,font,"ink",true),Row(T(Theme.Size(n.Bytes)+"   ",font,"muted"),Btn("Восстановить",()=>{
     if(Confirm("Восстановить файл?\n"+n.Original)){Quarantine.Restore(n);Log("Восстановлено    "+n.Original);notice="Восстановлено. Повторите сканирование.";Render();}
    },true)))));}
    body.Children.Add(Row(Btn("Открыть данные приложения",()=>{Directory.CreateDirectory(ProConfig.Home);Launch("explorer.exe","\""+ProConfig.Home+"\"");}),Btn("Версии на GitHub",()=>Launch("https://github.com/svarshan/git-repo/tree/feature/pc-cleaner-5.0-ultimate"))));return;
   }
   var tr=Row();for(int i=0;i<themes.Length;i++){int j=i;tr.Children.Add(Btn(themes[i],()=>{theme=j;Rebuild();},i==theme));}
   var ar=Row();for(int i=0;i<colors.Length;i++){int j=i;var b=Btn(accent==j?"✓":"  ",()=>{accent=j;Rebuild();},true);b.Background=B(colors[i]);b.Width=49;b.ToolTip=new[]{"Бирюза","Синий","Сирень","Янтарь","Роза"}[i];ar.Children.Add(b);}
   var zr=Row();for(int i=75;i<=200;i+=25){int z=i;zr.Children.Add(Btn(z+"%",()=>Scale(z),z==zoom));}
   body.Children.Add(Panel(Stack(T("Оформление",font+4,"ink",true),tr,T("Цвет акцента",font,"muted"),ar,T("Масштаб интерфейса   ·   Ctrl + / − / 0",font,"muted"),zr,Row(Btn("А−",()=>{font=Math.Max(12,font-1);Rebuild();}),T("  Текст "+font+"    "),Btn("А+",()=>{font=Math.Min(21,font+1);Rebuild();}),Btn(anim?"Анимации включены":"Анимации выключены",()=>{anim=!anim;Rebuild();}),Btn("Во весь экран · F11",Full)))));
   body.Children.Add(Panel(Stack(T("Нагрузка на диск",font+4,"ink",true),Row(Btn("HDD · 1 поток",()=>{workers=1;Rebuild();},workers==1),Btn("Обычная · 2",()=>{workers=2;Rebuild();},workers==2),Btn("SSD · 4 потока",()=>{workers=4;Rebuild();},workers==4)),T("Применяется со следующего сканирования. История сохраняется на этом компьютере.",font,"muted"))));
   body.Children.Add(Row(Btn("Вернуть прошлые настройки",()=>{if(File.Exists(config+".bak")){File.Copy(config+".bak",config,true);LoadConfig();Render();}else Note("Нет резервной копии");}),Btn("Обновления GitHub",()=>Launch("https://github.com/svarshan/git-repo/tree/feature/pc-cleaner-5.0-ultimate")),Btn("Хранилище Windows",()=>Launch("ms-settings:storagesense"))));
   body.Children.Add(T("MoOLVa PC Cleaner    /    5.0 ULTIMATE   ·   x64",font,"muted"));
  }catch(Exception x){body.Children.Add(T("Не удалось получить данные. "+x.Message));}
 }
}

sealed class Watch:IDisposable {
 readonly string root;
 readonly object sync=new object();
 readonly HashSet<string> changed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 FileSystemWatcher fs;
 bool failed;
 public Watch(string path){
  root=path;
  try{
   fs=new FileSystemWatcher(root){IncludeSubdirectories=true,InternalBufferSize=32768,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.Size|NotifyFilters.Attributes|NotifyFilters.LastWrite};
   fs.Created+=Change;fs.Changed+=Change;fs.Deleted+=Change;
   fs.Renamed+=(s,e)=>{Record(e.OldFullPath);Record(e.FullPath);};
   fs.Error+=(s,e)=>{lock(sync)failed=true;};fs.EnableRaisingEvents=true;
  }catch{failed=true;}
 }
 void Change(object s,FileSystemEventArgs e){Record(e.FullPath);}
 void Record(string path){
  try{
   if(ProRules.Under(path,ProConfig.Home)||(Safety.ProtectedPath(path)&&Scan.Storage(path)==""))return;
   var d=Path.GetDirectoryName(path);
   lock(sync){
    if(failed)return;
    if(string.IsNullOrEmpty(d)||changed.Count>256){failed=true;return;}
    changed.Add(d);
   }
  }catch{lock(sync)failed=true;}
 }
 public string[] Take(){
  lock(sync){
   if(failed)return null;
   var all=changed.OrderBy(x=>x.Length).ToArray();changed.Clear();
   var dirs=new List<string>();
   foreach(var d in all)if(!dirs.Any(x=>ProRules.Under(d,x)))dirs.Add(d);
   return dirs.ToArray();
  }
 }
 public void Dispose(){fs?.Dispose();}
}
partial class Shell {
 Watch watch;
 DateTime lastFull;
 async void Quick(){
  if(cleaning||cancel!=null||result==null)return;
  if(alive.Any(n=>n.Mark)){Note("Перед быстрым обновлением снимите отметки.");return;}
  var dirs=watch?.Take();
  if(dirs==null||DateTime.Now-lastFull>TimeSpan.FromMinutes(30)||dirs.Any(d=>!Directory.Exists(d)||Safety.ProtectedPath(d)||string.Equals(d.TrimEnd('\\'),root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))){BeginScan(root);return;}
  if(dirs.Length==0){Note("Windows не сообщала об изменениях. Кнопка «Сканировать» выполняет полный обход.");return;}
  int ticket=++epoch;
  var c=cancel=new CancellationTokenSource();var old=result;int threads=workers;
  running=new Scan();var job=running;notice="Обновление изменённых папок…";Render();
  try{
   var fresh=await Task.Run(()=>{
    var a=new Scan{Root=old.Root,Skipped=old.Skipped,Inventory=old.Inventory};
    foreach(var n in old.Files){c.Token.ThrowIfCancellationRequested();job.Gate.Wait(c.Token);if(!n.Removed&&!dirs.Any(d=>ProRules.Under(n.Path,d)))a.Files.Add(n);}
    foreach(var d in dirs){
     c.Token.ThrowIfCancellationRequested();
     Safety.CheckAncestors(d);
     var sub=new Scan{Gate=job.Gate,Inventory=old.Inventory}.Run(d,c.Token,_=>{},threads);
     a.Files.AddRange(sub.Files);a.Count+=sub.Count;a.Skipped+=sub.Skipped;
    }
    a.Files=a.Files.GroupBy(n=>n.Identity).Select(g=>g.First()).OrderByDescending(n=>n.Bytes).ToList();
    return a;
   });
   if(ticket!=epoch||c.IsCancellationRequested)return;
   foreach(var n in fresh.Files)n.DuplicateGroup=0;
   result=fresh;notice="Обновлено папок "+dirs.Length+"  ·  проверено объектов "+fresh.Count+"  ·  пропуски "+fresh.Skipped;
   await Task.Run(()=>{using(var h=new History())h.Save(fresh);});
  }catch(Exception x){if(ticket==epoch){notice=x.Message+" Выполните полный обход.";watch?.Dispose();watch=null;}}
  finally{if(ticket==epoch){if(c.IsCancellationRequested){watch?.Dispose();watch=null;}cancel=null;running=null;Render();}c.Dispose();}
 }
}
}
