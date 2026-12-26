using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace MoOLVa{
class WinterButton:Button{
 readonly Timer transition=new Timer();float shade;bool over,pressed;
 public WinterButton(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);transition.Interval=16;transition.Tick+=(s,e)=>{float target=Enabled&&over?1:0;shade+=(target-shade)*.25f;if(Math.Abs(shade-target)<.015f){shade=target;transition.Stop();}Invalidate();};}
 public static Color Tint(Color c){return SoftPaint.Mix(c,Color.FromArgb(245,250,245),.45f);}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;transition.Start();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;pressed=false;transition.Start();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);if(!Enabled){over=false;pressed=false;shade=0;transition.Stop();}Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(SoftPaint.ParentColor(this));g.SmoothingMode=SmoothingMode.AntiAlias;
  bool primary=BackColor==Theme.Accent;Color fill=primary?Theme.Accent:SoftPaint.Field;Color hi=primary?SoftPaint.Mix(Theme.Accent,Color.White,.22f):SoftPaint.Hover;
  fill=Enabled?SoftPaint.Mix(fill,hi,pressed?1:shade):SoftPaint.Mix(Theme.Panel,Theme.Back,.22f);
  if(pressed)fill=SoftPaint.Mix(fill,Theme.Back,.12f);
  RectangleF r=new RectangleF(.7f,.7f,Width-1.4f,Height-1.4f);if(r.Width<1||r.Height<1)return;
  if(ProConfig.Winter){using(var path=SoftPaint.Round(r,9))using(var brush=new LinearGradientBrush(r,SoftPaint.Mix(fill,Color.White,primary?.18f:.055f),SoftPaint.Mix(fill,Theme.Back,primary?.10f:.12f),LinearGradientMode.Vertical))g.FillPath(brush,path);if(primary||shade>.1f)SoftPaint.Border(g,new RectangleF(2,2,Width-4,Height-4),8,SoftPaint.Mix(fill,Theme.Accent,.45f));}else SoftPaint.Fill(g,r,9,fill);SoftPaint.Border(g,r,9,Enabled?(primary?Theme.Accent:SoftPaint.Mix(Theme.Line,Theme.Accent,shade*.55f)):SoftPaint.Mix(Theme.Line,Theme.Back,.4f));
  if(Focused&&ShowFocusCues)SoftPaint.Border(g,new RectangleF(2.7f,2.7f,Width-5,Height-5),7,Theme.Accent);
  Color fg=Enabled?(primary?Color.FromArgb(8,25,42):ForeColor):Theme.Muted;
  TextRenderer.DrawText(g,Text,Font,new Rectangle(5,0,Math.Max(1,Width-10),Height),fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
 }
 protected override void Dispose(bool disposing){if(disposing)transition.Dispose();base.Dispose(disposing);}
}
class WinterHeader:Control{
 readonly Timer tick=new Timer();readonly float[] sx=new float[64],sy=new float[64],speed=new float[64],radius=new float[64];
 int frame;bool animate=true;int baseHeight=120;
 public bool Animation{get{return animate;}set{animate=value;tick.Enabled=value&&Visible;Invalidate();}}
 public WinterHeader(){DoubleBuffered=true;ResizeRedraw=true;Margin=new Padding(0,0,0,5);Height=120;Dock=DockStyle.Fill;
  var r=new Random(2027);for(int i=0;i<sx.Length;i++){sx[i]=(float)r.NextDouble();sy[i]=(float)r.NextDouble();speed[i]=0.0015f+(float)r.NextDouble()*0.003f;radius[i]=1+(float)r.NextDouble()*1.7f;}
  tick.Interval=50;tick.Tick+=(s,e)=>{if(!Visible||!animate)return;frame++;for(int i=0;i<sy.Length;i++){sy[i]+=speed[i];if(sy[i]>1)sy[i]-=1;}Invalidate();};
  VisibleChanged+=(s,e)=>tick.Enabled=Visible&&animate&&ProConfig.Winter;tick.Enabled=ProConfig.Winter;
 }
 public void Compact(bool compact){int h=compact?62:120;if(baseHeight==h)return;baseHeight=h;Height=(int)Math.Round(h*Font.Height/18.0);Height=Math.Max(compact?54:95,Height);Invalidate();}
 public override Size GetPreferredSize(Size proposed){return new Size(Math.Max(1,proposed.Width),Height);}
 protected override void Dispose(bool disposing){if(disposing)tick.Dispose();base.Dispose(disposing);}
 static void Tree(Graphics g,float x,float y,float h,Color c){using(var b=new SolidBrush(c)){float w=h*.40f;for(int j=0;j<3;j++){float top=y+j*h*.23f;float bottom=top+h*.48f;float ww=w*(.65f+j*.19f);g.FillPolygon(b,new[]{new PointF(x,top),new PointF(x-ww,bottom),new PointF(x+ww,bottom)});}g.FillRectangle(b,x-h*.035f,y+h*.80f,h*.07f,h*.20f);}}
 static void Deer(Graphics g,float x,float y,float scale,Color color){
  var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
  using(var b=new SolidBrush(color))using(var p=new Pen(color,3.8f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   g.FillEllipse(b,-30,-13,62,28);g.FillEllipse(b,15,-26,20,34);g.FillEllipse(b,20,-42,25,17);g.FillEllipse(b,32,-35,16,11);
   g.FillPolygon(b,new[]{new PointF(26,-38),new PointF(13,-49),new PointF(29,-43)});g.FillPolygon(b,new[]{new PointF(36,-41),new PointF(43,-51),new PointF(40,-37)});
   g.FillPolygon(b,new[]{new PointF(-26,-8),new PointF(-40,-20),new PointF(-36,-5)});
   g.DrawLines(p,new[]{new PointF(-20,5),new PointF(-14,28),new PointF(-20,49)});g.DrawLines(p,new[]{new PointF(-7,7),new PointF(-3,30),new PointF(5,48)});
   g.DrawLines(p,new[]{new PointF(20,5),new PointF(20,29),new PointF(27,48)});g.DrawLines(p,new[]{new PointF(30,3),new PointF(33,29),new PointF(29,48)});
   p.Width=2.7f;g.DrawLines(p,new[]{new PointF(27,-43),new PointF(24,-57),new PointF(13,-66),new PointF(8,-76)});g.DrawLines(p,new[]{new PointF(24,-57),new PointF(29,-68),new PointF(28,-79)});g.DrawLine(p,15,-65,8,-61);g.DrawLine(p,29,-67,36,-71);
   g.DrawLines(p,new[]{new PointF(37,-43),new PointF(43,-57),new PointF(57,-65),new PointF(63,-77)});g.DrawLines(p,new[]{new PointF(43,-57),new PointF(40,-69),new PointF(43,-79)});g.DrawLine(p,55,-65,62,-60);
  }using(var b=new SolidBrush(Color.FromArgb(245,207,129)))g.FillEllipse(b,36,-36,3,3);g.Restore(state);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;var rect=ClientRectangle;if(rect.Width<2||rect.Height<2)return;g.SmoothingMode=SmoothingMode.AntiAlias;
  if(!ProConfig.Winter){g.Clear(Theme.Panel);using(var f=new Font("Segoe UI",18,FontStyle.Bold))TextRenderer.DrawText(g,"MoOLVa  •  Анализатор дисков 2.7",f,rect,Theme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis);return;}
  g.Clear(SoftPaint.ParentColor(this));var state=g.Save();using(var clip=SoftPaint.Round(new RectangleF(0,0,rect.Width-1,rect.Height-1),14))g.SetClip(clip);using(var bg=new LinearGradientBrush(rect,Color.FromArgb(8,13,22),Color.FromArgb(32,54,78),LinearGradientMode.Horizontal))g.FillRectangle(bg,rect);
  float h=rect.Height,w=rect.Width;float art=Math.Max(w*.45f,w-480);float forest=w-art;
  using(var moon=new SolidBrush(Color.FromArgb(80,167,220,255)))g.FillEllipse(moon,w-h*1.6f,h*.12f,h*.60f,h*.60f);
  for(int j=0;j<11;j++){float x=art+forest*(j+.5f)/11;Tree(g,x,h*.21f+(j%3)*h*.07f,h*(.65f-(j%3)*.07f),Color.FromArgb(110,103,145,180));}
  using(var snow=new SolidBrush(Color.FromArgb(220,177,204,226))){var path=new GraphicsPath();path.AddBezier(art,h*.86f,art+forest*.3f,h*.61f,art+forest*.6f,h*.92f,w,h*.72f);path.AddLine(w,h*.72f,w,h);path.AddLine(w,h,art,h);path.CloseFigure();g.FillPath(snow,path);path.Dispose();}
  for(int j=0;j<4;j++)Tree(g,art+forest*(.12f+j*.22f),h*.17f+(j%2)*h*.05f,h*.80f,Color.FromArgb(255,17,36,53));
  if(forest>90){float s=h/142f;Deer(g,w-h*1.25f,h*.60f,s*.80f,Color.FromArgb(255,167,222,255));Deer(g,w-h*2.7f,h*.65f,s*.55f,Color.FromArgb(255,112,162,210));}
  using(var wire=new Pen(Color.FromArgb(180,202,214,179),1.4f))g.DrawBezier(wire,art,3,art+forest*.3f,h*.25f,art+forest*.7f,-h*.06f,w,h*.12f);
  Color[] bulbs={Color.FromArgb(255,228,175,79),Color.FromArgb(255,233,97,102),Color.FromArgb(255,113,220,188),Color.FromArgb(255,242,242,219)};
  for(int j=0;j<12;j++){float t=(j+1)/13f,u=1-t;float bx=art+forest*t,by=u*u*u*3+3*u*u*t*h*.25f-3*u*t*t*h*.06f+t*t*t*h*.12f;float glow=animate?(float)(.65+.35*Math.Sin(frame*.13+j*.7)):1;
   var c=bulbs[j%4];using(var halo=new SolidBrush(Color.FromArgb((int)(55*glow),c)))g.FillEllipse(halo,bx-6,by-4,12,12);using(var b=new SolidBrush(Color.FromArgb(175+(int)(80*glow),c)))g.FillEllipse(b,bx-2.7f,by-1,5,7);}
  // Snow is drawn by the full-client transparent layer, not by the banner.
  // Keep the text area calm; all animation is confined to the illustration.
  int pad=18,tw=(int)Math.Max(120,art-14);using(var brand=new Font("Segoe UI",h<78?17:24,FontStyle.Bold))using(var sub=new Font("Segoe UI",h<78?10:12,FontStyle.Regular))using(var tag=new Font("Segoe UI",9,FontStyle.Bold)){
   Color gold=Color.FromArgb(185,230,255);TextRenderer.DrawText(g,"MoOLVa",brand,new Rectangle(pad,h<78?3:12,tw-pad,(int)(h*.42f)),gold,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
   TextRenderer.DrawText(g,"SAFE CLEAN  •  NIGHT DRIVE 2.7",sub,new Rectangle(pad,h<78?28:51,tw-pad,28),Color.FromArgb(235,249,245),TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
   if(h>=78)TextRenderer.DrawText(g,"С НОВЫМ 2027 ГОДОМ!",tag,new Rectangle(pad,81,tw-pad,22),Color.FromArgb(163,205,238),TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
  }
  using(var p=new Pen(Color.FromArgb(100,190,255),2))g.DrawLine(p,0,h-2,w,h-2);g.Restore(state);
 }
}
partial class MainForm{
 public void PrepareWinterPreview(){
  // Synthetic illustration for CI screenshots only. No disk deletion or real user paths.
  var demo=new ScanResult();var root=new Entry(@"C:\DEMO (тестовый пример)",null,true);demo.Root=root;
  string[] names={"Qwen-27B.gguf","Msty_x64.exe","Setup_Ollama.exe","cache_data.tmp","crash.dmp","Project.safetensors","old.log","Installer.exe"};string[] reasons={"Модель: проверить","Кеш обновления","EXE: проверить","Старые временные","Дамп сбоя","Модель: проверить","Старые временные","EXE: проверить"};
  int[] sizes={9,2,2,1,1,5,1,1};
  for(int j=0;j<names.Length;j++){var n=new Entry(System.IO.Path.Combine(root.Path,names[j]),root,false);n.Bytes=(long)sizes[j]*1024*1024*1024;n.Files=1;n.CleanupReason=reasons[j];n.Modified=new DateTime(2026,12,25);root.Children.Add(n);demo.Files.Add(n);root.Bytes+=n.Bytes;root.Files++;}
  this.data=demo;folder=root;marked.Add(demo.Files[1]);marked.Add(demo.Files[3]);RefreshView();status.Text="Демонстрационные данные • проверка интерфейса GitHub";UpdateActions();
 }
}

}
