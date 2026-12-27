using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Diagnostics;
using Microsoft.Win32;

namespace MoOLVa {
class Scan {
 public List<Entry> Files=new List<Entry>(); public bool Inventory;
 public long Count,Skipped,Excluded; public string Root;
 public ManualResetEventSlim Gate=new ManualResetEventSlim(true);
 public static string Storage(string path) {
  string p=path.ToLowerInvariant().TrimEnd('\\')+"\\";
  if(p.Contains(@"\.lmstudio\")||p.Contains(@"\lm studio\"))return "LM Studio";
  if(p.Contains(@"\.ollama\")||p.Contains(@"\ollama\")||p.Contains(@"\models\blobs\"))return "Ollama";
  if(p.Contains(@"\huggingface\")||p.Contains(@"\models--"))return "Hugging Face";
  if(p.Contains(@"\.openclaw\")||p.Contains(@"\openclawtray\")||p.Contains(@"\openclaw\"))return "OpenClaw";
  if(p.Contains(@"\comfyui\"))return "ComfyUI";
  if(p.Contains(@"\llama.cpp\"))return "llama.cpp";
  foreach(var k in new[]{"gpt4all","anythingllm","stable-diffusion","jan.ai","jan","inklingserver"})if(p.Contains("\\"+k+"\\"))return k;
  return "";
 }
 public static bool BypassAI(string p){
  string name=Path.GetFileName(p.TrimEnd('\\')).ToLowerInvariant();
  return new[]{".lmstudio",".ollama",".openclaw","openclawtray","comfyui","huggingface"}.Contains(name)||name.StartsWith("models--");
 }
 static bool Blocked(string dir){
  if(!Safety.ProtectedPath(dir))return false;
  if(Storage(dir)=="")return true;
  string root=Path.GetPathRoot(dir);
  string clean=root+String.Join("\\",dir.Substring(root.Length).Split('\\').Select(x=>BypassAI(x)?"ModelStore":x));
  return Safety.ProtectedPath(clean);
 }
 public Scan Run(string root,CancellationToken t,Action<string> progress,int parallel) {
  Root=Path.GetFullPath(root);Safety.CheckAncestors(Root);
  if(Blocked(Root))throw new IOException("Системная или защищённая папка исключена.");
  bool usb=new DriveInfo(Path.GetPathRoot(Root)).DriveType!=DriveType.Fixed;
  var watch=Stopwatch.StartNew();long last=0;
  Action<string> walk=path=>{
   var dirs=new Stack<string>();dirs.Push(path);
   while(dirs.Count>0){
    t.ThrowIfCancellationRequested();Gate.Wait(t);
    string dir=dirs.Pop();
    try{
     if((File.GetAttributes(dir)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){Interlocked.Increment(ref Skipped);continue;}
     foreach(var item in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
      t.ThrowIfCancellationRequested();Gate.Wait(t);
      long count=Interlocked.Increment(ref Count);
      if(watch.ElapsedMilliseconds-Interlocked.Read(ref last)>250){Interlocked.Exchange(ref last,watch.ElapsedMilliseconds);progress("Проверено "+count.ToString("N0")+" объектов  ·  "+Root);}
      try{
       string p=item.FullName;var a=item.Attributes;
       if((a&(FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){Interlocked.Increment(ref Excluded);continue;}
       if(item is DirectoryInfo){if(parallel>1&&path==Root&&dir==Root)continue;if(!Blocked(p))dirs.Push(p);else Interlocked.Increment(ref Excluded);continue;}
       var f=(FileInfo)item;long size=f.Length;var time=f.LastWriteTimeUtc;string ai=Storage(p);
       bool managed=ai!="";
       string reason=managed?"":ProRules.Candidate(p,time,a,size);
       if(managed){
        string ext=f.Extension.ToLowerInvariant();
        if(new[]{".gguf",".ggml",".safetensors",".pt",".ckpt",".onnx",".pth"}.Contains(ext)||
          (p.IndexOf(@"\blobs\",StringComparison.OrdinalIgnoreCase)>=0&&size>0)||
          (ext==".bin"&&p.IndexOf(@"\models\",StringComparison.OrdinalIgnoreCase)>=0))reason=ai+" · через приложение";
       }
       bool readOnly=false;
       if(reason==""&&Inventory&&!managed&&!Safety.ProtectedPath(p)&&(a&(FileAttributes.Hidden|FileAttributes.ReadOnly))==0&&size>=1024*1024&&new[]{"Фото","Видео","Документы","Аудио","Архивы","Диск / образ"}.Contains(Theme.CategoryOf(p))){reason="Личные данные · только просмотр";readOnly=true;}
       if(reason==""){Interlocked.Increment(ref Excluded);continue;}
       string id=FileIdentity.Read(p);
       if(id==null){Interlocked.Increment(ref Skipped);continue;}
       var n=new Entry(p,null,false){Identity=id,Bytes=size,Modified=time,Locked=managed||usb||readOnly,CleanupReason=usb?"USB · только чтение":reason};
       if(managed)n.Category="ИИ и модели";
       else if(reason=="Старые временные"||reason.StartsWith("Дамп"))n.Category="Кеш и дампы";
       else if(n.Category=="Программы")n.Category="Установщики";
       lock(Files)Files.Add(n);
      }catch(OperationCanceledException){throw;}catch{Interlocked.Increment(ref Skipped);}
     }
    }catch(OperationCanceledException){throw;}catch{Interlocked.Increment(ref Skipped);}
   }
  };
  // Partition the first directory level. A separate pass handles only root files.
  if(parallel==1)walk(Root);
  else {
   var starts=new List<string>();
   try{foreach(var d in new DirectoryInfo(Root).EnumerateDirectories()){
    t.ThrowIfCancellationRequested();
    try{if((d.Attributes&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Offline))==0&&!Blocked(d.FullName))starts.Add(d.FullName);else Excluded++;}catch{Skipped++;}
   }}catch(OperationCanceledException){throw;}catch{Skipped++;parallel=1;}
   if(parallel==1)walk(Root);
   else {starts.Add(Root);Parallel.ForEach(starts,new ParallelOptions{MaxDegreeOfParallelism=parallel,CancellationToken=t},walk);}
  }
  Files=Files.GroupBy(x=>x.Identity).Select(g=>g.First()).OrderByDescending(x=>x.Bytes).ToList();return this;
 }
 public static string Hash(Entry n,CancellationToken t){
  Safety.CheckAncestors(n.Path);if(FileIdentity.Read(n.Path)!=n.Identity)throw new IOException("Файл подменён");
  using(var s=new FileStream(n.Path,FileMode.Open,FileAccess.Read,FileShare.Read))
  using(var h=SHA256.Create()){
   byte[] b=new byte[262144];int k;
   while((k=s.Read(b,0,b.Length))>0){t.ThrowIfCancellationRequested();h.TransformBlock(b,0,k,b,0);}
   h.TransformFinalBlock(b,0,0);return Convert.ToBase64String(h.Hash);
  }
 }
 public static int Duplicates(List<Entry> files,CancellationToken t,Action<string> progress){
  var groups=new Dictionary<string,List<Entry>>();int i=0;
  foreach(var n in files.Where(x=>!x.Removed&&x.Bytes>0).GroupBy(x=>x.Bytes).Where(g=>g.Count()>1).SelectMany(g=>g)){
   t.ThrowIfCancellationRequested();progress("Сравнение SHA-256  ·  "+(++i));
   try{var hash=Hash(n,t);if(!groups.ContainsKey(hash))groups[hash]=new List<Entry>();groups[hash].Add(n);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  foreach(var n in files)n.DuplicateGroup=0;
  int id=0;foreach(var g in groups.Values.Where(g=>g.Count>1)){id++;foreach(var n in g)n.DuplicateGroup=id;}return id;
 }
}
class History:IDisposable {
 const string lib="winsqlite3.dll";
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_open16(string file,out IntPtr db);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int length,out IntPtr stmt,IntPtr tail);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
 [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
 IntPtr db;
 public History(){
  Directory.CreateDirectory(ProConfig.Home);
  if(sqlite3_open16(Path.Combine(ProConfig.Home,"history.db"),out db)!=0)throw new IOException("История недоступна");
  Query("CREATE TABLE IF NOT EXISTS scans(id INTEGER PRIMARY KEY, root TEXT, stamp TEXT, size INTEGER, free INTEGER, count INTEGER, skip INTEGER)");
  Query("CREATE TABLE IF NOT EXISTS folders(scan INTEGER, name TEXT, bytes INTEGER)");
 }
 public static string Q(string value)=>"'"+value.Replace("'","''")+"'";
 public List<string[]> Query(string sql,int cols=0){
  IntPtr s;if(sqlite3_prepare16_v2(db,sql,-1,out s,IntPtr.Zero)!=0)throw new IOException("Ошибка базы истории");
  var rows=new List<string[]>();try{int code;while((code=sqlite3_step(s))==100){
   var r=new string[cols];for(int i=0;i<cols;i++)r[i]=Marshal.PtrToStringUni(sqlite3_column_text16(s,i));rows.Add(r);
  }if(code!=101)throw new IOException("Не удалось обновить историю");return rows;}finally{sqlite3_finalize(s);}
 }
 public void Save(Scan scan){
  Query("BEGIN IMMEDIATE");
  long free=new DriveInfo(Path.GetPathRoot(scan.Root)).AvailableFreeSpace;
  Query("INSERT INTO scans(root,stamp,size,free,count,skip) VALUES("+Q(scan.Root)+","+Q(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))+","+scan.Files.Sum(x=>x.Bytes)+","+free+","+scan.Files.Count+","+scan.Skipped+")");
  string id=Query("SELECT last_insert_rowid()",1)[0][0];
  foreach(var group in scan.Files.GroupBy(x=>x.Folder))Query("INSERT INTO folders VALUES("+id+","+Q(group.Key)+","+group.Sum(x=>x.Bytes)+")");
  Query("DELETE FROM scans WHERE id NOT IN (SELECT id FROM scans ORDER BY id DESC LIMIT 100)");
  Query("DELETE FROM folders WHERE scan NOT IN (SELECT id FROM scans)");Query("COMMIT");
 }
 public string Report(string root){
  var rows=Query("SELECT id,stamp,size,free,count,skip FROM scans WHERE root="+Q(root)+" ORDER BY id DESC LIMIT 30",6);
  var b=new StringBuilder("Источник  "+root+"\n\n");
  if(rows.Count==0)return "Сначала выполните сканирование этого источника.";
  if(rows.Count>1){
   b.AppendLine("Изменения по папкам за два последних сканирования\n");
   string sql="SELECT name,SUM(CASE WHEN scan="+rows[0][0]+" THEN bytes ELSE -bytes END) AS delta FROM folders WHERE scan IN ("+rows[0][0]+","+rows[1][0]+") GROUP BY name HAVING delta<>0 ORDER BY delta DESC LIMIT 40";
   var changes=Query(sql,2);
   if(changes.Count==0)b.AppendLine("Объёмы не изменились.");
   foreach(var r in changes){long n=long.Parse(r[1]);b.AppendLine((n>0?"+":"−")+Theme.Size(Math.Abs(n))+"    "+r[0]);}
  }
  b.AppendLine("\nСнимки результатов · пропуски влияют на сравнение\n");
  foreach(var r in rows)b.AppendLine(r[1]+"    "+Theme.Size(long.Parse(r[2]))+"    "+r[4]+" файлов    свободно "+Theme.Size(long.Parse(r[3]))+"    пропущено "+r[5]);return b.ToString();
 }
 public void Dispose(){sqlite3_close(db);}
}
static class Catalog {
 public static List<string> Programs(bool startup){
  var rows=new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
  foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
  foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
  try{using(var h=RegistryKey.OpenBaseKey(hive,view))
   using(var k=h.OpenSubKey(startup?@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run":@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")){
    if(k==null)continue;
    if(startup){foreach(var key in k.GetValueNames())rows.Add(key+"    ·    "+(hive==RegistryHive.CurrentUser?"Пользователь":"Компьютер"));continue;}
    foreach(var key in k.GetSubKeyNames())try{using(var a=k.OpenSubKey(key)){
     string name=a?.GetValue("DisplayName") as string;if(String.IsNullOrEmpty(name)||Convert.ToString(a.GetValue("SystemComponent"))=="1")continue;
     long size;long.TryParse(Convert.ToString(a.GetValue("EstimatedSize")),out size);
     rows.Add(name+"    ·    "+a.GetValue("DisplayVersion")+"    ·    "+(size>0?Theme.Size(size*1024):"размер неизвестен"));
    }}catch{}
   }}catch{}
  if(startup)foreach(var k in new[]{Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup})try{foreach(var path in Directory.GetFiles(Environment.GetFolderPath(k)))if(!path.EndsWith("desktop.ini"))rows.Add(Path.GetFileName(path)+"    ·    папка автозагрузки");}catch{}
  return rows.ToList();
 }
}
}

