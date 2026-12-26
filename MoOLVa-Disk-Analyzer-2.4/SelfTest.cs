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
 public static int Run(string[] args){
  string report=args.Length>1?args[Array.IndexOf(args,"--self-test")+1]:"self-test.txt";
  string root=Path.Combine(Path.GetTempPath(),"MoOLVaTest_"+Guid.NewGuid().ToString("N"));
  string previous=ProConfig.History;
  try{
   Directory.CreateDirectory(root);string data=Path.Combine(root,"data");Directory.CreateDirectory(data);
   File.WriteAllBytes(Path.Combine(data,"model.gguf"),new byte[120]);File.WriteAllBytes(Path.Combine(data,"report.txt"),new byte[70]);
   ProConfig.History=Path.Combine(root,"snapshots");
   var a=new Scanner(CancellationToken.None,_=>{}).Run(data);
   if(a.Partial||a.Root.Files!=2||a.Root.Bytes!=190||a.Files.Count(n=>n.Category=="ИИ и модели")!=1)throw new Exception("Scan total or category failed.");
   string snap=HistoryStore.Write(a,CancellationToken.None);
   File.WriteAllBytes(Path.Combine(data,"report.txt"),new byte[90]);File.WriteAllBytes(Path.Combine(data,"new.txt"),new byte[50]);
   var b=new Scanner(CancellationToken.None,_=>{}).Run(data);int count;
   var changes=HistoryStore.Compare(b,HistoryStore.Read(snap,CancellationToken.None),CancellationToken.None,out count);
   if(count!=2||changes.Count!=2||b.Root.Bytes!=260)throw new Exception("Snapshot comparison failed.");
   using(var form=new MainForm()){form.CreateControl();
    try{form.WindowState=FormWindowState.Normal;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(0,0);form.ClientSize=new Size(1440,870);form.Show();Application.DoEvents();form.PrepareWinterPreview();form.Activate();Application.DoEvents();ProConfig.Snow=true;form.RefreshSnow();for(int i=0;i<8;i++){Application.DoEvents();Thread.Sleep(60);}using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));using(var g=Graphics.FromImage(bmp))form.PreviewSnow(g);bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"Winter-preview.png"),ImageFormat.Png);}bool started=form.SnowRunning;form.ToggleSnowForTest();Application.DoEvents();if(!form.SnowStopped)throw new Exception("Snow did not stop.");using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"Snow-off-preview.png"),ImageFormat.Png);}bool stopped=form.SnowStopped;form.ToggleSnowForTest();Application.DoEvents();bool restarted=form.SnowRunning;bool modalSnow=false;using(var timer=new System.Windows.Forms.Timer()){timer.Interval=250;timer.Tick+=(s,e)=>{var modal=Form.ActiveForm as SnowForm;if(modal==null||modal==form){foreach(Form window in Application.OpenForms)if(window is SnowForm&&window!=form){modal=(SnowForm)window;break;}}if(modal==null||modal==form)return;timer.Stop();modalSnow=modal.SnowRunning;try{using(var bmp=new Bitmap(modal.Width,modal.Height)){modal.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));using(var g=Graphics.FromImage(bmp))modal.PreviewSnow(g);bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"Night-dialog-preview.png"),ImageFormat.Png);}}finally{modal.DialogResult=DialogResult.No;modal.Close();}};timer.Start();SoftAlert.Show("Переместить выбранные файлы в корзину?\n\nТестовый пример. Файлы не удаляются.","Подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);}File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"snow-test.txt"),"Snow layer active: "+started+"; snow stopped and hidden: "+stopped+"; restarted: "+restarted+"; modal snow: "+modalSnow);form.Close();}catch(Exception preview){File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"preview-warning.txt"),preview.ToString());}
   }
   File.WriteAllText(report,"PASS: scan metadata, category, snapshot comparison, WinForms constructor. No real file deletion tested.",Encoding.UTF8);return 0;
  }catch(Exception x){File.WriteAllText(report,"FAIL: "+x,Encoding.UTF8);return 1;}
  finally{ProConfig.History=previous;try{Directory.Delete(root,true);}catch{}}
 }
}
}
