using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
namespace MoOLVa{
static class SoftPaint{
 public static GraphicsPath Round(RectangleF r,float radius){
  var p=new GraphicsPath();float k=Math.Min(Math.Max(0,radius*2),Math.Min(r.Width,r.Height));if(k<2){p.AddRectangle(r);return p;}
  p.AddArc(r.X,r.Y,k,k,180,90);p.AddArc(r.Right-k,r.Y,k,k,270,90);p.AddArc(r.Right-k,r.Bottom-k,k,k,0,90);p.AddArc(r.X,r.Bottom-k,k,k,90,90);p.CloseFigure();return p;
 }
 public static Color Mix(Color a,Color b,float t){t=Math.Max(0,Math.Min(1,t));return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
 public static Color Field{get{return ProConfig.Light?Color.FromArgb(249,251,253):ProConfig.Winter?Color.FromArgb(11,17,23):Color.FromArgb(18,27,42);}}
 public static Color Hover{get{return ProConfig.Light?Color.FromArgb(219,232,239):ProConfig.Winter?Color.FromArgb(32,53,70):Color.FromArgb(42,57,79);}}
 public static Color ParentColor(Control c){return c.Parent==null?Theme.Back:c.Parent.BackColor;}
 public static void Fill(Graphics g,RectangleF r,float radius,Color color){if(r.Width<1||r.Height<1)return;using(var p=Round(r,radius))using(var b=new SolidBrush(color))g.FillPath(b,p);}
 public static void Border(Graphics g,RectangleF r,float radius,Color color){if(r.Width<1||r.Height<1)return;using(var p=Round(r,radius))using(var pen=new Pen(color))g.DrawPath(pen,p);}
}
class SoftCombo:Control{
 readonly List<object> items=new List<object>();int index=-1;bool hover;ToolStripDropDown popup;
 public List<object> Items{get{return items;}}
 public int SelectedIndex{get{return index;}set{if(value<-1||value>=items.Count)throw new ArgumentOutOfRangeException();if(index==value)return;index=value;Invalidate();if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}}
 public object SelectedItem{get{return index>=0&&index<items.Count?items[index]:null;}}
 public event EventHandler SelectedIndexChanged;
 public SoftCombo(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);Height=34;TabStop=true;Cursor=Cursors.Hand;BackColor=Theme.Panel;ForeColor=Theme.Text;}
 protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);Height=Math.Max(34,Font.Height+15);Invalidate();}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);if(!Enabled&&popup!=null&&!popup.IsDisposed&&popup.Visible)popup.Close();Invalidate();}
 protected override void OnMouseClick(MouseEventArgs e){base.OnMouseClick(e);if(e.Button==MouseButtons.Left&&Enabled){Focus();OpenMenu();}}
 protected override bool IsInputKey(Keys keyData){var k=keyData&Keys.KeyCode;return k==Keys.Up||k==Keys.Down||k==Keys.Enter||k==Keys.Space||base.IsInputKey(keyData);}
 protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if((e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space)&&Enabled){OpenMenu();e.Handled=true;e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Down&&index<items.Count-1){SelectedIndex=index+1;e.Handled=true;}else if(e.KeyCode==Keys.Up&&index>0){SelectedIndex=index-1;e.Handled=true;}}
 // The dropdown belongs to this selector for its entire lifetime. Closing a
 // ToolStripDropDown while WinForms is dispatching a click must not dispose it.
 ToolStripDropDown GetMenu(){
  if(popup==null||popup.IsDisposed){
   popup=new ToolStripDropDown{AutoSize=true,BackColor=Theme.Panel,ForeColor=Theme.Text,Padding=new Padding(5),Renderer=new SoftMenuRenderer()};
   popup.Closed+=(s,e)=>{if(!IsDisposed&&!Disposing)Invalidate();};
  }
  return popup;
 }
 void OpenMenu(){
  if(IsDisposed||Disposing||!Enabled||items.Count==0)return;
  var p=GetMenu();if(p.Visible){p.Close();return;}
  // Rebuild only after the previous menu has ended; never dispose the menu
  // or its clicked item from Closed or Click.
  while(p.Items.Count>0){var old=p.Items[0];p.Items.RemoveAt(0);old.Dispose();}
  int w=Math.Max(Width,170);
  for(int i=0;i<items.Count;i++){int v=i;string label=items[i].ToString();var item=new ToolStripMenuItem(label){ForeColor=Theme.Text,Font=Font,AutoSize=false,Width=Math.Max(w,TextRenderer.MeasureText(label,Font).Width+38),Height=Math.Max(31,Font.Height+12),Checked=i==index};
   item.Click+=(sender,args)=>{
    // Finish the framework's click/dismissal before changing selection or layout.
    if(IsDisposed||Disposing||!IsHandleCreated)return;
    BeginInvoke(new Action(()=>{if(IsDisposed||Disposing||!Enabled||v>=items.Count)return;if(!p.IsDisposed&&p.Visible)p.Close();SelectedIndex=v;}));
   };p.Items.Add(item);
  }
  p.Show(this,new Point(0,Height+3));Invalidate();
 }
 internal void ExerciseSelection(int target){
  if(target<0||target>=items.Count)throw new ArgumentOutOfRangeException("target");
  if(popup!=null&&!popup.IsDisposed&&popup.Visible)popup.Close();
  OpenMenu();Application.DoEvents();
  if(popup==null||popup.IsDisposed||!popup.Visible)throw new InvalidOperationException("Selector did not open.");
  var current=popup;
  current.Items[target].PerformClick();Application.DoEvents();
  if(current.IsDisposed||SelectedIndex!=target||current.Visible)throw new InvalidOperationException("Selection or close failed.");
  OpenMenu();Application.DoEvents();if(!current.Visible||current.IsDisposed||!Object.ReferenceEquals(current,popup))throw new InvalidOperationException("Selector could not reopen.");
  current.Close(ToolStripDropDownCloseReason.Keyboard);Application.DoEvents();if(current.IsDisposed||current.Visible)throw new InvalidOperationException("Selector cancellation failed.");
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(SoftPaint.ParentColor(this));g.SmoothingMode=SmoothingMode.AntiAlias;RectangleF r=new RectangleF(.7f,.7f,Width-1.4f,Height-1.4f);
  SoftPaint.Fill(g,r,9,Enabled?(hover?SoftPaint.Hover:SoftPaint.Field):Theme.Panel);SoftPaint.Border(g,r,9,Focused||hover?Theme.Accent:Theme.Line);
  string label=SelectedItem==null?"—":SelectedItem.ToString();TextRenderer.DrawText(g,label,Font,new Rectangle(11,0,Math.Max(8,Width-35),Height),Enabled?Theme.Text:Theme.Muted,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  using(var pen=new Pen(Enabled?Theme.Accent:Theme.Muted,1.8f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;float x=Width-17,y=Height/2f;g.DrawLines(pen,new[]{new PointF(x-4,y-2),new PointF(x,y+2),new PointF(x+4,y-2)});}
 }
 protected override void Dispose(bool disposing){if(disposing&&popup!=null){var p=popup;popup=null;if(!p.IsDisposed){if(p.Visible)p.Close();p.Dispose();}}base.Dispose(disposing);}
}
class SoftField:UserControl{
 readonly TextBox inner;bool hovered;
 public SoftField(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Height=32;BackColor=SoftPaint.Field;ForeColor=Theme.Text;TabStop=true;
  inner=new TextBox{BorderStyle=BorderStyle.None,Multiline=false,BackColor=BackColor,ForeColor=ForeColor,Font=Font};Controls.Add(inner);
  inner.TextChanged+=(s,e)=>OnTextChanged(EventArgs.Empty);inner.GotFocus+=(s,e)=>Invalidate();inner.LostFocus+=(s,e)=>Invalidate();
  inner.MouseEnter+=(s,e)=>{hovered=true;Invalidate();};inner.MouseLeave+=(s,e)=>{hovered=false;Invalidate();};LayoutInner();
 }
 public override string Text{get{return inner==null?base.Text:inner.Text;}set{if(inner==null)base.Text=value;else inner.Text=value;}}
 public bool ReadOnly{get{return inner.ReadOnly;}set{inner.ReadOnly=value;inner.TabStop=!value;}}
 public int SelectionStart{get{return inner.SelectionStart;}set{inner.SelectionStart=Math.Min(Math.Max(0,value),inner.TextLength);}}
 public void Clear(){inner.Clear();}
 public new bool Focus(){return inner.Focus();}
 void LayoutInner(){if(inner==null)return;int h=inner.PreferredHeight;inner.SetBounds(10,Math.Max(3,(Height-h)/2),Math.Max(8,Width-20),h);}
 protected override void OnResize(EventArgs e){base.OnResize(e);LayoutInner();}
 protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);if(inner!=null){inner.Font=Font;Height=Math.Max(32,inner.PreferredHeight+12);LayoutInner();}}
 protected override void OnForeColorChanged(EventArgs e){base.OnForeColorChanged(e);if(inner!=null)inner.ForeColor=ForeColor;}
 protected override void OnBackColorChanged(EventArgs e){base.OnBackColorChanged(e);if(inner!=null)inner.BackColor=BackColor;}
 protected override void OnEnter(EventArgs e){base.OnEnter(e);if(inner!=null&&!inner.Focused)inner.Focus();}
 protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.Clear(SoftPaint.ParentColor(this));g.SmoothingMode=SmoothingMode.AntiAlias;RectangleF r=new RectangleF(.7f,.7f,Width-1.4f,Height-1.4f);SoftPaint.Fill(g,r,8,BackColor);SoftPaint.Border(g,r,8,inner!=null&&(inner.Focused||hovered)?Theme.Accent:Theme.Line);}
}
class SoftMenuRenderer:ToolStripProfessionalRenderer{
 public SoftMenuRenderer():base(new SoftMenuColors()){RoundedEdges=true;}
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Rectangle r=new Rectangle(2,1,e.Item.Width-4,e.Item.Height-2);if(e.Item.Selected)SoftPaint.Fill(e.Graphics,r,7,SoftPaint.Hover);}
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Enabled?Theme.Text:Theme.Muted;base.OnRenderItemText(e);}
}
class SoftMenuColors:ProfessionalColorTable{
 public override Color ToolStripDropDownBackground{get{return Theme.Panel;}}
 public override Color ImageMarginGradientBegin{get{return Theme.Panel;}}
 public override Color ImageMarginGradientMiddle{get{return Theme.Panel;}}
 public override Color ImageMarginGradientEnd{get{return Theme.Panel;}}
 public override Color MenuBorder{get{return Theme.Line;}}
 public override Color MenuItemSelected{get{return SoftPaint.Hover;}}
 public override Color SeparatorDark{get{return Theme.Line;}}
 public override Color SeparatorLight{get{return Theme.Line;}}
 public override Color CheckBackground{get{return SoftPaint.Hover;}}
}
class SoftProgress:Control{
 readonly Timer tick=new Timer();float position;int speed;
 public ProgressBarStyle Style{get;set;}
 public int MarqueeAnimationSpeed{get{return speed;}set{speed=value;tick.Enabled=speed>0&&Visible;Invalidate();}}
 public SoftProgress(){DoubleBuffered=true;ResizeRedraw=true;Height=16;tick.Interval=25;tick.Tick+=(s,e)=>{position+=.025f;if(position>1.3f)position=-.3f;Invalidate();};VisibleChanged+=(s,e)=>tick.Enabled=Visible&&speed>0;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(SoftPaint.ParentColor(this));g.SmoothingMode=SmoothingMode.AntiAlias;RectangleF r=new RectangleF(1,Height*.28f,Width-2,Height*.44f);SoftPaint.Fill(g,r,5,Theme.Line);var state=g.Save();using(var path=SoftPaint.Round(r,5))g.SetClip(path);SoftPaint.Fill(g,new RectangleF(r.X+r.Width*position,r.Y,r.Width*.32f,r.Height),5,Theme.Accent);g.Restore(state);}
 protected override void Dispose(bool disposing){if(disposing)tick.Dispose();base.Dispose(disposing);}
}
}
