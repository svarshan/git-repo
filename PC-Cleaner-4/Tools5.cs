using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Text;
using System.Net;
using Microsoft.Win32;
namespace MoOLVa {
partial class Shell {
 DispatcherTimer periodic;
 void SetMonitoring(bool on){
  if(periodic!=null){periodic.Stop();periodic=null;}
  if(!on){Note("Мониторинг выключен");return;}
  periodic=new DispatcherTimer{Interval=TimeSpan.FromMinutes(15)};
  periodic.Tick+=(s,e)=>{if(cancel!=null||cleaning)return;var low=Drives().Where(d=>{try{return d.AvailableFreeSpace<d.TotalSize/10;}catch{return false;}}).Select(d=>d.Name).ToArray();
   if(low.Length>0)Note("Мало свободного места: "+String.Join(", ",low));};
  periodic.Start();Note("Мониторинг каждые 15 минут, пока приложение открыто. Файлы не изменяются.");
 }
 async void AnalyzeAll(){
  if(cancel!=null||cleaning)return;
  var roots=Drives().Select(d=>d.Name).ToList();if(roots.Count==0)return;
  var c=new CancellationTokenSource();var win=new Window{Owner=this,Width=700,Height=500,Title="Обзор всех дисков",Background=B("bg"),Foreground=B("ink"),Resources=Resources,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var table=new List<string>();var label=ReadBox("Подготовка…",330);
  var current=T("Последовательный обход накопителей",font+3,"ink",true);
  win.Content=Panel(Stack(current,label,Row(Btn("Остановить",()=>c.Cancel()),Btn("Закрыть",()=>{c.Cancel();win.Close();}))));
  win.Closed+=(s,e)=>{c.Cancel();IsEnabled=true;};IsEnabled=false;win.Show();
  int threads=workers;bool read=inventory;
  try{
   foreach(var r in roots){
    c.Token.ThrowIfCancellationRequested();current.Text="Анализ "+r;
    try{var scan=await Task.Run(()=>new Scan{Inventory=read}.Run(r,c.Token,_=>{},threads));table.Add(r+"   "+Theme.Size(scan.Files.Sum(n=>n.Bytes))+"  ·  "+scan.Files.Count+" файлов  ·  пропуски "+scan.Skipped);try{await Task.Run(()=>{using(var h=new History())h.Save(scan);});}catch{}}
    catch(OperationCanceledException){throw;}catch(Exception x){table.Add(r+"   "+x.Message);}
    label.Text=String.Join("\r\n\r\n",table);
   }
   current.Text="Анализ завершён. Откройте нужный диск в основном окне.";
  }catch(OperationCanceledException){current.Text="Обход остановлен";}finally{/* cancellation source stays live until dialog is closed */}
 }
 void ExportMore(bool html){
  var dlg=new SaveFileDialog{FileName=html?"MoOLVa-report.html":"MoOLVa-report.json",Filter=html?"HTML|*.html":"JSON|*.json"};if(dlg.ShowDialog(this)!=true)return;
  if(html){
   var b=new StringBuilder("<!DOCTYPE html><html lang='ru'><meta charset='utf-8'><title>MoOLVa report</title><style>body{font:15px Segoe UI,sans-serif;background:#101826;color:#eff8ff;padding:32px}table{border-collapse:collapse;width:100%}td,th{padding:10px;border-bottom:1px solid #33425a;text-align:left}th{color:#2dd4bf}</style><h1>MoOLVa — отчёт</h1><p>Логические размеры. Отчёт без полных путей.</p><table><tr><th>Файл<th>Размер<th>Категория<th>Проверка</tr>");
   foreach(var n in shown)b.Append("<tr><td>"+WebUtility.HtmlEncode(n.Name)+"<td>"+Theme.Size(n.Bytes)+"<td>"+WebUtility.HtmlEncode(n.Category)+"<td>"+WebUtility.HtmlEncode(n.CleanupReason)+"</tr>");b.Append("</table></html>");File.WriteAllText(dlg.FileName,b.ToString(),new UTF8Encoding(true));
  }else{
   Func<string,string> q=v=>"\""+String.Concat((v??"").Select(ch=>ch=='"'?"\\\"":ch=='\\'?"\\\\":ch<32?"\\u"+((int)ch).ToString("x4"):ch.ToString()))+"\"";
   File.WriteAllText(dlg.FileName,"[\n"+String.Join(",\n",shown.Select(n=>"{\"name\":"+q(n.Name)+",\"bytes\":"+n.Bytes+",\"category\":"+q(n.Category)+",\"reason\":"+q(n.CleanupReason)+"}"))+"\n]",new UTF8Encoding(false));
  }Note("Отчёт сохранён без полных путей.");
 }
}
}
