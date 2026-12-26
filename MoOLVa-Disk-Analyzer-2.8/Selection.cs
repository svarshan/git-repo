using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;
namespace MoOLVa{
class SmoothGrid:DataGridView{
 public SmoothGrid(){DoubleBuffered=true;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);}
}
partial class MainForm{
 readonly HashSet<Entry> marked=new HashSet<Entry>();
 Button markButton,clearMarks,batchButton;Label markInfo;
 int filterVersion;bool filterBusy;CancellationTokenSource filterCts;
 void BuildSelection(FlowLayoutPanel actions){
  markButton=ButtonText("Отметить кеш",145,false);clearMarks=ButtonText("Снять отметки",125,false);batchButton=ButtonText("В корзину отмеченные",175,false);batchButton.ForeColor=Color.FromArgb(220,100,95);
  markInfo=LabelText("Отмечено: 0",10,Theme.Muted,FontStyle.Bold);
  actions.Controls.Add(markButton);actions.Controls.Add(clearMarks);actions.Controls.Add(batchButton);actions.Controls.Add(markInfo);
  markButton.Click+=(s,e)=>{if(busy||filterBusy)return;foreach(var n in rows.Where(n=>!n.Dir&&!n.Removed&&!ProRules.NeedsReview(n)))marked.Add(n);UpdateMarks();grid.Invalidate();};
  clearMarks.Click+=(s,e)=>{marked.Clear();UpdateMarks();grid.Invalidate();};
  batchButton.Click+=(s,e)=>BatchRecycle();
 }
 void UpdateMarks(){
  if(markInfo==null)return;marked.RemoveWhere(n=>n.Removed);
  markInfo.Text="Отмечено: "+marked.Count.ToString("N0")+" • "+Theme.Size(marked.Sum(n=>n.Bytes));
  markButton.Enabled=!busy&&!filterBusy&&rows.Any(n=>!n.Dir&&!n.Removed&&!ProRules.NeedsReview(n));
  clearMarks.Enabled=!busy&&marked.Count>0;
  batchButton.Enabled=!busy&&!filterBusy&&marked.Count>0;
 }
 void ToggleMark(int row){
  if(busy||filterBusy||row<0||row>=rows.Count)return;var n=rows[row];if(n.Dir||n.Removed)return;
  if(!marked.Add(n))marked.Remove(n);grid.InvalidateCell(0,row);UpdateMarks();
 }
 void CancelFilter(){
  filterVersion++;if(filterCts!=null){filterCts.Cancel();filterCts.Dispose();filterCts=null;}filterBusy=false;
 }
 async Task<List<Entry>> FilterRowsAsync(List<Entry> source,int m,string cat,string q,CancellationToken token){
  // The list is stable during filtering: a new scan replaces data; directory/duplicate lists are copied.
  return await Task.Run(()=>{
   var list=new List<Entry>(Math.Min(source.Count,10000));DateTime cutoff=DateTime.UtcNow.AddDays(m==5?-180:m==6?-365:-730);
   foreach(var n in source){
    token.ThrowIfCancellationRequested();if(n.Removed||(n.Dir&&n.Files==0))continue;
    if(m==2&&n.Category!="ИИ и модели")continue;if(m>=5&&m<=7&&n.Modified>=cutoff)continue;if(m==8&&ProRules.Cleanup(n)=="")continue;
    if(cat!="Все типы"&&n.Category!=cat)continue;
    if(q.Length>0&&n.Name.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0&&n.Path.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
    list.Add(n);if(list.Count>=10000)break;
   }return list;
  },token);
 }
 async void BatchRecycle(){
  if(busy||filterBusy||marked.Count==0)return;
  var candidates=marked.Where(n=>!n.Dir&&!n.Removed).OrderBy(n=>n.Path,StringComparer.OrdinalIgnoreCase).ToList();
  if(dupReady&&duplicates.Where(n=>!n.Removed).GroupBy(n=>n.DuplicateGroup).Any(g=>g.Count()>1&&g.All(n=>marked.Contains(n)))){
   SoftAlert.Show("Отмечены все файлы хотя бы одной группы дубликатов. Оставьте одну копию или снимите отметки.","Защита дубликатов");return;
  }
  string preview=String.Join("\n",candidates.Take(8).Select(n=>n.Path));if(candidates.Any(ProRules.NeedsReview))preview="Внимание: есть файлы ручной проверки. Убедитесь, что они не нужны.\n"+preview;
  if(candidates.Count>8)preview+="\n… ещё "+(candidates.Count-8);
  if(SoftAlert.Show("Переместить в корзину "+candidates.Count+" отмеченных файлов?\nЛогический объём: "+Theme.Size(candidates.Sum(n=>n.Bytes))+"\n\n"+preview+"\n\nСистемные, изменившиеся и защищённые файлы будут пропущены. Если Windows предлагает удалить без корзины — отмените.","Подтвердите очистку",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  BeginPro("Очистка отмеченных…");int done=0,failed=0;var report=new List<string>();
  try{
   foreach(var n in candidates){
    if(cts.IsCancellationRequested)break;
    status.Text="Очистка: "+(done+failed+1)+" / "+candidates.Count+" • "+n.Name;
    await Task.Yield();
    if(cts.IsCancellationRequested)break;
    try{Safety.ValidateFile(n);Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(n.Path,UIOption.AllDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);if(File.Exists(n.Path))throw new IOException("Файл остался на месте.");MarkRemoved(n);marked.Remove(n);done++;}
    catch(OperationCanceledException){report.Add("Отменено: "+n.Path);break;}
    catch(Exception x){failed++;report.Add(n.Path+" — "+x.Message);}
   }
   duplicates.Clear();dupReady=false;if(mode.SelectedIndex==4)mode.SelectedIndex=0;
   map.Set(folder);RefreshView();status.Text="Перемещено: "+done+" • пропущено: "+failed;
   if(report.Count>0&&!closeWhenDone)using(var f=Dialog("Отчёт очистки",800,480)){var t=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,BackColor=Theme.Panel,ForeColor=Theme.Text,Text="Перемещено: "+done+"\r\nПропущено: "+failed+"\r\n\r\n"+String.Join("\r\n",report)};f.Controls.Add(t);f.ShowDialog(this);}
  }finally{EndPro();UpdateMarks();}
 }
}
}
