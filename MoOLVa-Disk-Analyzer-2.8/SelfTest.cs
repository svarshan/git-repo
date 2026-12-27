using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
namespace MoOLVa{
static class SelfTest{
 static void Fixture(string root,string relative,long length,DateTime time){string path=Path.Combine(root,relative);Directory.CreateDirectory(Path.GetDirectoryName(path));using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write))stream.SetLength(length);File.SetLastWriteTimeUtc(path,time);}
 public static int Run(string[] args){
  string report=args.Length>1?args[Array.IndexOf(args,"--self-test")+1]:"self-test.txt";
  string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Temp","MoOLVaTest_"+Guid.NewGuid().ToString("N"));
  string previous=ProConfig.History;string previousJournal=Quarantine.JournalRoot;string secondary=null;
  try{
   Directory.CreateDirectory(root);string data=Path.Combine(root,"data");Directory.CreateDirectory(data);
   DateTime old=DateTime.UtcNow.AddDays(-15);File.WriteAllBytes(Path.Combine(data,"cache.tmp"),new byte[120]);File.SetLastWriteTimeUtc(Path.Combine(data,"cache.tmp"),old);File.WriteAllBytes(Path.Combine(data,"report.log"),new byte[70]);File.SetLastWriteTimeUtc(Path.Combine(data,"report.log"),old);File.WriteAllText(Path.Combine(data,"personal.docx"),"keep");File.WriteAllText(Path.Combine(data,"new.tmp"),"recent");File.WriteAllText(Path.Combine(data,"driver.sys"),"keep");File.SetLastWriteTimeUtc(Path.Combine(data,"driver.sys"),old);File.WriteAllText(Path.Combine(data,"hidden.tmp"),"keep");File.SetLastWriteTimeUtc(Path.Combine(data,"hidden.tmp"),old);File.SetAttributes(Path.Combine(data,"hidden.tmp"),FileAttributes.Hidden);
   ProConfig.History=Path.Combine(root,"snapshots");
   var a=new Scanner(CancellationToken.None,_=>{}).Run(data);
   if(a.Partial||a.Root.Files!=2||a.Root.Bytes!=190||a.Files.Any(n=>String.IsNullOrEmpty(n.CleanupReason)))throw new Exception("Scan total or category failed.");
   Quarantine.JournalRoot=Path.Combine(root,"journal");var sample=a.Files.First(n=>n.Name=="cache.tmp");var q=Quarantine.Move(sample);
   if(File.Exists(sample.Path)||!File.Exists(q.Stored)||Quarantine.List().Count!=1)throw new Exception("Quarantine move failed.");
   File.WriteAllText(sample.Path,"do not overwrite");bool blocked=false;try{Quarantine.Restore(q);}catch(IOException){blocked=true;}
   if(!blocked||File.ReadAllText(sample.Path)!="do not overwrite")throw new Exception("Restore collision guard failed.");
   File.Delete(sample.Path);Quarantine.Restore(q);
   if(!File.Exists(sample.Path)||new FileInfo(sample.Path).Length!=sample.Bytes||Quarantine.List().Count!=0)throw new Exception("Quarantine restore failed.");
   string snap=HistoryStore.Write(a,CancellationToken.None);
   File.WriteAllBytes(Path.Combine(data,"report.log"),new byte[90]);File.SetLastWriteTimeUtc(Path.Combine(data,"report.log"),old);File.WriteAllBytes(Path.Combine(data,"more.tmp"),new byte[50]);File.SetLastWriteTimeUtc(Path.Combine(data,"more.tmp"),old);if(!String.IsNullOrEmpty(ProRules.Candidate(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Temp","x.tmp"),old,FileAttributes.Normal)))throw new Exception("Protected path allowed.");if(!ProRules.PendingUpdater(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"msty-updater","pending","Msty_x64.exe")))throw new Exception("Updater rule failed.");
   var b=new Scanner(CancellationToken.None,_=>{}).Run(data);int count;
   var changes=HistoryStore.Compare(b,HistoryStore.Read(snap,CancellationToken.None),CancellationToken.None,out count);
   if(count!=2||changes.Count!=2||b.Root.Bytes!=260)throw new Exception("Snapshot comparison failed.");
   string systemRoot=Path.GetPathRoot(Environment.SystemDirectory);var alternate=DriveInfo.GetDrives().FirstOrDefault(d=>d.IsReady&&d.DriveType==DriveType.Fixed&&!String.Equals(d.Name,systemRoot,StringComparison.OrdinalIgnoreCase));
   if(alternate==null)throw new Exception("Secondary fixed volume required for integration test.");
   string basePath=String.Equals(Path.GetPathRoot(AppDomain.CurrentDomain.BaseDirectory),alternate.Name,StringComparison.OrdinalIgnoreCase)?AppDomain.CurrentDomain.BaseDirectory:alternate.Name;
   secondary=Path.Combine(basePath,"MoOLVaSecondary_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(secondary);
   Fixture(secondary,@"Downloads\Setup.exe",20,old);Fixture(secondary,@"AI\model.gguf",30,old);Fixture(secondary,@"Temp\cache.tmp",10,old);Fixture(secondary,@"Archive\backup.zip",64L*1024*1024,old);Fixture(secondary,@"Images\install.iso",64L*1024*1024,old);
   Fixture(secondary,@"Docs\personal.docx",20,old);Fixture(secondary,@"Temp\recent.tmp",10,DateTime.UtcNow);Fixture(secondary,@"Windows\system.tmp",10,old);Fixture(secondary,@"Games\game.zip",64L*1024*1024,old);Fixture(secondary,@"AI\driver.sys",10,old);Fixture(secondary,@".ollama\models\protected.gguf",30,old);
   var other=new Scanner(CancellationToken.None,_=>{}).Run(secondary);
   if(other.Root.Files!=5||other.Files.Any(n=>!ProRules.NeedsReview(n))||other.Excluded<5)throw new Exception("Secondary volume allowlist failed: "+other.Root.Files+" candidates, "+other.Excluded+" exclusions.");
   foreach(var n in other.Files)Safety.ValidateFile(n);
   string selectorReport;string otherReport;using(var regression=new MainForm()){regression.WindowState=FormWindowState.Normal;regression.StartPosition=FormStartPosition.Manual;regression.Location=new Point(0,0);regression.Show();Application.DoEvents();regression.Activate();Application.DoEvents();selectorReport=regression.ExerciseDropdowns();otherReport=regression.ExerciseSourceScan(secondary,5);regression.Close();}
   File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"selector-test.txt"),selectorReport+"\r\n"+otherReport+"\r\nPASS: actual secondary drive fixture, five allowed review-only files, protected and personal exclusions; revalidation passed.",Encoding.UTF8);
   using(var form=new MainForm()){form.CreateControl();
    try{form.WindowState=FormWindowState.Normal;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(0,0);form.ClientSize=new Size(1440,870);form.Show();Application.DoEvents();form.PrepareWinterPreview();form.Activate();Application.DoEvents();ProConfig.Snow=true;form.RefreshSnow();for(int i=0;i<8;i++){Application.DoEvents();Thread.Sleep(60);}using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));using(var g=Graphics.FromImage(bmp))form.PreviewSnow(g);bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"Winter-preview.png"),ImageFormat.Png);}bool started=form.SnowRunning;form.ToggleSnowForTest();Application.DoEvents();if(!form.SnowStopped)throw new Exception("Snow did not stop.");using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"Snow-off-preview.png"),ImageFormat.Png);}bool stopped=form.SnowStopped;form.ToggleSnowForTest();Application.DoEvents();bool restarted=form.SnowRunning;bool modalSnow=false,mainSnowBehind=false;using(var timer=new System.Windows.Forms.Timer()){timer.Interval=250;timer.Tick+=(s,e)=>{var modal=Form.ActiveForm as SnowForm;if(modal==null||modal==form){foreach(Form window in Application.OpenForms)if(window is SnowForm&&window!=form){modal=(SnowForm)window;break;}}if(modal==null||modal==form)return;timer.Stop();modalSnow=modal.SnowRunning;mainSnowBehind=form.SnowRunning;try{using(var bmp=new Bitmap(modal.Width,modal.Height)){modal.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));using(var g=Graphics.FromImage(bmp))modal.PreviewSnow(g);bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"Night-dialog-preview.png"),ImageFormat.Png);}}finally{modal.DialogResult=DialogResult.No;modal.Close();}};timer.Start();SoftAlert.Show("Переместить выбранные файлы в корзину?\n\nТестовый пример. Файлы не удаляются.","Подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);}File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"snow-test.txt"),"Snow layer active: "+started+"; snow stopped and hidden: "+stopped+"; restarted: "+restarted+"; modal snow: "+modalSnow+"; main behind modal: "+mainSnowBehind);form.Close();}catch(Exception preview){File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"preview-warning.txt"),preview.ToString());}
   }
   File.WriteAllText(report,"PASS: candidate allowlist; personal, recent, hidden and system file exclusions; protected path and updater rules; snapshot comparison; WinForms constructor; "+selectorReport+" "+otherReport+" Quarantine move and restore tested on own fixture, including collision guard. No real user file deletion tested.",Encoding.UTF8);return 0;
  }catch(Exception x){File.WriteAllText(report,"FAIL: "+x,Encoding.UTF8);return 1;}
  finally{ProConfig.History=previous;Quarantine.JournalRoot=previousJournal;try{Directory.Delete(root,true);}catch{}try{if(secondary!=null&&Directory.Exists(secondary))Directory.Delete(secondary,true);}catch{}}
 }
}
}
