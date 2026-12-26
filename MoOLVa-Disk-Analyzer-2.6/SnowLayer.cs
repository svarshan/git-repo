using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace MoOLVa{
 sealed class SnowLayer:NativeWindow,IDisposable{
  [StructLayout(LayoutKind.Sequential)] struct Pt{public int X,Y;public Pt(int x,int y){X=x;Y=y;}}
  [StructLayout(LayoutKind.Sequential)] struct Sz{public int W,H;public Sz(int w,int h){W=w;H=h;}}
  [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend{public byte Op,Flags,Alpha,Format;}
  [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr wnd,IntPtr dst,ref Pt pos,ref Sz size,IntPtr src,ref Pt origin,int key,ref Blend blend,int flags);
  [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w,IntPtr dc);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w,int command);
  [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
  [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
  readonly Form owner;readonly Timer tick=new Timer();readonly Random random=new Random(2712);readonly float[] x=new float[220],y=new float[220],r=new float[220],v=new float[220],phase=new float[220];Bitmap frame;bool shown,disposed;int step;
  public bool Visible{get{return shown;}}public bool Running{get{return tick.Enabled;}}
  public SnowLayer(Form f){owner=f;for(int i=0;i<x.Length;i++){x[i]=(float)random.NextDouble();y[i]=(float)random.NextDouble();r[i]=1.1f+(float)random.NextDouble()*2.2f;v[i]=.6f+(float)random.NextDouble()*1.7f;phase[i]=(float)random.NextDouble()*6.28f;}tick.Interval=40;tick.Tick+=(s,e)=>Render(true);}
  public void Refresh(){if(disposed)return;bool enabled=ProConfig.Snow&&owner.Visible&&owner.WindowState!=FormWindowState.Minimized&&owner.IsHandleCreated&&Form.ActiveForm is SnowForm;if(!enabled){Hide();return;}if(Handle==IntPtr.Zero)CreateHandle(new CreateParams{Caption="MoOLVa Snow",Parent=owner.Handle,Style=unchecked((int)0x80000000),ExStyle=0x080800A0});if(Render(false))tick.Start();else Hide();}
  void Hide(){tick.Stop();if(shown&&Handle!=IntPtr.Zero)ShowWindow(Handle,0);shown=false;if(frame!=null){frame.Dispose();frame=null;}}
  bool Render(bool advance){if(disposed||!ProConfig.Snow||!owner.Visible||owner.WindowState==FormWindowState.Minimized||!(Form.ActiveForm is SnowForm)){Hide();return false;}try{
   Size z=owner.ClientSize;if(z.Width<2||z.Height<2){Hide();return false;}
   if(frame==null||frame.Size!=z){if(frame!=null)frame.Dispose();frame=new Bitmap(z.Width,z.Height,PixelFormat.Format32bppPArgb);}
   if(advance)step++;
   using(var g=Graphics.FromImage(frame)){g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;int count=Math.Min(x.Length,Math.Max(45,z.Width*z.Height/7000));
    for(int i=0;i<count;i++){if(advance){y[i]+=v[i]/Math.Max(1,z.Height);x[i]+=(float)Math.Sin(step*.028+phase[i])*.21f/Math.Max(1,z.Width);if(y[i]>1.01f){y[i]=-.01f;x[i]=(float)random.NextDouble();}if(x[i]>1.01f)x[i]=-.01f;if(x[i]<-.01f)x[i]=1.01f;}
     float px=x[i]*z.Width,py=y[i]*z.Height,rad=r[i];using(var glow=new SolidBrush(Color.FromArgb(22,147,218,255)))g.FillEllipse(glow,px-rad*2,py-rad*2,rad*4,rad*4);using(var b=new SolidBrush(Color.FromArgb(i%4==0?172:115,228,246,255)))g.FillEllipse(b,px-rad,py-rad,rad*2,rad*2);
    }
   }
   Point screen=owner.PointToScreen(Point.Empty);Pt pos=new Pt(screen.X,screen.Y),origin=new Pt(0,0);Sz size=new Sz(z.Width,z.Height);Blend blend=new Blend{Op=0,Flags=0,Alpha=255,Format=1};
   IntPtr dc=GetDC(IntPtr.Zero),mem=IntPtr.Zero,hbmp=IntPtr.Zero,old=IntPtr.Zero;bool ok=false;
   try{mem=CreateCompatibleDC(dc);hbmp=frame.GetHbitmap(Color.FromArgb(0));old=SelectObject(mem,hbmp);ok=UpdateLayeredWindow(Handle,dc,ref pos,ref size,mem,ref origin,0,ref blend,2);}
   finally{if(old!=IntPtr.Zero)SelectObject(mem,old);if(hbmp!=IntPtr.Zero)DeleteObject(hbmp);if(mem!=IntPtr.Zero)DeleteDC(mem);if(dc!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,dc);}
   if(ok&&!shown){ShowWindow(Handle,4);shown=true;}if(!ok)Hide();return ok;
  }catch{Hide();return false;}}
  public void DrawPreview(Graphics g,Point offset){if(shown&&frame!=null)g.DrawImageUnscaled(frame,offset);}
  protected override void WndProc(ref Message m){if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}if(m.Msg==0x21){m.Result=new IntPtr(3);return;}base.WndProc(ref m);}
  public void Dispose(){if(disposed)return;Hide();disposed=true;tick.Dispose();if(Handle!=IntPtr.Zero)DestroyHandle();}
 }
 class SnowForm:Form{
  SnowLayer snow;
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int sz);
  public SnowForm(){DoubleBuffered=true;}
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);try{int value=ProConfig.Light?0:1;if(DwmSetWindowAttribute(Handle,20,ref value,4)!=0)DwmSetWindowAttribute(Handle,19,ref value,4);}catch{}}
  protected override void OnShown(EventArgs e){base.OnShown(e);if(snow==null)snow=new SnowLayer(this);RefreshSnow();}
  protected override void OnActivated(EventArgs e){base.OnActivated(e);foreach(Form window in Application.OpenForms){var sf=window as SnowForm;if(sf!=null)sf.RefreshSnow();}}
  protected override void OnDeactivate(EventArgs e){base.OnDeactivate(e);if(snow!=null){BeginInvoke(new Action(RefreshSnow));}}
  protected override void OnResize(EventArgs e){base.OnResize(e);RefreshSnow();}
  protected override void OnLocationChanged(EventArgs e){base.OnLocationChanged(e);RefreshSnow();}
  public void RefreshSnow(){if(snow!=null)snow.Refresh();}
  public bool SnowRunning{get{return snow!=null&&snow.Visible&&snow.Running;}}
  public bool SnowStopped{get{return snow==null||(!snow.Visible&&!snow.Running);}}
  public void PreviewSnow(Graphics g){if(snow!=null)snow.DrawPreview(g,PointToScreen(Point.Empty)-new Size(Location));}
  protected override void Dispose(bool disposing){if(disposing&&snow!=null){snow.Dispose();snow=null;}base.Dispose(disposing);}
 }
 static class SoftAlert{
  public static DialogResult Show(string message,string title="MoOLVa",MessageBoxButtons kind=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None,MessageBoxDefaultButton def=MessageBoxDefaultButton.Button1){
   message=(message??"").Replace("\r\n","\n").Replace("\n","\r\n");bool question=kind==MessageBoxButtons.YesNo;Form owner=Form.ActiveForm;int bodyHeight;using(var font=new Font("Segoe UI",ProConfig.Font(10)))bodyHeight=TextRenderer.MeasureText(message,font,new Size(510,10000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
   using(var f=new NightDialog{Name="MoOLVaAlert",Text=title,StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.None,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=Theme.Back,ForeColor=Theme.Text,Font=new Font("Segoe UI",ProConfig.Font(10)),ClientSize=new Size(560,Math.Max(230,Math.Min(500,150+bodyHeight))),Padding=new Padding(18)}){
    var header=new Label{Text=title,Dock=DockStyle.Top,Height=34,ForeColor=icon==MessageBoxIcon.Warning?Color.FromArgb(255,182,142):Theme.Accent,Font=new Font(f.Font.FontFamily,15,FontStyle.Bold)};
    var body=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=bodyHeight>300?ScrollBars.Vertical:ScrollBars.None,BorderStyle=BorderStyle.None,BackColor=Theme.Panel,ForeColor=Theme.Text,Font=f.Font,Dock=DockStyle.Fill,Text=message};
    var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=50,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,8,0,0),BackColor=Theme.Back};
    var no=Make(question?"Нет":"OK",question?DialogResult.No:DialogResult.OK,!question||def==MessageBoxDefaultButton.Button2);buttons.Controls.Add(no);f.CancelButton=no;f.AcceptButton=no;
    if(question){var yes=Make("Да",DialogResult.Yes,def!=MessageBoxDefaultButton.Button2);buttons.Controls.Add(yes);if(def!=MessageBoxDefaultButton.Button2)f.AcceptButton=yes;}
    f.Controls.Add(body);f.Controls.Add(buttons);f.Controls.Add(header);f.Shown+=(s,e)=>{if(f.AcceptButton!=null)((Control)f.AcceptButton).Focus();};
    var result=owner==null?f.ShowDialog():f.ShowDialog(owner);return question&&result!=DialogResult.Yes?DialogResult.No:result;
   }
  }
  static Button Make(string text,DialogResult result,bool primary){return new WinterButton{Text=text,DialogResult=result,Size=new Size(106,34),Margin=new Padding(5,0,0,0),BackColor=primary?Theme.Accent:Theme.Panel,ForeColor=primary?Theme.Back:Theme.Text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};}
 }
}
