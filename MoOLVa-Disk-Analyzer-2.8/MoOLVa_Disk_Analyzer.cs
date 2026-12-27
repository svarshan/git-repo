using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
using Microsoft.VisualBasic.FileIO;

namespace MoOLVa {
static class Theme {
 public static Color Back=Color.FromArgb(14,21,34), Panel=Color.FromArgb(21,31,47), Line=Color.FromArgb(43,58,77), Text=Color.FromArgb(236,243,250), Muted=Color.FromArgb(153,171,193), Accent=Color.FromArgb(45,192,163);
 public static void Apply(){if(ProConfig.Winter){Back=Color.FromArgb(7,11,16);Panel=Color.FromArgb(17,23,30);Line=Color.FromArgb(43,57,70);Text=Color.FromArgb(232,241,249);Muted=Color.FromArgb(146,165,180);Accent=Color.FromArgb(112,223,255);}else if(ProConfig.Light){Back=Color.FromArgb(239,244,249);Panel=Color.White;Line=Color.FromArgb(194,208,222);Text=Color.FromArgb(21,34,48);Muted=Color.FromArgb(69,89,109);Accent=Color.FromArgb(35,155,131);}}
 public static Color Category(string x) { if(ProConfig.Winter){switch(x){case "Папка":return Color.FromArgb(36,67,86);case "ИИ и модели":return Color.FromArgb(48,85,130);case "Программы":return Color.FromArgb(54,85,105);case "Прочее":return Color.FromArgb(34,63,76);default:return Color.FromArgb(44,66,82);}} switch(x) {case "ИИ и модели":return Color.FromArgb(115,89,214);case "Видео":return Color.FromArgb(35,119,189);case "Фото":return Color.FromArgb(203,112,62);case "Архивы":return Color.FromArgb(156,109,48);case "Документы":return Color.FromArgb(46,145,128);case "Программы":return Color.FromArgb(97,116,149);case "Аудио":return Color.FromArgb(177,78,130);case "Диск / образ":return Color.FromArgb(114,125,65);case "Папка":return Color.FromArgb(45,91,119);default:return Color.FromArgb(71,86,111);}}
 public static string Size(long n) { double v=n; string[] u={"Б","КиБ","МиБ","ГиБ","ТиБ","ПиБ"}; int i=0;while(v>=1024&&i<u.Length-1){v/=1024;i++;}return v.ToString(i==0?"0":"0.##")+" "+u[i]; }
 public static string CategoryOf(string path) {
  string e=Path.GetExtension(path).ToLowerInvariant(), p=path.ToLowerInvariant();
  if(p.Contains(@"\.ollama\models\blobs\")||p.Contains(@"\ollama\models\blobs\")||(p.Contains(@"\models--")&&p.Contains(@"\blobs\"))||e==".gguf"||e==".ggml"||e==".safetensors"||e==".ckpt"||(new[]{".pt",".pth",".onnx",".bin"}.Contains(e)&&(p.Contains(@"\models\")||p.Contains(@"\checkpoints\")||p.Contains("comfyui")||p.Contains("huggingface")))) return "ИИ и модели";
  if(new[]{".mp4",".mkv",".avi",".mov",".webm",".m4v",".wmv",".ts"}.Contains(e))return "Видео";
  if(new[]{".jpg",".jpeg",".png",".webp",".gif",".heic",".raw",".dng",".tif",".bmp",".psd"}.Contains(e))return "Фото";
  if(new[]{".zip",".7z",".rar",".tar",".gz",".xz",".bz2"}.Contains(e))return "Архивы";
  if(new[]{".doc",".docx",".pdf",".txt",".xlsx",".xls",".ppt",".pptx",".csv",".odt",".epub",".rtf"}.Contains(e))return "Документы";
  if(new[]{".exe",".dll",".msi",".sys",".appx",".msix",".apk"}.Contains(e))return "Программы";
  if(new[]{".mp3",".wav",".flac",".ogg",".aac",".m4a",".wma"}.Contains(e))return "Аудио";
  if(new[]{".iso",".vhd",".vhdx",".vmdk",".img"}.Contains(e))return "Диск / образ";
  return "Прочее";
 }
}
class Entry {
 public string Name,Path,Category,CleanupReason,Identity; public int DuplicateGroup; public long Bytes,Files,Folders; public DateTime Modified; public bool Dir, Incomplete, Removed; public Entry Parent;
 public List<Entry> Children;
 public Entry(string path,Entry parent,bool dir) {Path=path;Parent=parent;Dir=dir;Name=System.IO.Path.GetFileName(path.TrimEnd('\\'));if(String.IsNullOrEmpty(Name))Name=path;if(dir){Category="Папка";Children=new List<Entry>();}else Category=Theme.CategoryOf(path);}
}
class ScanResult {
 public Entry Root; public List<Entry> Files=new List<Entry>();public long Visited,Skipped,Errors,Excluded;public bool Partial;public List<string> ErrorExamples=new List<string>();
}
class Scanner {
 readonly CancellationToken token;readonly Action<string> progress;readonly ScanResult result=new ScanResult();readonly Stopwatch clock=Stopwatch.StartNew();long last;const long Limit=1500000;
 public Scanner(CancellationToken t,Action<string> p){token=t;progress=p;}
 bool Stop(){if(token.IsCancellationRequested||result.Visited>=Limit){result.Partial=true;return true;}return false;}
 void Error(string p,Exception e){result.Errors++;result.Partial=true;if(result.ErrorExamples.Count<20)result.ErrorExamples.Add(p+" — "+e.Message);}
 public ScanResult Run(string path) {result.Root=new Entry(path,null,true);
  try {Safety.CheckAncestors(path);if(Safety.ProtectedPath(path))throw new IOException("Системная или защищённая папка исключена.");Walk(result.Root,0);}catch(Exception x){Error(path,x);result.Root.Incomplete=true;}
  result.Files.Sort((a,b)=>b.Bytes.CompareTo(a.Bytes));return result;
 }
 void Walk(Entry d,int depth){
  if(Stop()||depth>128){result.Partial=true;d.Incomplete=true;return;}
  result.Visited++;if(clock.ElapsedMilliseconds-last>250){last=clock.ElapsedMilliseconds;progress(String.Format("Проверено объектов: {0:N0}  •  найдено: {1:N0}",result.Visited,result.Files.Count));}
  try {
   foreach(FileSystemInfo item in new DirectoryInfo(d.Path).EnumerateFileSystemInfos()){
    string p=item.FullName;
    if(Stop()){d.Incomplete=true;break;}
    try{
     FileAttributes a=item.Attributes;
     if((a&FileAttributes.ReparsePoint)!=0){result.Skipped++;result.Partial=true;d.Incomplete=true;continue;}
     bool dir=(a&FileAttributes.Directory)!=0;
     if(Safety.ProtectedPath(p)||(a&FileAttributes.System)!=0){result.Excluded++;continue;}
     Entry child=new Entry(p,d,dir);
     if(dir){Walk(child,depth+1);if(child.Files==0){if(child.Incomplete)d.Incomplete=true;continue;}d.Folders+=1+child.Folders;}
     else {result.Visited++;FileInfo f=(FileInfo)item;child.Bytes=f.Length;child.Modified=f.LastWriteTimeUtc;child.Files=1;child.CleanupReason=ProRules.Candidate(p,child.Modified,a,child.Bytes);if(String.IsNullOrEmpty(child.CleanupReason)){result.Excluded++;continue;}child.Identity=FileIdentity.Read(p);if(child.Identity==null){result.Skipped++;result.Partial=true;continue;}result.Files.Add(child);}
     d.Children.Add(child);d.Bytes+=child.Bytes;d.Files+=child.Files;if(child.Incomplete)d.Incomplete=true;
    } catch(Exception x){Error(p,x);d.Incomplete=true;}
   }
  } catch(Exception x){Error(d.Path,x);d.Incomplete=true;}
  d.Children.Sort((a,b)=>b.Bytes.CompareTo(a.Bytes));
 }
}
static class Safety {
 public static void CheckAncestors(string path) {
  string p=Path.GetFullPath(path);while(!String.IsNullOrEmpty(p)){
   if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка или точка подключения: "+p);
   DirectoryInfo parent=Directory.GetParent(p);p=parent==null?null:parent.FullName;
  }
 }
 static bool Under(string path,string folder){if(String.IsNullOrEmpty(folder))return false;string f=folder.TrimEnd('\\')+"\\";return path.StartsWith(f,StringComparison.OrdinalIgnoreCase)||String.Equals(path,folder,StringComparison.OrdinalIgnoreCase);}
 static readonly string[] protectedLocations={Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)};
 static readonly HashSet<string> protectedRoots=new HashSet<string>(new[]{"Windows","Windows.old","Program Files","Program Files (x86)","ProgramData","Recovery","System Volume Information","$Recycle.Bin","Boot","PerfLogs","Config.Msi","Documents and Settings","$WINDOWS.~BT","$WinREAgent","MSOCache","OEM","EFI","WindowsApps","WpSystem","WUDownloadCache","SteamLibrary","XboxGames","ModifiableWindowsApps"},StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> installedSegments=new HashSet<string>(new[]{"Windows","Windows.old","Program Files","Program Files (x86)","ProgramData","WindowsApps","WpSystem","steamapps","SteamLibrary","XboxGames","ModifiableWindowsApps","Games","Игры",".git","MoOLVa_Quarantine",".ollama",".lmstudio","huggingface","node_modules"},StringComparer.OrdinalIgnoreCase);
 public static bool ProtectedPath(string path){
  string p=Path.GetFullPath(path);string root=Path.GetPathRoot(p);
  if(protectedLocations.Any(b=>Under(p,b)))return true; if(Under(p,ProConfig.Home))return true; string users=Path.Combine(root,"Users");if(Under(p,users)&&!String.Equals(p.TrimEnd('\\'),users,StringComparison.OrdinalIgnoreCase)&&!Under(p,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))return true;
  string rest=p.Substring(root.Length);int slash=rest.IndexOf('\\');string first=slash<0?rest:rest.Substring(0,slash);if(protectedRoots.Contains(first))return true;foreach(string piece in rest.Split('\\'))if(installedSegments.Contains(piece)||piece.StartsWith("models--",StringComparison.OrdinalIgnoreCase))return true;return false;
 }
 public static void ValidateFile(Entry e){
  if(e==null||e.Dir||e.Removed)throw new IOException("Выберите обычный файл.");
  string p=Path.GetFullPath(e.Path);
  string root=Path.GetPathRoot(p);
  string[] blocked={Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),root+"Windows",root+"Program Files",root+"Program Files (x86)",root+"ProgramData",root+"Recovery",root+"System Volume Information",root+"$Recycle.Bin",root+"Boot"};
  foreach(string b in blocked)if(Under(p,b))throw new IOException("Защищённая системная папка. Удаление запрещено.");
  if(new DriveInfo(root).DriveType!=DriveType.Fixed)throw new IOException("Перемещение в корзину разрешено только на локальном фиксированном диске.");
  CheckAncestors(p);
  FileInfo f=new FileInfo(p);
  if(!f.Exists||f.Length!=e.Bytes||f.LastWriteTimeUtc!=e.Modified||String.IsNullOrEmpty(e.Identity)||FileIdentity.Read(p)!=e.Identity)throw new IOException("Файл изменился или исчез. Пересканируйте папку.");
  if(ProtectedPath(p)||String.IsNullOrEmpty(ProRules.Candidate(p,f.LastWriteTimeUtc,f.Attributes,f.Length)))throw new IOException("Файл не соответствует безопасным правилам очистки. Удаление запрещено.");
  if(new[]{".sys",".dll",".exe",".msi",".efi",".cab",".lnk",".msix",".appx"}.Contains(f.Extension.ToLowerInvariant())&&!ProRules.DownloadInstaller(p)&&!ProRules.PendingUpdater(p))throw new IOException("Исполняемые и системные файлы нельзя удалять из анализатора.");
 }
}
class Tile {public RectangleF Box;public Entry Entry;}
class DiskMap:Control {
 public Entry Folder;public Entry Selected;public event Action<Entry> Pick;public event Action<Entry> Open;readonly List<Tile> tiles=new List<Tile>();Entry cachedFolder;Size cachedSize;bool dirty=true;readonly ToolTip tip=new ToolTip();Entry last;
 public DiskMap(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Theme.Back;Font=new Font("Segoe UI",ProConfig.Font(10));Cursor=Cursors.Hand;}
 public void Set(Entry e){Folder=e;Selected=null;dirty=true;Invalidate();}
 static double Worst(List<double> a,double side){if(a.Count==0)return double.MaxValue;double sum=a.Sum(),max=a.Max(),min=a.Min(),q=side*side;return Math.Max(q*max/(sum*sum),(sum*sum)/(q*min));}
 void Layout(List<Entry> nodes,RectangleF bounds){
  var es=new List<Entry>();long tailBytes=0;int tailCount=0;foreach(var n in nodes){if(n.Removed||n.Bytes<=0||(n.Dir&&n.Files==0))continue;if(es.Count<199)es.Add(n);else{tailBytes+=n.Bytes;tailCount++;}}if(es.Count==0)return;
  // Limit rendering overhead and aggregate the tail into an informational tile.
  if(tailCount>0){Entry other=new Entry("Остальные "+tailCount+" объектов",null,false);other.Name="Остальные "+tailCount+" объектов";other.Path="";other.Category="Прочее";other.Bytes=tailBytes;es.Add(other);}
  double total=es.Sum(x=>(double)x.Bytes),scale=bounds.Width*bounds.Height/total;
  var values=es.Select(x=>x.Bytes*scale).ToList();
  int index=0;
  while(index<es.Count&&bounds.Width>0.1&&bounds.Height>0.1){
   double side=Math.Min(bounds.Width,bounds.Height);var row=new List<double>();row.Add(values[index]);int end=index+1;
   while(end<es.Count){var trial=new List<double>(row);trial.Add(values[end]);if(Worst(trial,side)>Worst(row,side))break;row=trial;end++;}
   double sum=row.Sum();bool vertical=bounds.Width>=bounds.Height;float stripe=(float)(sum/side);float offset=0;
   for(int j=index;j<end;j++){
    float along=(float)(values[j]/stripe);RectangleF rect=vertical?new RectangleF(bounds.X,bounds.Y+offset,stripe,along):new RectangleF(bounds.X+offset,bounds.Y,along,stripe);
    if(rect.Width>=1&&rect.Height>=1)tiles.Add(new Tile{Box=rect,Entry=es[j]});offset+=along;
   }
   if(vertical){bounds.X+=stripe;bounds.Width-=stripe;}else{bounds.Y+=stripe;bounds.Height-=stripe;}index=end;
  }
 }
 protected override void OnPaint(PaintEventArgs ev){
  base.OnPaint(ev);var g=ev.Graphics;g.Clear(Theme.Back);g.SmoothingMode=SmoothingMode.None;
  if(Folder==null||Folder.Children==null){tiles.Clear();TextRenderer.DrawText(g,"Выберите диск или папку и начните сканирование.",Font,ClientRectangle,Theme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
  if(dirty||cachedFolder!=Folder||cachedSize!=ClientSize){tiles.Clear();Layout(Folder.Children,new RectangleF(2,2,Math.Max(1,Width-4),Math.Max(1,Height-4)));cachedFolder=Folder;cachedSize=ClientSize;dirty=false;}
  if(tiles.Count==0){TextRenderer.DrawText(g,"Нет распознанных кандидатов на очистку",Font,ClientRectangle,Theme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
  int line=Math.Max(Font.Height+2,TextRenderer.MeasureText("Hg",Font).Height);
  foreach(var t in tiles){Rectangle r=Rectangle.Round(t.Box);r.Inflate(-1,-1);if(r.Width<1||r.Height<1)continue;
   using(var b=new SolidBrush(Theme.Category(t.Entry.Category)))if(r.Width>14&&r.Height>14){using(var path=new GraphicsPath()){int k=12;path.AddArc(r.X,r.Y,k,k,180,90);path.AddArc(r.Right-k,r.Y,k,k,270,90);path.AddArc(r.Right-k,r.Bottom-k,k,k,0,90);path.AddArc(r.X,r.Bottom-k,k,k,90,90);path.CloseFigure();g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(b,path);}}else g.FillRectangle(b,r);
   if(t.Entry==Selected)using(var pen=new Pen(Color.White,2))g.DrawRectangle(pen,r);
   Rectangle content=Rectangle.Inflate(r,-5,-3);
   if(content.Width>=42&&content.Height>=line){
    var state=g.Save();g.SetClip(r);
    Rectangle first=new Rectangle(content.X,content.Y,content.Width,line);
    TextRenderer.DrawText(g,(t.Entry.Dir?"▣ ":"")+t.Entry.Name,Font,first,Color.White,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);
    if(content.Height>=2*line){Rectangle second=new Rectangle(content.X,content.Y+line,content.Width,line);TextRenderer.DrawText(g,Theme.Size(t.Entry.Bytes),Font,second,Color.White,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);}
    g.Restore(state);
   }
  }
 }
 Entry Hit(Point p){Tile t=tiles.FirstOrDefault(x=>x.Box.Contains(p));return t==null||String.IsNullOrEmpty(t.Entry.Path)?null:t.Entry;}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);Entry n=Hit(e.Location);if(n!=last){last=n;tip.SetToolTip(this,n==null?"":n.Path+"\n"+Theme.Size(n.Bytes));}}
 protected override void OnMouseClick(MouseEventArgs e){base.OnMouseClick(e);Entry n=Hit(e.Location);if(n!=null){Selected=n;Invalidate();if(Pick!=null)Pick(n);}}
 protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);Entry n=Hit(e.Location);if(n!=null&&Open!=null)Open(n);}
}
class WrappingBar:FlowLayoutPanel {
 protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.Clear(SoftPaint.ParentColor(this));g.SmoothingMode=SmoothingMode.AntiAlias;RectangleF r=new RectangleF(.5f,.5f,Width-1,Height-1);if(r.Width<1||r.Height<1)return;using(var path=SoftPaint.Round(r,11))using(var brush=new LinearGradientBrush(r,SoftPaint.Mix(BackColor,Color.White,.035f),BackColor,LinearGradientMode.Vertical))g.FillPath(brush,path);SoftPaint.Border(g,r,11,Theme.Line);}

 public override Size GetPreferredSize(Size proposedSize){
  int w=proposedSize.Width;
  if(w<=10&&MaximumSize.Width>10)w=MaximumSize.Width;
  if(w<=10&&Parent!=null)w=Parent.ClientSize.Width-Parent.Padding.Horizontal-Margin.Horizontal;
  if(w<=10)w=900;
  if(MaximumSize.Width>10)w=Math.Min(w,MaximumSize.Width);
  int available=Math.Max(1,w-Padding.Horizontal),x=0,rowHeight=0,height=Padding.Vertical;
  foreach(Control c in Controls){
   if(Visible&&!c.Visible)continue;
   Size z=c.AutoSize?c.GetPreferredSize(Size.Empty):c.Size;
   z.Width=Math.Max(Math.Max(z.Width,c.MinimumSize.Width),c.Width);z.Height=Math.Max(Math.Max(z.Height,c.MinimumSize.Height),c.Height);
   int cw=z.Width+c.Margin.Horizontal,ch=z.Height+c.Margin.Vertical;
   if(x>0&&x+cw>available){height+=rowHeight;rowHeight=0;x=0;}
   x+=cw;rowHeight=Math.Max(rowHeight,ch);
  }
  height+=rowHeight;
  return new Size(Math.Max(1,w),Math.Max(1,height));
 }
}
partial class MainForm:NightWindow {
 SoftCombo drives,mode,category;SoftField search;DataGridView grid;DiskMap map;Label headline,storage,summary,scanNote;SoftField status,crumb,detail;Button scan,cancel,up,rootBtn,open,trash,export,choose,dupe,stats,copy,props;SoftCombo viewMode;SplitContainer split;ToolTip tips;SoftProgress progress;CancellationTokenSource cts;ScanResult data;Entry folder,selected;string rootPath;bool busy,changing; List<Entry> rows=new List<Entry>();List<Entry> duplicates=new List<Entry>();bool dupReady;
 public MainForm(){
  SuspendLayout();
  AutoScaleDimensions=new SizeF(96F,96F);AutoScaleMode=AutoScaleMode.Dpi;
  Text="MoOLVa PC Cleaner 3.0 • SAFE CLEAN RC";try{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
  Font=new Font("Segoe UI",ProConfig.Font(10));BackColor=Theme.Back;ForeColor=Theme.Text;MinimumSize=new Size(670,475);Size=new Size(1280,800);StartPosition=FormStartPosition.CenterScreen;
  WindowState=FormWindowState.Maximized;KeyPreview=true;
  tips=new ToolTip{AutoPopDelay=12000,InitialDelay=300,ReshowDelay=100,ShowAlways=true};
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(12),Margin=Padding.Empty};
  layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  for(int i=0;i<4;i++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  Controls.Add(layout);

  // Header, source and filters each wrap rather than being clipped in a fixed-size sidebar.
  winterHeader=new NightChrome{Font=Font};layout.Controls.Add(winterHeader,0,0);

  var source=Bar();source.Controls.Add(LabelText("Диск",10,Theme.Muted,FontStyle.Bold));drives=Combo(85);source.Controls.Add(drives);
  choose=ButtonText("Папка…",100,false);source.Controls.Add(choose);choose.Click+=(s,e)=>ChooseFolder();
  scan=ButtonText("Сканировать",122,true);source.Controls.Add(scan);scan.Click+=(s,e)=>StartScan();
  cancel=ButtonText("Стоп",72,false);source.Controls.Add(cancel);cancel.Enabled=false;cancel.Click+=(s,e)=>{if(cts!=null)cts.Cancel();};
  storage=LabelText("Выберите диск или папку",10,Theme.Muted,FontStyle.Regular);storage.AutoSize=true;storage.MaximumSize=new Size(300,0);source.Controls.Add(storage);
  snowButton=ButtonText(ProConfig.Snow?"Снег: вкл.":"Снег: выкл.",112,false);snowButton.Visible=true;source.Controls.Add(snowButton);snowButton.Click+=(s,e)=>{ProConfig.Snow=!ProConfig.Snow;foreach(Form window in Application.OpenForms){var sf=window as SnowForm;if(sf!=null)sf.RefreshSnow();}snowButton.Text=ProConfig.Snow?"Снег: вкл.":"Снег: выкл.";try{ProConfig.SaveCurrent();}catch{}};
  drives.SelectedIndexChanged+=(s,e)=>SetDrive();
  layout.Controls.Add(source,0,1);

  var filters=Bar();
  mode=Combo(192);mode.Items.AddRange(new object[]{"Текущая папка","Крупнейшие файлы","Модели ИИ","Поиск по диску","Дубликаты SHA-256","Старше 180 дней","Старше 1 года","Старше 2 лет","Все кандидаты очистки"});mode.SelectedIndex=0;filters.Controls.Add(mode);mode.SelectedIndexChanged+=(s,e)=>RefreshView();
  category=Combo(138);category.Items.AddRange(new object[]{"Все типы","ИИ и модели","Видео","Фото","Архивы","Документы","Программы","Аудио","Диск / образ","Прочее","Папка"});category.SelectedIndex=0;filters.Controls.Add(category);category.SelectedIndexChanged+=(s,e)=>RefreshView();
  filters.Controls.Add(LabelText("Поиск",9,Theme.Muted,FontStyle.Regular));search=new SoftField{Width=154,BackColor=SoftPaint.Field,ForeColor=Theme.Text,Font=Font,Margin=new Padding(3,4,3,3)};filters.Controls.Add(search);tips.SetToolTip(search,"Введите имя файла или часть пути. Ctrl+F — поиск.");
  var clearSearch=ButtonText("Очистить",75,false);filters.Controls.Add(clearSearch);clearSearch.Click+=(s,e)=>search.Clear();
  dupe=ButtonText("Дубликаты",100,false);filters.Controls.Add(dupe);dupe.Click+=(s,e)=>FindDuplicates();
  stats=ButtonText("Статистика",100,false);filters.Controls.Add(stats);stats.Click+=(s,e)=>ShowStatistics();
  export=ButtonText("CSV",60,false);filters.Controls.Add(export);export.Click+=(s,e)=>Export();
  var timer=new System.Windows.Forms.Timer{Interval=300};search.TextChanged+=(s,e)=>{timer.Stop();timer.Start();};timer.Tick+=(s,e)=>{timer.Stop();if(!busy)RefreshView();};
  layout.Controls.Add(filters,0,2);

  var nav=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=2,Margin=new Padding(0,4,0,2)};
  nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));nav.RowStyles.Add(new RowStyle(SizeType.AutoSize));nav.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  var navigation=Bar();up=ButtonText("↑ Выше",78,false);rootBtn=ButtonText("Корень",76,false);
  navigation.Controls.Add(up);navigation.Controls.Add(rootBtn);up.Click+=(s,e)=>{if(folder!=null&&folder.Parent!=null)Navigate(folder.Parent);};rootBtn.Click+=(s,e)=>{if(data!=null)Navigate(data.Root);};
  viewMode=Combo(185);viewMode.Items.AddRange(new object[]{"Карта + список (авто)","Карта сверху","Только карта","Только список"});viewMode.SelectedIndex=0;navigation.Controls.Add(viewMode);viewMode.SelectedIndexChanged+=(s,e)=>ChangeView();BuildProMenu(navigation);
  headline=LabelText("Диск не исследован",12,Theme.Text,FontStyle.Bold);headline.MaximumSize=new Size(380,0);headline.TextChanged+=(s,e)=>winterHeader.SetMetrics(headline.Text,summary==null?"":summary.Text);navigation.Controls.Add(headline);headline.Visible=false;
  summary=LabelText("",9,Theme.Muted,FontStyle.Regular);summary.MaximumSize=new Size(380,0);summary.TextChanged+=(s,e)=>winterHeader.SetMetrics(headline.Text,summary.Text);winterHeader.SetMetrics(headline.Text,summary.Text);
  nav.Controls.Add(navigation,0,0);
  crumb=ReadPath("Выберите источник");nav.Controls.Add(crumb,0,1);tips.SetToolTip(crumb,"Текущая папка: путь можно выделить и скопировать.");
  layout.Controls.Add(nav,0,3);

  split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Vertical,SplitterWidth=6,BorderStyle=BorderStyle.None,BackColor=Theme.Line,Margin=new Padding(0,2,0,2),Panel1MinSize=0,Panel2MinSize=0};
  var mapPanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=Theme.Back,Margin=Padding.Empty};
  mapPanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));mapPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  map=new DiskMap{Dock=DockStyle.Fill,Margin=Padding.Empty};mapPanel.Controls.Add(map,0,0);map.Pick+=SelectEntry;map.Open+=NavigateOrOpen;
  var legend=Bar();legendBar=legend;legend.BackColor=Theme.Back;
  foreach(var cat in new[]{"Папка","ИИ и модели","Программы","Прочее"}){
   var item=new Label{AutoSize=true,Text="■ "+cat,Font=new Font("Segoe UI",ProConfig.Font(9)),ForeColor=ProConfig.Winter?WinterButton.Tint(Theme.Category(cat)):Theme.Category(cat),Margin=new Padding(3,2,7,2)};
   legend.Controls.Add(item);
  }
  mapPanel.Controls.Add(legend,0,1);split.Panel1.Controls.Add(mapPanel);

  grid=new SmoothGrid{Dock=DockStyle.Fill,BackgroundColor=Theme.Panel,BorderStyle=BorderStyle.None,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None,EnableHeadersVisualStyles=false,GridColor=Theme.Line,VirtualMode=true,ScrollBars=ScrollBars.Both,StandardTab=true};
  grid.DefaultCellStyle.BackColor=Theme.Panel;grid.DefaultCellStyle.ForeColor=Theme.Text;grid.DefaultCellStyle.SelectionBackColor=ProConfig.Winter?Color.FromArgb(43,111,97):Color.FromArgb(44,91,107);if(ProConfig.Winter)grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(22,28,36);grid.DefaultCellStyle.SelectionForeColor=Color.White;grid.DefaultCellStyle.Padding=new Padding(6,2,6,2);grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;grid.ColumnHeadersDefaultCellStyle.Font=new Font(Font,FontStyle.Bold);grid.DefaultCellStyle.SelectionBackColor=SoftPaint.Mix(Theme.Panel,Theme.Accent,.22f);
  grid.ColumnHeadersDefaultCellStyle.BackColor=Theme.Back;grid.ColumnHeadersDefaultCellStyle.ForeColor=ProConfig.Winter?Color.FromArgb(167,213,238):Theme.Muted;grid.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.True;grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize;
  grid.RowTemplate.Height=Math.Max(36,Font.Height+14);
  grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="✓",Width=42,MinimumWidth=36,SortMode=DataGridViewColumnSortMode.NotSortable,ReadOnly=true});
  var columns=new[]{new[]{"Имя","280"},new[]{"Размер","108"},new[]{"Причина / проверка","180"},new[]{"Дата изменения","158"},new[]{"Расположение","400"}};
  foreach(var pair in columns){var c=new DataGridViewTextBoxColumn{HeaderText=pair[0],Width=int.Parse(pair[1]),MinimumWidth=75,SortMode=DataGridViewColumnSortMode.Programmatic};grid.Columns.Add(c);}
  grid.CellValueNeeded+=(s,e)=>{if(e.RowIndex<0||e.RowIndex>=rows.Count)return;Entry n=rows[e.RowIndex];switch(e.ColumnIndex){case 0:e.Value=marked.Contains(n);break;case 1:e.Value=(mode.SelectedIndex==4?"#"+n.DuplicateGroup+"  ":"")+(n.Dir?"▣ ":"")+n.Name;break;case 2:e.Value=Theme.Size(n.Bytes);break;case 3:e.Value=n.Dir?"Папка с кандидатами":ProRules.Cleanup(n);break;case 4:e.Value=n.Dir?"—":n.Modified.ToLocalTime().ToString("dd.MM.yyyy HH:mm");break;case 5:e.Value=n.Parent==null?n.Path:n.Parent.Path;break;}};
  grid.CellPainting+=(sender,e)=>{
   if(e.RowIndex<0||e.RowIndex>=rows.Count)return;var n=rows[e.RowIndex];
   if(e.ColumnIndex!=0&&e.ColumnIndex!=3)return;
   e.Paint(e.ClipBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.SelectionBackground|DataGridViewPaintParts.Border);
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   if(e.ColumnIndex==0){
    if(!n.Dir){float k=18,x=e.CellBounds.X+(e.CellBounds.Width-k)/2,y=e.CellBounds.Y+(e.CellBounds.Height-k)/2;var r=new RectangleF(x,y,k,k);bool check=marked.Contains(n);SoftPaint.Fill(g,r,5,check?Theme.Accent:SoftPaint.Field);SoftPaint.Border(g,r,5,check?Theme.Accent:Theme.Line);if(check)using(var pen=new Pen(Color.FromArgb(8,25,42),2.8f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;g.DrawLines(pen,new[]{new PointF(x+4,y+9),new PointF(x+8,y+13),new PointF(x+14,y+5)});}}
   }else{string label=n.Dir?"Папка с кандидатами":ProRules.Cleanup(n);var sz=TextRenderer.MeasureText(label,grid.Font);var r=new RectangleF(e.CellBounds.X+8,e.CellBounds.Y+6,Math.Max(8,Math.Min(e.CellBounds.Width-16,sz.Width+16)),Math.Max(8,e.CellBounds.Height-12));SoftPaint.Fill(g,r,9,SoftPaint.Mix(Theme.Panel,Theme.Category(n.Category),.50f));TextRenderer.DrawText(g,label,grid.Font,Rectangle.Round(r),Theme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);}
   e.Handled=true;
  };grid.ShowCellToolTips=true;grid.CellToolTipTextNeeded+=(s,e)=>{if(e.RowIndex>=0&&e.RowIndex<rows.Count)e.ToolTipText=rows[e.RowIndex].Path+"\n"+Theme.Size(rows[e.RowIndex].Bytes)+"\n"+ProRules.Cleanup(rows[e.RowIndex]);};
  grid.SelectionChanged+=(s,e)=>{if(!changing&&grid.SelectedRows.Count>0&&grid.CurrentCell!=null&&grid.CurrentCell.RowIndex>=0&&grid.CurrentCell.RowIndex<rows.Count)SelectEntry(rows[grid.CurrentCell.RowIndex]);};
  grid.CellClick+=(s,e)=>{if(e.ColumnIndex==0)ToggleMark(e.RowIndex);};grid.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space&&grid.CurrentCell!=null){ToggleMark(grid.CurrentCell.RowIndex);e.Handled=true;e.SuppressKeyPress=true;}};grid.CellDoubleClick+=(s,e)=>{if(e.ColumnIndex>0&&e.RowIndex>=0&&e.RowIndex<rows.Count)NavigateOrOpen(rows[e.RowIndex]);};grid.ColumnHeaderMouseClick+=(s,e)=>{if(e.ColumnIndex>0)SortRows(e.ColumnIndex-1);};
  var menu=new ContextMenuStrip{Renderer=new SoftMenuRenderer(),BackColor=Theme.Panel,ForeColor=Theme.Text};menu.Items.Add("Открыть в Проводнике",null,(s,e)=>OpenExplorer(selected));menu.Items.Add("Копировать путь",null,(s,e)=>CopyPath());menu.Items.Add("Свойства",null,(s,e)=>ShowEntry());
  grid.ContextMenuStrip=menu;grid.CellMouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right&&e.RowIndex>=0&&e.RowIndex<rows.Count){grid.CurrentCell=grid.Rows[e.RowIndex].Cells[0];SelectEntry(rows[e.RowIndex]);}};
  split.Panel2.Controls.Add(grid);layout.Controls.Add(split,0,4);

  var bottom=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=2,Margin=new Padding(0,3,0,0)};
  bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  detail=ReadPath("Выберите кандидата на очистку.");bottom.Controls.Add(detail,0,0);
  var actions=Bar();open=ButtonText("Проводник",105,false);trash=ButtonText("В карантин",116,false);trash.ForeColor=Color.FromArgb(255,160,151);copy=ButtonText("Копировать путь",135,false);props=ButtonText("Свойства",98,false);
  actions.Controls.Add(open);actions.Controls.Add(copy);actions.Controls.Add(props);actions.Controls.Add(trash);BuildSelection(actions);
  bottom.Controls.Add(actions,0,1);open.Click+=(s,e)=>OpenExplorer(selected);trash.Click+=(s,e)=>Recycle();copy.Click+=(s,e)=>CopyPath();props.Click+=(s,e)=>ShowEntry();layout.Controls.Add(bottom,0,5);

  var foot=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,RowCount=2,Margin=Padding.Empty};
  foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));foot.RowStyles.Add(new RowStyle(SizeType.AutoSize));foot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  status=ReadPath("Готово к сканированию");foot.Controls.Add(status,0,0);progress=new SoftProgress{Width=100,Height=20,Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=0,Visible=false,Margin=new Padding(4)};foot.Controls.Add(progress,1,0);
  scanNote=LabelText("Только кандидаты на очистку. Проверьте необходимость перед удалением.",9,Theme.Muted,FontStyle.Regular);scanNote.MaximumSize=new Size(620,0);foot.Controls.Add(scanNote,0,1);foot.SetColumnSpan(scanNote,2);layout.Controls.Add(foot,0,6);

  tips.SetToolTip(mode,"Область анализа. Возраст — по дате последнего изменения, не по использованию.");tips.SetToolTip(category,"Фильтр по типу файла");tips.SetToolTip(dupe,"Сравнить файлы от 1 МиБ по полному SHA-256");tips.SetToolTip(detail,"Полный путь и размер выбранного объекта. Можно выделить и скопировать.");
  LoadDrives();UpdateActions();
  Shown+=(s,e)=>{var wa=Screen.FromControl(this).WorkingArea;MinimumSize=new Size(Math.Min(MinimumSize.Width,wa.Width),Math.Min(MinimumSize.Height,wa.Height));ReflowBars();FitSplitter();};
  Resize+=(s,e)=>{if(WindowState!=FormWindowState.Minimized)ReflowBars();};
  KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.F){search.Focus();e.SuppressKeyPress=true;}else if(e.Alt&&e.KeyCode==Keys.Up&&folder!=null&&folder.Parent!=null){Navigate(folder.Parent);e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Escape&&busy&&cts!=null){cts.Cancel();e.Handled=true;}};
  FormClosing+=(s,e)=>{CancelFilter();if(busy){e.Cancel=true;closeWhenDone=true;if(cts!=null)cts.Cancel();status.Text="Остановка операции перед закрытием…";}};
  ResumeLayout(true);
 }
 public void ToggleSnowForTest(){snowButton.PerformClick();}
 readonly List<FlowLayoutPanel> bars=new List<FlowLayoutPanel>();
 bool reflowing;bool closeWhenDone;FlowLayoutPanel headerBar,legendBar;NightChrome winterHeader;Button snowButton;
 FlowLayoutPanel Bar(){
  var f=new WrappingBar{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0,1,0,1),Padding=new Padding(7,4,7,4),BackColor=Theme.Panel};
  bars.Add(f);return f;
 }
 void ReflowBars(){
  if(reflowing||!IsHandleCreated)return;reflowing=true;
  try{
   int h=ClientSize.Height;int unit=Math.Max(1,Font.Height);
   bool compact=h<unit*32;if(headline!=null)headline.Visible=ClientSize.Width<800;
   if(headerBar!=null)headerBar.Visible=!compact;if(winterHeader!=null)winterHeader.Compact(compact||h<unit*35);
   if(legendBar!=null)legendBar.Visible=!compact;
   if(scanNote!=null)scanNote.Visible=!compact;
   foreach(var f in bars){
    if(f.Parent==null||f.IsDisposed)continue;int w=Math.Max(150,f.Parent.ClientSize.Width-f.Parent.Padding.Horizontal-f.Margin.Horizontal);
    if(f.MaximumSize.Width!=w)f.MaximumSize=new Size(w,0);
    if(f.AutoSize)f.AutoSize=false;
    f.Dock=DockStyle.Top;
    int needed=f.GetPreferredSize(new Size(w,0)).Height+2;
    if(f.Height!=needed)f.Height=needed;
    f.PerformLayout();
   }
   PerformLayout();if(split!=null&&viewMode.SelectedIndex==0&&!split.Panel1Collapsed&&!split.Panel2Collapsed){var wish=ClientSize.Width<Font.Height*53?Orientation.Horizontal:Orientation.Vertical;if(split.Orientation!=wish){split.Orientation=wish;FitSplitter();}}
  }finally{reflowing=false;}
 }
 public void CheckLayout(){
  var report=new List<string>();report.Add("MoOLVa PC Cleaner 3.0 • проверка интерфейса");report.Add("Дата: "+DateTime.Now.ToString("G"));report.Add("Шрифт: "+Font.Name+" "+Font.Size+" pt");
  var wa=Screen.FromControl(this).WorkingArea;report.Add("Рабочая область: "+wa.Width+" x "+wa.Height);
  WindowState=FormWindowState.Normal;
  foreach(var target in new[]{new Size(1024,650),new Size(1280,720),new Size(1600,900),new Size(1920,1080)}){
   Width=Math.Min(wa.Width,target.Width);Height=Math.Min(wa.Height,target.Height);Location=wa.Location;ReflowBars();PerformLayout();Application.DoEvents();FitSplitter();
   report.Add("Окно: "+Width+" x "+Height+"; область карты/списка: "+split.ClientSize);
   int clipped=0;
   foreach(var bar in bars){
    if(!bar.Visible)continue;
    foreach(Control c in bar.Controls){
     if(!c.Visible)continue;
     if(c.Left<0||c.Top<0||c.Right>bar.ClientSize.Width+2||c.Bottom>bar.ClientSize.Height+2){report.Add("  Выход за границы: "+c.Text+" "+c.Bounds+" / "+bar.ClientSize);clipped++;}
     var button=c as Button;if(button!=null){var sz=TextRenderer.MeasureText(button.Text,button.Font);if(sz.Width>button.ClientSize.Width-button.Padding.Horizontal||sz.Height>button.ClientSize.Height-button.Padding.Vertical){report.Add("  Возможное обрезание текста: "+button.Text);clipped++;}}
    }
   }
   report.Add(clipped==0?"  Видимые элементы: проверка границ пройдена.":"  Замечаний: "+clipped);
  }
  WindowState=FormWindowState.Maximized;ReflowBars();FitSplitter();
  string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"MoOLVa_UI_Check_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".txt");
  try{File.WriteAllLines(path,report,new UTF8Encoding(true));SoftAlert.Show("Отчёт проверки: "+path,"Проверка интерфейса");}catch(Exception x){SoftAlert.Show(x.Message);}
 }
 void FitSplitter(){if(split==null||split.Panel1Collapsed||split.Panel2Collapsed)return;int h=split.Orientation==Orientation.Vertical?split.ClientSize.Width:split.ClientSize.Height;if(h>30)split.SplitterDistance=Math.Max(1,Math.Min(h-split.SplitterWidth-1,(int)(h*(split.Orientation==Orientation.Vertical?0.34:0.35))));}
 void ChangeView(){if(split==null)return;split.Panel1Collapsed=false;split.Panel2Collapsed=false;if(viewMode.SelectedIndex==2)split.Panel2Collapsed=true;else if(viewMode.SelectedIndex==3)split.Panel1Collapsed=true;else{split.Orientation=viewMode.SelectedIndex==1||ClientSize.Width<Font.Height*53?Orientation.Horizontal:Orientation.Vertical;FitSplitter();}}
 SoftField ReadPath(string t){return new SoftField{Text=t,ReadOnly=true,TabStop=false,Dock=DockStyle.Fill,BackColor=SoftPaint.Field,ForeColor=Theme.Muted,Margin=new Padding(0,2,0,2),Font=new Font("Segoe UI",ProConfig.Font(10))};}
 void CopyPath(){if(selected!=null)try{Clipboard.SetText(selected.Path);status.Text="Путь скопирован.";}catch(Exception x){SoftAlert.Show(x.Message);}}
 void ShowEntry(){if(selected==null)return;var n=selected;
  using(var f=new NightDialog{Text="Свойства объекта",StartPosition=FormStartPosition.CenterParent,Size=new Size(690,350),MinimumSize=new Size(380,240),BackColor=Theme.Back,ForeColor=Theme.Text,Font=Font,AutoScaleMode=AutoScaleMode.Dpi}){
   var b=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,WordWrap=true,ScrollBars=ScrollBars.Vertical,BackColor=Theme.Panel,ForeColor=Theme.Text,Font=Font,Text="Имя: "+n.Name+"\r\n\r\nПуть: "+n.Path+"\r\n\r\nРазмер: "+Theme.Size(n.Bytes)+" ("+n.Bytes.ToString("N0")+" байт)\r\nТип: "+n.Category+(n.Dir?"\r\nФайлов: "+n.Files.ToString("N0")+"\r\nПапок: "+n.Folders.ToString("N0"):"\r\nИзменён: "+n.Modified.ToLocalTime().ToString("G"))+(n.Incomplete?"\r\nДанные неполные":"")};f.Controls.Add(b);f.ShowDialog(this);
  }
 }
 void ShowStatistics(){
  if(data==null||busy)return;
  var grouped=data.Files.Where(n=>!n.Removed).GroupBy(n=>n.Category).Select(g=>new{Category=g.Key,Size=g.Sum(n=>n.Bytes),Count=g.Count()}).OrderByDescending(g=>g.Size).ToList();
  using(var f=new NightDialog{Text="Статистика по источнику",StartPosition=FormStartPosition.CenterParent,Size=new Size(760,540),MinimumSize=new Size(440,320),BackColor=Theme.Back,ForeColor=Theme.Text,Font=Font,AutoScaleMode=AutoScaleMode.Dpi}){
   var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Theme.Panel,EnableHeadersVisualStyles=false,BorderStyle=BorderStyle.None};
   g.DefaultCellStyle.BackColor=Theme.Panel;g.DefaultCellStyle.ForeColor=Theme.Text;g.ColumnHeadersDefaultCellStyle.BackColor=Theme.Back;g.ColumnHeadersDefaultCellStyle.ForeColor=Theme.Text;
   g.Columns.Add("category","Категория");g.Columns.Add("size","Размер");g.Columns.Add("count","Файлов");g.Columns.Add("share","Доля");
   foreach(var item in grouped){int i=g.Rows.Add(item.Category,Theme.Size(item.Size),item.Count.ToString("N0"),data.Root.Bytes>0?((double)item.Size/data.Root.Bytes*100).ToString("0.0")+"%":"0%");g.Rows[i].Cells[0].Style.BackColor=Theme.Category(item.Category);g.Rows[i].Cells[0].Style.ForeColor=Color.White;}
   var note=new TextBox{Dock=DockStyle.Top,Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,Height=60,ScrollBars=ScrollBars.Vertical,BackColor=Theme.Back,ForeColor=Theme.Text,Text=data.Root.Path+"\r\n"+Theme.Size(data.Root.Bytes)+" • "+data.Root.Files.ToString("N0")+" файлов"+(data.Partial?" • частичные данные":"")};
   f.Controls.Add(g);f.Controls.Add(note);f.ShowDialog(this);
  }
 }
 Label LabelText(string t,float sz,Color c,FontStyle f){return new Label{Text=t,AutoSize=true,ForeColor=c,Font=new Font("Segoe UI",ProConfig.Font(sz),f),Margin=new Padding(0,3,0,3)};}
 Button ButtonText(string t,int w,bool primary){var b=new WinterButton{Text=t,MinimumSize=new Size(w,32),AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(7,3,7,3),FlatStyle=FlatStyle.Flat,BackColor=primary?Theme.Accent:Theme.Panel,ForeColor=primary?Theme.Back:Theme.Text,Font=new Font("Segoe UI",ProConfig.Font(10),FontStyle.Bold),Margin=new Padding(3,3,3,3),Cursor=Cursors.Hand};b.FlatAppearance.BorderColor=primary?Theme.Accent:Theme.Line;if(ProConfig.Winter){b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(163,235,196):Color.FromArgb(39,81,78);b.FlatAppearance.MouseDownBackColor=Color.FromArgb(80,153,132);b.FlatAppearance.BorderSize=1;}return b;}
 SoftCombo Combo(int w){return new SoftCombo{Width=w,Font=Font,BackColor=SoftPaint.Field,ForeColor=Theme.Text,Margin=new Padding(3,4,3,3)};}
 bool scanning;string queuedSource;
 void LoadDrives(){foreach(var d in DriveInfo.GetDrives()){try{if(d.IsReady&&(d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable))drives.Items.Add(d.Name);}catch{}}if(drives.Items.Count>0)drives.SelectedIndex=0;}
 void ResetSource(string path){
  if(String.Equals(rootPath,path,StringComparison.OrdinalIgnoreCase))return;
  rootPath=path;CancelFilter();changing=true;data=null;folder=null;selected=null;marked.Clear();duplicates.Clear();dupReady=false;rows.Clear();grid.RowCount=0;grid.ClearSelection();grid.Enabled=true;changing=false;map.Set(null);
  headline.Text="Диск не исследован";summary.Text="Кандидаты на очистку";crumb.Text=path;detail.Text="Нажмите «Сканировать», чтобы проверить новый источник.";scanNote.Text="Только кандидаты на очистку. Проверьте перед удалением.";UpdateActions();
 }
 void SetDrive(){if(drives.SelectedItem==null)return;string path=drives.SelectedItem.ToString();if(busy){if(scanning){queuedSource=path;cts.Cancel();status.Text="Остановка старого сканирования…";}return;}ResetSource(path);try{DriveInfo d=new DriveInfo(rootPath);storage.Text=Theme.Size(d.TotalSize-d.TotalFreeSpace)+" занято • "+Theme.Size(d.AvailableFreeSpace)+" свободно / "+Theme.Size(d.TotalSize);tips.SetToolTip(storage,rootPath+" • "+storage.Text);}catch{storage.Text=rootPath;}status.Text="Источник для следующего сканирования: "+rootPath;}
 void ChooseFolder(){using(var dlg=new FolderBrowserDialog{Description="Выберите папку для анализа",ShowNewFolderButton=false}){if(dlg.ShowDialog()==DialogResult.OK){ResetSource(dlg.SelectedPath);drives.SelectedIndex=-1;storage.Text=Path.GetFileName(rootPath.TrimEnd('\\'));if(String.IsNullOrEmpty(storage.Text))storage.Text=rootPath;if(storage.Text.Length>35)storage.Text=storage.Text.Substring(0,32)+"…";tips.SetToolTip(storage,rootPath);status.Text="Источник для следующего сканирования: "+rootPath;}}}
 internal string ExerciseDropdowns(){
  int count=drives.Items.Count;if(count==0)throw new InvalidOperationException("No fixed drives.");
  int first=drives.SelectedIndex<0?0:drives.SelectedIndex;
  if(count==1)drives.Items.Add(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory),"MoOLVaTestSource"));
  int second=(first+1)%drives.Items.Count;
  // Seed the same synthetic demo used for screenshots. Switching source must discard it.
  PrepareWinterPreview();Application.DoEvents();
  drives.ExerciseSelection(second);
  if(!String.Equals(rootPath,drives.SelectedItem.ToString(),StringComparison.OrdinalIgnoreCase)||data!=null||folder!=null||rows.Count!=0||marked.Count!=0||trash.Enabled||batchButton.Enabled)throw new InvalidOperationException("Old source state survived drive switch.");
  for(int i=0;i<4;i++){drives.ExerciseSelection(first);drives.ExerciseSelection(second);}
  drives.ExerciseSelection(first);if(count==1)drives.Items.RemoveAt(1);
  mode.ExerciseSelection(2);mode.ExerciseSelection(8);mode.ExerciseSelection(0);
  category.ExerciseSelection(1);category.ExerciseSelection(0);
  viewMode.ExerciseSelection(2);viewMode.ExerciseSelection(3);viewMode.ExerciseSelection(0);
  return "PASS: "+count+" real fixed drive(s); repeated selection, reopen and keyboard close; drive source reset; mode, category and view selectors.";
 }
 internal string ExerciseSourceScan(string source,int expected){
  if(busy)throw new InvalidOperationException("Scan already running.");
  ResetSource(source);StartScan();var watch=Stopwatch.StartNew();
  while(busy||filterBusy){Application.DoEvents();Thread.Sleep(10);if(watch.ElapsedMilliseconds>30000)throw new TimeoutException("Secondary source UI scan timed out.");}
  if(data==null||data.Root.Files!=expected||rows.Count!=expected||!String.Equals(data.Root.Path,source,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Secondary source results did not reach UI.");
  if(rows.Any(n=>!ProRules.NeedsReview(n)))throw new InvalidOperationException("Unverified alternate-volume entries can be bulk marked.");
  return "PASS: actual UI scan of secondary volume returned "+rows.Count+" review-only candidates.";
 }
 async void StartScan(){
  if(busy||String.IsNullOrEmpty(rootPath))return;string path=rootPath;
  try{Safety.CheckAncestors(path);if(Safety.ProtectedPath(path)||!new[]{DriveType.Fixed,DriveType.Removable}.Contains(new DriveInfo(Path.GetPathRoot(path)).DriveType))throw new IOException("Выберите обычную папку на локальном диске. Системные папки исключены.");}catch(Exception x){SoftAlert.Show(x.Message);return;}
  CancelFilter();marked.Clear();busy=true;scanning=true;queuedSource=null;changing=true;data=null;duplicates.Clear();dupReady=false;folder=null;selected=null;rows.Clear();grid.RowCount=0;grid.Enabled=true;changing=false;map.Set(null);headline.Text="Сканирование…";summary.Text=path;crumb.Text=path;cts=new CancellationTokenSource();progress.Visible=true;progress.MarqueeAnimationSpeed=25;UpdateActions();
  var token=cts.Token;var p=new Progress<string>(v=>{if(scanning&&!token.IsCancellationRequested&&queuedSource==null)status.Text=v;});
  try{var found=await Task.Run(()=>new Scanner(token,v=>((IProgress<string>)p).Report(v)).Run(path));if(queuedSource!=null||closeWhenDone)return;data=found;folder=data.Root;mode.SelectedIndex=8;search.Clear();category.SelectedIndex=0;RefreshView();status.Text=String.Format("{0} • {1:N0} кандидатов • проверено {2:N0} • исключено {3:N0} • ошибок {4:N0} • ссылок {5:N0}",data.Partial?"Частичный результат":data.Root.Files==0?"Нет распознанных кандидатов":"Сканирование завершено",data.Root.Files,data.Visited,data.Excluded,data.Errors,data.Skipped);scanNote.Text=data.Partial?"Частичный результат: отмена, лимит 1,5 млн объектов, ссылки или ошибки доступа.":"Системные и личные файлы исключены. Кандидаты требуют проверки; объём логический.";}
  catch(Exception x){status.Text="Ошибка: "+x.Message;SoftAlert.Show(x.Message,"Сканирование");}
  finally{busy=false;scanning=false;progress.Visible=false;cts.Dispose();cts=null;string next=queuedSource;queuedSource=null;UpdateActions();if(closeWhenDone)BeginInvoke(new Action(Close));else if(next!=null){ResetSource(next);SetDrive();StartScan();}}
 }
 void UpdateActions(){if(toolsButton!=null)toolsButton.Enabled=!busy&&!filterBusy;scan.Enabled=!busy&&!String.IsNullOrEmpty(rootPath);cancel.Enabled=busy;drives.Enabled=!busy||scanning;choose.Enabled=!busy;mode.Enabled=!busy;category.Enabled=!busy;search.Enabled=!busy;export.Enabled=!busy&&!filterBusy&&data!=null;dupe.Enabled=!busy&&!filterBusy&&data!=null;stats.Enabled=!busy&&data!=null;copy.Enabled=!busy&&selected!=null;props.Enabled=!busy&&selected!=null;up.Enabled=!busy&&folder!=null&&folder.Parent!=null;rootBtn.Enabled=!busy&&data!=null;open.Enabled=!busy&&!filterBusy&&selected!=null;trash.Enabled=!busy&&!filterBusy&&selected!=null&&!selected.Dir&&!selected.Removed;UpdateMarks();}
 async void FindDuplicates(){
  if(data==null||busy)return;
  if(SoftAlert.Show("Проверить файлы от 1 МиБ с одинаковым размером по полному SHA-256? Это может занять время. Ничего не удаляется автоматически.","Дубликаты",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  busy=true;dupReady=false;duplicates.Clear();cts=new CancellationTokenSource();CancellationToken token=cts.Token;progress.Visible=true;progress.MarqueeAnimationSpeed=25;UpdateActions();
  var p=new Progress<string>(v=>{if(busy)status.Text=v;});
  int failed=0;int groups=0;
  try{
   var found=await Task.Run(()=>{
    var answer=new List<Entry>();long count=0;var watch=Stopwatch.StartNew();long lastUpdate=0;
    var sets=data.Files.Where(n=>!n.Removed&&n.Bytes>=1048576).GroupBy(n=>n.Bytes).Where(g=>g.Count()>1);
    byte[] buffer=new byte[1024*1024];
    foreach(var set in sets){
     if(token.IsCancellationRequested)break;var hashes=new Dictionary<string,List<Entry>>();
     foreach(var n in set){
      if(token.IsCancellationRequested)break;
      try{
       count++;if(watch.ElapsedMilliseconds-lastUpdate>250){lastUpdate=watch.ElapsedMilliseconds;((IProgress<string>)p).Report("SHA-256: "+count.ToString("N0")+" • "+n.Name);}
       Safety.CheckAncestors(n.Path);var info=new FileInfo(n.Path);if(info.Length!=n.Bytes||info.LastWriteTimeUtc!=n.Modified)continue;
       string hash;using(var fs=new FileStream(n.Path,FileMode.Open,FileAccess.Read,FileShare.Read,buffer.Length,FileOptions.SequentialScan))using(var sha=SHA256.Create()){
        int read;while((read=fs.Read(buffer,0,buffer.Length))>0){if(token.IsCancellationRequested)break;sha.TransformBlock(buffer,0,read,buffer,0);}
        if(token.IsCancellationRequested)break;sha.TransformFinalBlock(new byte[0],0,0);hash=Convert.ToBase64String(sha.Hash);
       }
       if(!hashes.ContainsKey(hash))hashes[hash]=new List<Entry>();hashes[hash].Add(n);
      }catch{failed++;}
     }
     if(token.IsCancellationRequested)break;
     foreach(var h in hashes.Values.Where(l=>l.Count>1)){groups++;foreach(var n in h)n.DuplicateGroup=groups;answer.AddRange(h);}
    }
    return answer;
   });
   duplicates=found;dupReady=true;mode.SelectedIndex=4;category.SelectedIndex=0;search.Clear();RefreshView();
   status.Text=String.Format("{0} • {1:N0} групп • {2:N0} файлов • {3:N0} ошибок",token.IsCancellationRequested?"Частичный поиск":"Дубликаты проверены",groups,duplicates.Count,failed);
  }catch(Exception x){status.Text="Ошибка SHA-256: "+x.Message;}
  finally{busy=false;progress.Visible=false;cts.Dispose();cts=null;UpdateActions();if(closeWhenDone)BeginInvoke(new Action(Close));}
 }
 void Navigate(Entry n){if(n==null||!n.Dir||busy)return;folder=n;mode.SelectedIndex=0;search.Clear();category.SelectedIndex=0;RefreshView();}
 void NavigateOrOpen(Entry n){if(busy||filterBusy)return;if(n.Dir)Navigate(n);else OpenExplorer(n);}
 async void RefreshView(){
  if(data==null||folder==null)return;CancelFilter();int version=filterVersion;filterCts=new CancellationTokenSource();CancellationToken token=filterCts.Token;
  changing=true;selected=null;if(map.Folder!=folder)map.Set(folder);else{map.Selected=null;map.Invalidate();}
  headline.Text=Theme.Size(folder.Bytes)+"  •  кандидаты в источнике";summary.Text=String.Format("{0:N0} кандидатов   |   {1:N0} папок{2}",folder.Files,folder.Folders,folder.Incomplete?"   |   неполные данные":"");crumb.Text=folder.Path;crumb.SelectionStart=0;
  string q=search.Text.Trim(),cat=category.SelectedItem==null?"Все типы":category.SelectedItem.ToString();int m=mode.SelectedIndex;
  List<Entry> source=m==0?folder.Children.ToList():m==4?duplicates.ToList():data.Files;
  filterBusy=true;grid.Enabled=false;grid.ClearSelection();detail.Text="Фильтрация…";UpdateActions();
  try{
   var result=await FilterRowsAsync(source,m,cat,q,token);
   if(version!=filterVersion||token.IsCancellationRequested||IsDisposed)return;
   rows=result;if(m!=0||q.Length>0||cat!="Все типы"){var display=new Entry(folder.Path,null,true);display.Children=rows;map.Set(display);}else map.Set(folder);grid.RowCount=rows.Count;grid.ClearSelection();grid.Invalidate();
   detail.Text=rows.Count==0&&data.Root.Files==0?"Кандидатов нет по безопасным правилам. Проверьте другой источник или папку.":m==4&&!dupReady?"Нажмите «Дубликаты» для проверки SHA-256.":String.Format("Кандидатов в списке: {0:N0} (до 10 000). Отметки сохраняются между фильтрами.",rows.Count);
  }catch(OperationCanceledException){}catch(Exception x){if(version==filterVersion)detail.Text="Ошибка фильтра: "+x.Message;}
  finally{if(version==filterVersion&&!IsDisposed){filterBusy=false;changing=false;grid.Enabled=true;UpdateActions();}}
 }
 bool ascending;
 void SortRows(int col){if(busy||filterBusy)return;ascending=!ascending;Func<Entry,object> key;switch(col){case 0:key=n=>n.Name;break;case 1:key=n=>n.Bytes;break;case 2:key=n=>n.Category;break;case 3:key=n=>n.Modified;break;default:key=n=>n.Path;break;}rows=(ascending?rows.OrderBy(key):rows.OrderByDescending(key)).ToList();grid.ClearSelection();selected=null;map.Selected=null;map.Invalidate();detail.Text="Выберите кандидата на очистку.";UpdateActions();grid.Invalidate();}
 void SelectEntry(Entry n){if(n==null||busy||filterBusy)return;selected=n;map.Selected=n;map.Invalidate();detail.Text=Theme.Size(n.Bytes)+"   |   "+n.Path;tips.SetToolTip(detail,n.Path+"\n"+Theme.Size(n.Bytes));UpdateActions();}
 void OpenExplorer(Entry n){if(n==null)return;try{string p=n.Path;if(n.Dir&&Directory.Exists(p))Process.Start("explorer.exe","\""+p+"\"");else if(File.Exists(p))Process.Start("explorer.exe","/select,\""+p+"\"");else SoftAlert.Show("Объект больше не существует.");}catch(Exception x){SoftAlert.Show(x.Message);}}
 void Recycle(){Entry n=selected;if(n==null||busy||filterBusy)return;
  try{Safety.ValidateFile(n);string warning=n.Category=="ИИ и модели"?"\nУдаление веса может нарушить работу модели.":ProRules.NeedsReview(n)?"\nЭто ручная проверка: убедитесь, что файл больше не нужен.":" ";
   if(SoftAlert.Show("Переместить файл в обратимый карантин?\n\n"+n.Path+"\n"+Theme.Size(n.Bytes)+warning+"\n\nМесто не освободится: файл останется на том же диске. Восстановление — Инструменты → Карантин.","Подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   Safety.ValidateFile(n);Quarantine.Move(n);
   if(File.Exists(n.Path))throw new IOException("Файл остался на месте.");
   MarkRemoved(n);marked.Remove(n);map.Set(folder);duplicates.Clear();dupReady=false;if(mode.SelectedIndex==4)mode.SelectedIndex=0;RefreshView();status.Text="Файл помещён в карантин.";
  }catch(OperationCanceledException){status.Text="Удаление отменено.";}catch(Exception x){SoftAlert.Show(x.Message,"Очистка");}
 }
 string Csv(string s){if(s==null)s="";if(s.Length>0&&"=+-@\t\r".IndexOf(s[0])>=0)s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
 void Export(){if(data==null)return;if(SoftAlert.Show("CSV содержит имена и пути файлов. Сохранить только локально? Не публикуйте его без проверки.","Экспорт",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;using(var d=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName="MoOLVa_Disk_Report.csv"}){if(d.ShowDialog()!=DialogResult.OK)return;try{using(var w=new StreamWriter(d.FileName,false,new UTF8Encoding(true))){w.WriteLine("Имя;Размер байт;Тип;Путь;Дата изменения UTC;Группа дубликатов");foreach(var n in rows){w.WriteLine(Csv(n.Name)+";"+n.Bytes+";"+Csv(n.Category)+";"+Csv(n.Path)+";"+Csv(n.Dir?"":n.Modified.ToString("o"))+";"+(mode.SelectedIndex==4?n.DuplicateGroup.ToString():""));}w.WriteLine();w.WriteLine("Источник;"+Csv(data.Root.Path));w.WriteLine("Частичные данные;"+data.Partial);w.WriteLine("Ошибок доступа;"+data.Errors);}status.Text="Экспортировано строк: "+rows.Count;}catch(Exception x){SoftAlert.Show(x.Message);}}}
}
static class Program{[STAThread]static int Main(string[] args){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);ProConfig.Load();Theme.Apply();if(args.Contains("--self-test")){Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);return SelfTest.Run(args);}var f=new MainForm();if(args.Contains("--check-ui"))f.Shown+=(s,e)=>f.BeginInvoke(new Action(f.CheckLayout));Application.Run(f);return 0;}}
}
