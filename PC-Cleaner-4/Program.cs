using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
namespace MoOLVa {
partial class Shell {
 static void Check(bool good,string message){if(!good)throw new Exception(message);Console.WriteLine("PASS "+message);}
 void Picture(string name){
  UpdateLayout();var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
  bmp.Render(this);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
  using(var f=File.Create(name+".png"))png.Save(f);
 }
 System.Windows.FrameworkElement FindTile(System.Windows.DependencyObject d){
  if(d==null)return null;
  var f=d as System.Windows.FrameworkElement;if(f!=null&&f.Tag is Entry&&f.ContextMenu!=null)return f;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++){var node=FindTile(VisualTreeHelper.GetChild(d,i));if(node!=null)return node;}return null;
 }
 internal async Task Test(){
  string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MoOLVa4-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);ProConfig.Home=Path.Combine(dir,"profile");Quarantine.JournalRoot=Path.Combine(ProConfig.Home,"journal");
  try{
   string p=Path.Combine(dir,"данные");Directory.CreateDirectory(p);
   Action<string,int> make=(name,size)=>{var file=Path.Combine(p,name);Directory.CreateDirectory(Path.GetDirectoryName(file));using(var f=File.Create(file))f.SetLength(size);File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddDays(-12));};
   make("old.tmp",120);make("copy.tmp",120);make("personal.docx",400);make(@"Windows\protected.tmp",30);make("model.gguf",150);make(@".lmstudio\models\weights.gguf",160);make(@"Downloads\setup.exe",200);
   var a=new Scan().Run(p,CancellationToken.None,_=>{},2);
   Check(a.Files.Count==5&&a.Files.Count(n=>n.ManagedModel&&n.Enabled)==1,"protected files excluded, managed weights selectable, five results: "+a.Files.Count);
   var weight=a.Files.First(n=>n.ManagedModel);Safety.ValidateFile(weight,true);
   bool heldDenied=false;using(var held=File.Open(weight.Path,FileMode.Open,FileAccess.Read,FileShare.None)){try{ModelPolicy.CheckExclusive(weight);}catch(IOException){heldDenied=true;}}
   Check(heldDenied,"busy model refused");ModelPolicy.CheckExclusive(weight);
   var mq=Quarantine.Move(weight);Check(!File.Exists(weight.Path)&&Quarantine.List().Any(x=>x.Original==weight.Path),"managed weight quarantine");Quarantine.Restore(mq);Check(File.Exists(weight.Path)&&FileIdentity.Read(weight.Path)==weight.Identity,"managed weight restore");
   make(@"Msty\models\blobs\sha256-"+new string('a',64),210);make(@"Msty\models\blobs\manifest.json",20);make(@"Windows\.lmstudio\models\protected.gguf",10);
   var aiScan=new Scan().Run(p,CancellationToken.None,_=>{},1);
   Check(aiScan.Files.Any(n=>n.ManagedModel&&n.Enabled&&n.CleanupReason.StartsWith("Msty")),"Msty shared blob selectable with warning");
   Check(aiScan.Files.All(n=>!n.Name.Equals("manifest.json")&&!n.Name.Equals("protected.gguf")),"manifest and protected system excluded");
   File.Delete(Path.Combine(p,@"Msty\models\blobs\sha256-"+new string('a',64)));File.Delete(Path.Combine(p,@"Msty\models\blobs\manifest.json"));File.Delete(Path.Combine(p,@"Windows\.lmstudio\models\protected.gguf"));
   Check(Scan.Duplicates(a.Files,CancellationToken.None,_=>{})==1,"SHA-256 duplicates");
   var temp=a.Files.First(n=>n.Name=="old.tmp");var q=Quarantine.Move(temp);Check(!File.Exists(temp.Path)&&Quarantine.List().Count==1,"quarantine");
   File.WriteAllText(temp.Path,"collision");bool blocked=false;try{Quarantine.Restore(q);}catch(IOException){blocked=true;}
   Check(blocked&&File.ReadAllText(temp.Path)=="collision","collision protection");File.Delete(temp.Path);Quarantine.Restore(q);
   Check(FileIdentity.Read(temp.Path)==temp.Identity,"restore identity");
   File.AppendAllText(temp.Path,"changed");blocked=false;try{Safety.ValidateFile(temp);}catch(IOException){blocked=true;}
   Check(blocked,"changed file blocked");
   Check(new Scan().Run(p,CancellationToken.None,_=>{},1).Files.All(n=>n.Path!=temp.Path),"newly modified temp excluded");
   File.SetLastWriteTimeUtc(temp.Path,DateTime.UtcNow.AddDays(-12));
   Check(new Bin().PreDeleteItem(0,IntPtr.Zero)!=0,"permanent fallback denied");
   using(var db=new History()){db.Save(a);db.Save(new Scan().Run(p,CancellationToken.None,_=>{},1));Check(db.Report(p).Contains("данные"),"SQLite history");}
   var alt=Drives().FirstOrDefault(d=>d.DriveType==DriveType.Fixed&&d.Name!=Path.GetPathRoot(dir));
   if(alt!=null){
    string altDir=Path.Combine(alt.Name,"MoOLVa4-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(altDir);try{
     File.WriteAllText(Path.Combine(altDir,"second.gguf"),"test");BeginScan(p);BeginScan(altDir);
     for(int i=0;i<200&&cancel!=null;i++)await Task.Delay(50);
     Check(result!=null&&result.Root==altDir&&result.Files.Count==1,"switch while scanning / second real volume");
    }finally{Directory.Delete(altDir,true);}
   }
   BeginScan(p);for(int i=0;i<200&&cancel!=null;i++)await Task.Delay(50);
   Check(result!=null&&result.Files.Count==5,"UI scan: "+result?.Files.Count+" "+notice);make(@"Downloads\extra.gguf",170);await Task.Delay(500);Quick();for(int i=0;i<200&&cancel!=null;i++)await Task.Delay(50);
   Check(result!=null&&result.Files.Count==6&&notice.Contains("Обновлено"),"incremental scan: "+notice);
   File.Delete(Path.Combine(p,@"Downloads\extra.gguf"));await Task.Delay(500);Quick();for(int i=0;i<200&&cancel!=null;i++)await Task.Delay(50);
   Check(result!=null&&result.Files.Count==5,"incremental removal");
   var testFile=result.Files.First(n=>n.Enabled);var m=FileMenu(testFile);
   Check(m.Items.OfType<System.Windows.Controls.MenuItem>().Any(n=>Convert.ToString(n.Header).StartsWith("Удалить")&&n.IsEnabled),"file context delete");
   var managedEntry=result.Files.First(n=>n.ManagedModel);Check(FileMenu(managedEntry).Items.OfType<System.Windows.Controls.MenuItem>().Any(n=>Convert.ToString(n.Header).StartsWith("Удалить")&&n.IsEnabled),"model context delete enabled");
   make("private.jpg",2*1024*1024);var readOnly=new Scan{Inventory=true}.Run(p,CancellationToken.None,_=>{},1);
   Check(readOnly.Files.Any(n=>n.Name=="private.jpg"&&n.Locked),"large personal photo read-only");
   Check(new Scan().Run(p,CancellationToken.None,_=>{},1).Files.All(n=>n.Name!="private.jpg"),"personal photo hidden by default");
   Check(FileMenu(readOnly.Files.First(n=>n.Name=="private.jpg")).Items.OfType<System.Windows.Controls.MenuItem>().Any(n=>Convert.ToString(n.Header).StartsWith("Удалить")&&!n.IsEnabled),"protected personal context delete blocked");
   Select(3);await Task.Delay(350);Check(shown.Any(n=>n.ManagedModel&&n.Enabled),"AI list model enabled");
   var modelRow=shown.First(n=>n.ManagedModel);grid.SelectedItem=modelRow;Toggle();Check(modelRow.Mark,"model can be marked using table selection");grid.SelectedItem=modelRow;Toggle();Check(!modelRow.Mark,"model mark can be cleared");Picture("AI");
   Select(2);Check(shown.Count==5,"managed model selectable");
   shown[0].Mark=true;query="no-match";Refresh();Check(counter.Text.EndsWith("1"),"hidden marks");
   foreach(int i in new[]{3,4,5,6,7,8,9,10}){Select(i);await Task.Delay(75);}
   theme=0;zoom=100;Width=1420;Height=930;Select(0);await Task.Delay(600);
   int k=0;
   foreach(string s in new[]{"Models/model-A.gguf","Downloads/package.zip","Downloads/setup.exe","Cache/cache.tmp","Cache/old.tmp","Models/model-B.gguf","Images/archive.iso","Downloads/tools.7z","Temp/video.part"}){
    var n=new Entry(@"D:\Пример\"+s.Replace('/','\\'),null,false){Bytes=new long[]{10600,5300,3150,1900,1150,4800,2400,770,910}[k++]*1048576L,Modified=DateTime.UtcNow.AddDays(-20),CleanupReason="Проверить"};
    if(n.Name.EndsWith(".tmp"))n.Category="Кеш и дампы";if(n.Name.EndsWith(".exe"))n.Category="Установщики";result.Files.Add(n);
   }
   result.Files=result.Files.Where(n=>n.Identity==null).OrderByDescending(n=>n.Bytes).ToList();root=@"D:\Пример";notice="Демонстрационные файлы  ·  проверка интерфейса";
   Select(0);await Task.Delay(1600);Check(cpuDial!=null&&ramDial!=null&&gpuDial!=null&&diskDial!=null&&live.RamTotal>0,"live dashboard gauges and RAM");Picture("Overview");Select(11);await Task.Delay(750);Picture("Hardware");Select(7);await Task.Delay(600);Picture("Storage");Select(1);await Task.Delay(425);Picture("Map");
   var tile=FindTile(chart);Check(tile!=null&&tile.ContextMenu!=null,"real map tile context menu");
   tile.ContextMenu.PlacementTarget=tile;tile.ContextMenu.IsOpen=true;await Task.Delay(250);var menu=tile.ContextMenu;menu.UpdateLayout();if(menu.ActualWidth>0&&menu.ActualHeight>0){
    var bmpMenu=new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth),(int)Math.Ceiling(menu.ActualHeight),96,96,PixelFormats.Pbgra32);
    bmpMenu.Render(menu);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmpMenu));using(var stream=File.Create("Menu.png"))enc.Save(stream);}
   tile.ContextMenu.IsOpen=false;
   mapView=1;Refresh();await Task.Delay(300);Picture("Ring");mapView=2;Refresh();await Task.Delay(300);Picture("Tree");mapView=0;
   Width=1024;Height=740;zoom=150;Select(10);await Task.Delay(550);Picture("Scale");
   zoom=100;Select(2);await Task.Delay(350);Picture("List");
   Check(grid!=null&&grid.ActualWidth>300&&grid.Items.Count==9,"adaptive grid");
   File.WriteAllText("PASS.txt","Windows x64: model selection and context menu, busy model refusal, Msty shared weight, model quarantine/restore, protected system and manifest, Aurora dashboard, live memory, map/menu/ring/tree, protected menu, read-only inventory, scan, incremental refresh, safety, UI, quarantine, SQLite and duplicate checks passed. Test files only.");
  }finally{Directory.Delete(dir,true);}
 }
}
class Program{
 [STAThread]static int Main(string[] args){
  try{
   var app=new Application();var w=new Shell();
   if(args.Contains("--self-test")){
    w.Loaded+=async (s,e)=>{try{await w.Test();app.Shutdown(0);}catch(Exception x){File.WriteAllText("FAIL.txt",x.ToString());app.Shutdown(1);}};
   }else app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.Message,"MoOLVa");e.Handled=true;};
   return app.Run(w);
  }catch(Exception x){if(args.Contains("--self-test"))File.WriteAllText("FAIL.txt",x.ToString());else MessageBox.Show(x.Message,"MoOLVa");return 1;}
 }
}
}
