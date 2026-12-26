using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace MoOLVa{
 class NightChrome:Control{
  [DllImport("user32.dll")] static extern bool ReleaseCapture();
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
  readonly Image photo;int hover=-1;string metrics="—",caption="Готов к сканированию";
  int preferred=112;
  public NightChrome(){DoubleBuffered=true;ResizeRedraw=true;Height=112;Dock=DockStyle.Fill;Margin=new Padding(0,0,0,8);try{using(var st=Assembly.GetExecutingAssembly().GetManifestResourceStream("NightDrivePhoto"))if(st!=null)using(var b=Image.FromStream(st))photo=new Bitmap(b);}catch{}}
  public void SetMetrics(string a,string b){int ix=a.IndexOf("  •");metrics=ix>=0?a.Substring(0,ix):a;caption=b.Length>0?b:"Кандидаты на очистку";if(metrics.Length>24){caption=metrics;metrics="—";}Invalidate();}
  public void Compact(bool compact){int n=compact?75:112;if(preferred!=n){preferred=n;Height=n;Invalidate();}}
  public override Size GetPreferredSize(Size proposed){return new Size(Math.Max(1,proposed.Width),preferred);}
  Rectangle ControlBox(int index){return new Rectangle(Width-132+index*42,8,39,28);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;var r=ClientRectangle;if(r.Width<10||r.Height<10)return;g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.Clear(Theme.Back);
   var state=g.Save();using(var clip=SoftPaint.Round(new RectangleF(0,0,r.Width-1,r.Height-1),13))g.SetClip(clip);
   using(var grad=new LinearGradientBrush(r,Color.FromArgb(8,12,17),Color.FromArgb(24,36,47),LinearGradientMode.Horizontal))g.FillRectangle(grad,r);
   int art=Math.Max(r.Width/2,r.Width-500),aw=r.Width-art;
   if(photo!=null&&aw>0){
    // Wide panoramic crop centered on the supplied headlamps.
    float srcW=photo.Width,srcH=srcW*r.Height/(float)aw;srcH=Math.Min(photo.Height,srcH);float sy=Math.Max(0,Math.Min(photo.Height-srcH,photo.Height*.40f-srcH*.45f));
    g.DrawImage(photo,new Rectangle(art,0,aw,r.Height),new RectangleF(0,sy,srcW,srcH),GraphicsUnit.Pixel);
    using(var fade=new LinearGradientBrush(new Rectangle(art,0,Math.Max(1,aw),r.Height),Color.FromArgb(255,17,25,33),Color.FromArgb(15,9,13,18),LinearGradientMode.Horizontal))g.FillRectangle(fade,art,0,aw,r.Height);
   }
   using(var p=new Pen(Color.FromArgb(40,128,187,224),1))g.DrawLine(p,18,r.Height-11,r.Width-18,r.Height-11);
   using(var glow=new Pen(Color.FromArgb(33,113,218,255),7)){glow.StartCap=LineCap.Round;glow.EndCap=LineCap.Round;g.DrawLine(glow,20,r.Height-11,Math.Min(216,r.Width/4),r.Height-11);}
   using(var p=new Pen(Theme.Accent,2)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawLine(p,20,r.Height-11,Math.Min(216,r.Width/4),r.Height-11);}
   using(var brand=new Font("Segoe UI Semibold",r.Height<85?20:26,FontStyle.Bold))using(var sub=new Font("Segoe UI",9,FontStyle.Regular))using(var number=new Font("Segoe UI Semibold",r.Height<85?18:25,FontStyle.Bold)){
    TextRenderer.DrawText(g,"MoOLVa",brand,new Rectangle(18,9,250,42),Color.FromArgb(238,247,255),TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    TextRenderer.DrawText(g,"NIGHT DRIVE  /  SAFE CLEAN 2.6",sub,new Rectangle(20,r.Height<85?43:53,Math.Min(310,r.Width-150),22),Theme.Accent,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    if(r.Width>765){int mx=Math.Max(320,r.Width/3),mw=Math.Max(155,art-mx+80);TextRenderer.DrawText(g,metrics,number,new Rectangle(mx,8,mw,42),Color.White,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);TextRenderer.DrawText(g,caption,sub,new Rectangle(mx,r.Height<85?43:53,mw,22),Theme.Muted,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);}
   }
   for(int i=0;i<3;i++){Rectangle b=ControlBox(i);if(i==hover)SoftPaint.Fill(g,b,6,i==2?Color.FromArgb(155,45,43):Color.FromArgb(100,66,100,125));using(var p=new Pen(Color.FromArgb(227,242,252),1.6f)){float cx=b.Left+b.Width/2f,cy=b.Top+b.Height/2f;if(i==0)g.DrawLine(p,cx-5,cy+3,cx+5,cy+3);else if(i==1){g.DrawRectangle(p,cx-5,cy-5,10,10);}else{g.DrawLine(p,cx-5,cy-5,cx+5,cy+5);g.DrawLine(p,cx-5,cy+5,cx+5,cy-5);}}}
   g.Restore(state);SoftPaint.Border(g,new RectangleF(.5f,.5f,r.Width-1,r.Height-1),13,Theme.Line);
  }
  int Hit(Point pt){for(int i=0;i<3;i++)if(ControlBox(i).Contains(pt))return i;return -1;}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);int h=Hit(e.Location);if(h!=hover){hover=h;Invalidate();}Cursor=h>=0?Cursors.Hand:Cursors.Default;}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);var f=FindForm();if(f==null||e.Button!=MouseButtons.Left)return;int hit=Hit(e.Location);if(hit>=0)return;if(e.Clicks==2){ToggleMax(f);return;}if(f.WindowState==FormWindowState.Normal){ReleaseCapture();SendMessage(f.Handle,0xA1,new IntPtr(2),IntPtr.Zero);}}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);var f=FindForm();if(f==null||e.Button!=MouseButtons.Left)return;int hit=Hit(e.Location);if(hit==0)f.WindowState=FormWindowState.Minimized;else if(hit==1)ToggleMax(f);else if(hit==2)f.Close();}
  static void ToggleMax(Form f){var win=f as NightWindow;if(win!=null)win.SetMaximizedWorkArea();f.WindowState=f.WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
  protected override void Dispose(bool disposing){if(disposing&&photo!=null)photo.Dispose();base.Dispose(disposing);}
 }
 class NightWindow:SnowForm{
  public NightWindow(){FormBorderStyle=FormBorderStyle.None;Padding=new Padding(3);}
  public void SetMaximizedWorkArea(){MaximizedBounds=Screen.FromControl(this).WorkingArea;}
  protected override void OnShown(EventArgs e){SetMaximizedWorkArea();base.OnShown(e);}
  protected override void WndProc(ref Message m){base.WndProc(ref m);if(m.Msg==0x84&&WindowState==FormWindowState.Normal&&m.Result.ToInt32()==1){long lp=m.LParam.ToInt64();Point pt=PointToClient(new Point(unchecked((short)(lp&0xffff)),unchecked((short)((lp>>16)&0xffff))));int edge=7;bool left=pt.X<edge,right=pt.X>=ClientSize.Width-edge,top=pt.Y<edge,bottom=pt.Y>=ClientSize.Height-edge;if(top&&left)m.Result=(IntPtr)13;else if(top&&right)m.Result=(IntPtr)14;else if(bottom&&left)m.Result=(IntPtr)16;else if(bottom&&right)m.Result=(IntPtr)17;else if(left)m.Result=(IntPtr)10;else if(right)m.Result=(IntPtr)11;else if(top)m.Result=(IntPtr)12;else if(bottom)m.Result=(IntPtr)15;}}
 }
 class NightDialog:NightWindow{
  [DllImport("user32.dll")] static extern bool ReleaseCapture();
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
  bool installed;
  public NightDialog(){ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;}
  protected override void OnLoad(EventArgs e){
   if(!installed){installed=true;FormBorderStyle=FormBorderStyle.None;var top=new Panel{Dock=DockStyle.Top,Height=38,BackColor=Theme.Back,Padding=new Padding(8,3,4,3)};
    var caption=new Label{Dock=DockStyle.Fill,Text=Name=="MoOLVaAlert"?"MoOLVa  /  Night Drive":Text,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Theme.Accent,Font=new Font("Segoe UI",10,FontStyle.Bold)};
    var close=new WinterButton{Dock=DockStyle.Right,Width=36,Text="×",Font=new Font("Segoe UI",13,FontStyle.Regular),BackColor=Theme.Panel,ForeColor=Theme.Text,FlatStyle=FlatStyle.Flat,TabStop=false};close.Click+=(s,a)=>Close();
    MouseEventHandler drag=(s,a)=>{if(a.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}};
    top.MouseDown+=drag;caption.MouseDown+=drag;top.Controls.Add(caption);top.Controls.Add(close);Controls.Add(top);top.SendToBack();
    var wa=Screen.FromControl(this).WorkingArea;Height=Math.Min(Height+38,wa.Height);
   }
   base.OnLoad(e);
  }
 }

}
