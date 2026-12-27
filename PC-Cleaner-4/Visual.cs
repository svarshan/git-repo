using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Threading;
using System.Threading.Tasks;
using Path=System.IO.Path;
namespace MoOLVa {
partial class Shell {
 Brush Gradient(string hex){
  Color c=(Color)ColorConverter.ConvertFromString(hex);
  Color dark=Color.FromRgb((byte)(c.R*.64),(byte)(c.G*.64),(byte)(c.B*.72));
  return new LinearGradientBrush(c,dark,55);
 }
 Border Metric(string label,string value,string color){
  var bar=new Border{Width=4,Background=B(color),CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,10,0)};
  var dock=new DockPanel();DockPanel.SetDock(bar,Dock.Left);dock.Children.Add(bar);
  dock.Children.Add(Stack(T(label,font-1,"muted"),T(value,font+8,"ink",true)));
  return Panel(dock,10);
 }
 ContextMenu Menu(){return new ContextMenu{Resources=Resources,Background=B("surface"),Foreground=B("ink"),BorderBrush=B("line"),Padding=new Thickness(4),FontSize=font};}
 void Item(ContextMenu m,string label,Action action,bool enabled=true){
  var a=new MenuItem{Header=label,IsEnabled=enabled,Foreground=B("ink"),Padding=new Thickness(8,6,15,6)};
  a.Click+=(s,e)=>{try{action();}catch(Exception x){Error(x);}};m.Items.Add(a);
 }
 void CheckOpen(Entry n){if(n==null||n.Removed||!File.Exists(n.Path))throw new IOException("Файл больше не доступен.");Safety.CheckAncestors(n.Path);if(n.Identity==null||FileIdentity.Read(n.Path)!=n.Identity)throw new IOException("Файл изменился. Выполните сканирование.");}
 void FileProperties(Entry n){
  var w=new Window{Owner=this,Title="Сведения о файле",Width=660,Height=440,Background=B("bg"),Foreground=B("ink"),WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=Resources};
  var p=Stack(T(n.Name,font+6,"ink",true),T(n.Amount+"  ·  "+n.Category,font+2,"accent",true),ReadBox(n.Path+"\r\n\r\nИзменён: "+n.Modified.ToLocalTime()+"\r\n"+(n.Enabled?n.CleanupReason:"Только просмотр: "+n.CleanupReason),180),Row(Btn("Копировать путь",()=>Clipboard.SetText(n.Path)),Btn("Закрыть",()=>w.Close(),true)));
  p.Margin=new Thickness(20);w.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};w.ShowDialog();
 }
 ContextMenu FileMenu(Entry n){
  var m=Menu();if(n==null)return m;
  Item(m,n.Name.Length>58?n.Name.Substring(0,55)+"…":n.Name,()=>{},false);
  m.Items.Add(new Separator());
  Item(m,"Открыть файл",()=>{CheckOpen(n);if(Confirm("Открыть файл в связанном приложении Windows?\n"+n.Path))Launch(n.Path);});
  Item(m,"Открыть расположение",()=>{CheckOpen(n);Launch("explorer.exe","/select,\""+n.Path+"\"");});
  Item(m,"Копировать путь",()=>Clipboard.SetText(n.Path));
  Item(m,"Копировать имя",()=>Clipboard.SetText(n.Name));
  Item(m,"Свойства / сведения",()=>FileProperties(n));
  if(n.Category=="ИИ и модели")Item(m,"Проверить занятость файла",()=>CheckUsage(n),n.Enabled&&cancel==null&&!cleaning);
  m.Items.Add(new Separator());
  Item(m,n.Mark?"Снять отметку":"Отметить для очистки",()=>{if(cancel!=null||cleaning||!n.Enabled||!alive.Contains(n))return;n.Mark=!n.Mark;if(grid!=null)Refresh();else Render();},n.Enabled&&cancel==null&&!cleaning);
  Item(m,"Удалить / переместить…",()=>PreviewFiles(new List<Entry>{n}),n.Enabled&&cancel==null&&!cleaning);
  return m;
 }
 async void CheckUsage(Entry n){
  try{
   Note("Проверяю "+n.Name+"…");
   await System.Threading.Tasks.Task.Run(()=>{Safety.ValidateFile(n,true);Quarantine.CheckActive(n);ModelPolicy.CheckExclusive(n);});
   Note("Файл доступен для перемещения: "+n.Name);
   MessageBox.Show(this,"Файл прошёл текущую проверку доступа. Перемещение доступно. Если это общий вес, его могут использовать другие модели. Перед очисткой проверьте назначение.","MoOLVa",MessageBoxButton.OK,MessageBoxImage.Information);
  }catch(Exception x){Error(x);}
 }
 ContextMenu GroupMenu(string key){
  var m=Menu();Item(m,"Открыть группу",()=>{tab=1;mapPrefix=key;individual=true;Render();});
  Item(m,"Отметить доступные файлы группы",()=>{if(cancel!=null||cleaning)return;foreach(var n in alive.Where(n=>Group(n)==key&&n.Enabled))n.Mark=true;Render();},cancel==null&&!cleaning);
  Item(m,"Показать все группы",()=>{mapPrefix="";individual=false;Render();});return m;
 }
 FrameworkElement Ring(List<Entry> files){
  var rows=files.Where(n=>n.Bytes>0).GroupBy(Group).Select(g=>new{Key=g.Key,Size=g.Sum(n=>n.Bytes)}).OrderByDescending(g=>g.Size).ToList();
  if(rows.Count==0)return T("Нет файлов",font,"muted");
  if(rows.Count>18)rows=rows.Take(17).Concat(new[]{new{Key="Другие",Size=rows.Skip(17).Sum(n=>n.Size)}}).ToList();
  var canvas=new Canvas{Width=290,Height=290,Margin=new Thickness(8)};
  var legend=new StackPanel{Margin=new Thickness(16),MaxWidth=480};
  double sum=rows.Sum(r=>(double)r.Size),angle=-90;int i=0;
  Func<double,double,Point> point=(a,r)=>new Point(145+Math.Cos(a*Math.PI/180)*r,145+Math.Sin(a*Math.PI/180)*r);
  foreach(var row in rows){string key=row.Key;double step=Math.Min(359.99,row.Size/sum*360);int index=Array.IndexOf(categories,key);if(index<0)index=i%palette.Length;i++;
   var figure=new PathFigure{StartPoint=point(angle,135),IsClosed=true};
   figure.Segments.Add(new ArcSegment(point(angle+step,135),new Size(135,135),0,step>180,SweepDirection.Clockwise,true));
   figure.Segments.Add(new LineSegment(point(angle+step,78),true));
   figure.Segments.Add(new ArcSegment(point(angle,78),new Size(78,78),0,step>180,SweepDirection.Counterclockwise,true));
   var geo=new PathGeometry();geo.Figures.Add(figure);
   var shape=new System.Windows.Shapes.Path{Data=geo,Fill=Gradient(palette[index]),Stroke=B("bg"),StrokeThickness=2,Cursor=Cursors.Hand,ToolTip=key+" · "+Theme.Size(row.Size)};
   if(key!="Другие"){shape.ContextMenu=GroupMenu(key);shape.MouseLeftButtonUp+=(a,e)=>{mapPrefix=key;mapView=0;individual=true;Render();};}
   canvas.Children.Add(shape);
   var b=Btn(key+"  ·  "+Theme.Size(row.Size),()=>{if(key!="Другие"){mapPrefix=key;mapView=0;individual=true;Render();}});
   b.Background=Gradient(palette[index]);b.Foreground=Brushes.White;b.HorizontalContentAlignment=HorizontalAlignment.Left;legend.Children.Add(b);angle+=step;
  }
  var center=T(Theme.Size((long)sum),font+5,"ink",true);center.Width=156;center.TextAlignment=TextAlignment.Center;Canvas.SetLeft(center,67);Canvas.SetTop(center,130);canvas.Children.Add(center);
  return Row(canvas,new ScrollViewer{Content=legend,Height=300,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 }
 FrameworkElement FolderTree(List<Entry> files){
  var t=new TreeView{Background=B("surface"),Foreground=B("ink"),BorderThickness=new Thickness(0),Height=380};
  foreach(var g in files.GroupBy(n=>n.Folder).OrderByDescending(g=>g.Sum(n=>n.Bytes)).Take(300)){
   var folder=new TreeViewItem{Header=T(g.Key+"  ·  "+Theme.Size(g.Sum(n=>n.Bytes)),font,"accent",true)};
   foreach(var n in g.OrderByDescending(n=>n.Bytes).Take(100)){var node=new TreeViewItem{Header=T(n.Name+"  ·  "+n.Amount,font,"ink"),Tag=n,ContextMenu=FileMenu(n)};node.MouseDoubleClick+=(a,e)=>{if(grid!=null){grid.SelectedItem=n;grid.ScrollIntoView(n);}Note(n.Path);e.Handled=true;};folder.Items.Add(node);}
   if(g.Count()>100)folder.Items.Add(new TreeViewItem{Header=T("Остальные файлы доступны в таблице",font-1,"muted")});
   t.Items.Add(folder);
  }return t;
 }
}
}
