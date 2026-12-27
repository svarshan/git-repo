using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace MoOLVa {
 static class FileIdentity {
  [StructLayout(LayoutKind.Sequential)] struct Info {
   public uint Attributes,CreationLow,CreationHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
  }
  [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
  static extern bool GetFileInformationByHandle(SafeFileHandle h,out Info info);
  public static string Read(string path){
   try {using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    Info n;if(!GetFileInformationByHandle(f.SafeFileHandle,out n)||n.Links!=1)return null;
    return n.Volume.ToString("X8")+":"+n.IndexHigh.ToString("X8")+n.IndexLow.ToString("X8");
   }}catch{return null;}
  }
 }
 class QuarantineItem {
  public string Record,Original,Stored,Identity;public long Bytes,Ticks;
 }
 static class Quarantine {
  public static string JournalRoot=Path.Combine(ProConfig.Home,"QuarantineJournal");
  const string Folder="MoOLVa_Quarantine";
  static void CheckActive(Entry n){
   if(n.Category!="ИИ и модели")return;
   foreach(var p in Process.GetProcesses())using(p){
    string name=p.ProcessName.ToLowerInvariant();
    if(new[]{"ollama","openclaw","lmstudio","lm studio","llama","comfy","inkling","python","kobold","text-generation"}.Any(k=>name.Contains(k)))
     throw new IOException("Возможно, ИИ-среда активна. Закройте её штатно и повторите проверку.");
   }
  }
  public static QuarantineItem Move(Entry n){
   Safety.ValidateFile(n);CheckActive(n);
   // Never invoke a permanent delete API. A same-parent move retains volume and inherited location.
   string parent=Path.GetDirectoryName(n.Path),id=Guid.NewGuid().ToString("N");
   string qroot=Path.Combine(parent,Folder),dir=Path.Combine(qroot,id),stored=Path.Combine(dir,"payload");
   Safety.CheckAncestors(parent);
   Directory.CreateDirectory(qroot);Safety.CheckAncestors(qroot);
   Directory.CreateDirectory(dir);Safety.CheckAncestors(dir);
   Directory.CreateDirectory(JournalRoot);Safety.CheckAncestors(JournalRoot);
   var item=new QuarantineItem{Record=Path.Combine(JournalRoot,id+".mqr"),Original=n.Path,Stored=stored,Identity=n.Identity,Bytes=n.Bytes,Ticks=n.Modified.Ticks};
   using(var fs=new FileStream(item.Record,FileMode.CreateNew,FileAccess.Write,FileShare.None))
   using(var w=new BinaryWriter(fs)){
    w.Write("MOOLVA_Q1");w.Write(item.Original);w.Write(item.Stored);w.Write(item.Identity);w.Write(item.Bytes);w.Write(item.Ticks);w.Flush();fs.Flush(true);
   }
   Safety.ValidateFile(n);CheckActive(n);
   using(var guard=new FileStream(n.Path,FileMode.Open,FileAccess.Read,FileShare.None)){} // fail if currently in use
   Safety.ValidateFile(n);Safety.CheckAncestors(dir);
   File.Move(n.Path,stored); // no overwrite; same volume; no delete fallback
   if(File.Exists(n.Path)||FileIdentity.Read(stored)!=item.Identity)throw new IOException("Требуется проверка записи карантина. Не повторяйте операцию автоматически.");
   return item;
  }
  static QuarantineItem Read(string record){
   Safety.CheckAncestors(record);
   if(new FileInfo(record).Length>65536)throw new IOException("Некорректная запись.");
   using(var fs=new FileStream(record,FileMode.Open,FileAccess.Read,FileShare.Read))
   using(var r=new BinaryReader(fs)){
    if(r.ReadString()!="MOOLVA_Q1")throw new IOException("Неизвестный формат.");
    var n=new QuarantineItem{Record=record,Original=r.ReadString(),Stored=r.ReadString(),Identity=r.ReadString(),Bytes=r.ReadInt64(),Ticks=r.ReadInt64()};
    string id=Path.GetFileNameWithoutExtension(record);Guid parsed;
    if(!Guid.TryParseExact(id,"N",out parsed)||n.Bytes<0||String.IsNullOrEmpty(n.Identity))throw new IOException("Некорректные данные.");
    if(!String.Equals(Path.GetFullPath(n.Original),n.Original,StringComparison.OrdinalIgnoreCase)||Safety.ProtectedPath(n.Original))throw new IOException("Защищённое назначение.");
    string expected=Path.Combine(Path.GetDirectoryName(n.Original),Folder,id,"payload");
    if(!String.Equals(expected,n.Stored,StringComparison.OrdinalIgnoreCase))throw new IOException("Некорректный путь карантина.");
    return n;
   }
  }
  public static List<QuarantineItem> List(){
   var list=new List<QuarantineItem>();if(!Directory.Exists(JournalRoot))return list;Safety.CheckAncestors(JournalRoot);
   foreach(string path in Directory.EnumerateFiles(JournalRoot,"*.mqr")){
    try{var item=Read(path);if(File.Exists(item.Stored))list.Add(item);}catch{}
   }
   return list;
  }
  public static void Restore(QuarantineItem item){
   var n=Read(item.Record);string parent=Path.GetDirectoryName(n.Original);
   Safety.CheckAncestors(parent);Safety.CheckAncestors(n.Stored);
   if(File.Exists(n.Original)||Directory.Exists(n.Original))throw new IOException("По исходному пути уже существует объект. Ничего не перезаписано.");
   var f=new FileInfo(n.Stored);
   if(!f.Exists||f.Length!=n.Bytes||f.LastWriteTimeUtc.Ticks!=n.Ticks||FileIdentity.Read(n.Stored)!=n.Identity)throw new IOException("Файл карантина изменился или недоступен.");
   File.Move(n.Stored,n.Original); // no overwrite
   if(FileIdentity.Read(n.Original)!=n.Identity)throw new IOException("Проверьте восстановленный файл.");
   // Keep the journal as an audit trail. The restored record no longer appears in the active list.
  }
 }
 partial class MainForm {
  void ShowQuarantine(){
   if(busy||filterBusy)return;
   try{var items=Quarantine.List();using(var f=Dialog("Карантин — восстановление",950,550)){
    var g=ProGrid(new[]{"Размер","Исходный путь"});foreach(var n in items)g.Rows.Add(Theme.Size(n.Bytes),n.Original);
    var top=new Label{Dock=DockStyle.Top,Height=64,ForeColor=Theme.Text,Text="Файлы остаются на том же диске. Освобождения места нет. Восстановление не перезаписывает существующие файлы."};
    var restore=ButtonText("Восстановить выбранный",250,true);restore.Dock=DockStyle.Bottom;
    restore.Click+=(s,e)=>{if(g.CurrentCell==null||g.CurrentCell.RowIndex>=items.Count)return;
     var n=items[g.CurrentCell.RowIndex];if(SoftAlert.Show("Восстановить файл?\n"+n.Original,"Восстановление",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     try{Quarantine.Restore(n);f.Close();SoftAlert.Show("Восстановлено. Пересканируйте источник.","Карантин");}catch(Exception x){SoftAlert.Show(x.Message,"Восстановление");}
    };f.Controls.Add(g);f.Controls.Add(top);f.Controls.Add(restore);f.ShowDialog(this);
   }}catch(Exception x){SoftAlert.Show(x.Message,"Карантин");}
  }
 }
}
