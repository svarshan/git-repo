using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32.SafeHandles;
using System.Management;
using System.Runtime.InteropServices;


using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;


namespace MoOLVa {
static class Theme {
 public static string Size(long n) { double v=n; string[] u={"Б","КиБ","МиБ","ГиБ","ТиБ","ПиБ"}; int i=0;while(v>=1024&&i<u.Length-1){v/=1024;i++;}return v.ToString(i==0?"0":"0.##")+" "+u[i]; }
 public static string CategoryOf(string path) {
  string e=Path.GetExtension(path).ToLowerInvariant(), p=path.ToLowerInvariant();
  if(p.Contains(@"\.ollama\models\blobs\")||p.Contains(@"\ollama\models\blobs\")||(p.Contains(@"\models--")&&p.Contains(@"\blobs\"))||e==".gguf"||e==".ggml"||e==".safetensors"||e==".ckpt"||(new[]{".pt",".pth",".onnx",".bin"}.Contains(e)&&(p.Contains(@"\models\")||p.Contains(@"\checkpoints\")||p.Contains("comfyui")||p.Contains("huggingface")))) return "ИИ и модели";
  if(new[]{".mp4",".mkv",".avi",".mov",".webm",".m4v",".wmv",".ts"}.Contains(e))return "Видео";
  if(new[]{".jpg",".jpeg",".png",".webp",".gif",".heic",".raw",".dng",".tif",".bmp",".psd"}.Contains(e))return "Фото";
  if(new[]{".zip",".7z",".rar",".tar",".gz",".xz",".bz2"}.Contains(e))return "Архивы";
  if(new[]{".doc",".docx",".pdf",".txt",".xlsx",".xls",".ppt",".pptx",".csv",".odt",".epub",".rtf"}.Contains(e))return "Документы";
  if(new[]{".exe",".dll",".msi",".sys",".appx",".msix",".apk"}.Contains(e))return "Программы";
  if(new[]{".mp3",".wav",".flac",".ogg",".aac",".m4a",".wma"}.Contains(e))return "Аудио";
  if(new[]{".iso",".vhd",".vhdx",".vmdk",".img"}.Contains(e))return "Диск / образ";
  return "Прочее";
 }
}
class Entry {
 public string Name{get;set;} public string Path{get;set;} public string Category{get;set;} public string CleanupReason{get;set;} public string Identity; public bool Locked; public bool ManagedModel; public bool Mark{get;set;} public bool Enabled=>!Locked&&!Removed; public string Amount=>Theme.Size(Bytes); public string Date=>Modified.ToLocalTime().ToString("dd.MM.yyyy"); public string Display=> (DuplicateGroup>0?"№"+DuplicateGroup+"   ":"")+Name; public string Kind=>Category; public string Folder=>System.IO.Path.GetDirectoryName(Path); public int DuplicateGroup; public long Bytes{get;set;} public long Files,Folders; public DateTime Modified{get;set;} public bool Dir, Incomplete, Removed; public Entry Parent;
 public List<Entry> Children;
 public Entry(string path,Entry parent,bool dir) {Path=path;Parent=parent;Dir=dir;Name=System.IO.Path.GetFileName(path.TrimEnd('\\'));if(String.IsNullOrEmpty(Name))Name=path;if(dir){Category="Папка";Children=new List<Entry>();}else Category=Theme.CategoryOf(path);}
}
static class Safety {
 public static void CheckAncestors(string path) {
  string p=Path.GetFullPath(path);while(!String.IsNullOrEmpty(p)){
   if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка или точка подключения: "+p);
   DirectoryInfo parent=Directory.GetParent(p);p=parent==null?null:parent.FullName;
  }
 }
 static bool Under(string path,string folder){if(String.IsNullOrEmpty(folder))return false;string f=folder.TrimEnd('\\')+"\\";return path.StartsWith(f,StringComparison.OrdinalIgnoreCase)||String.Equals(path,folder,StringComparison.OrdinalIgnoreCase);}
 static readonly string[] protectedLocations={Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)};
 static readonly HashSet<string> protectedRoots=new HashSet<string>(new[]{"Windows","Windows.old","Program Files","Program Files (x86)","ProgramData","Recovery","System Volume Information","$Recycle.Bin","Boot","PerfLogs","Config.Msi","Documents and Settings","$WINDOWS.~BT","$WinREAgent","MSOCache","OEM","EFI","WindowsApps","WpSystem","WUDownloadCache","SteamLibrary","XboxGames","ModifiableWindowsApps"},StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> installedSegments=new HashSet<string>(new[]{"Windows","Windows.old","Program Files","Program Files (x86)","ProgramData","WindowsApps","WpSystem","steamapps","SteamLibrary","XboxGames","ModifiableWindowsApps","Games","Игры",".git",".openclaw","OpenClawTray","ComfyUI","MoOLVa_Quarantine",".ollama",".lmstudio","huggingface","node_modules"},StringComparer.OrdinalIgnoreCase);
 public static bool ProtectedPath(string path,bool models=false){
  string p=Path.GetFullPath(path);string root=Path.GetPathRoot(p);
  if(protectedLocations.Any(b=>Under(p,b)))return true; if(Under(p,ProConfig.Home))return true; string users=Path.Combine(root,"Users");if(Under(p,users)&&!String.Equals(p.TrimEnd('\\'),users,StringComparison.OrdinalIgnoreCase)&&!Under(p,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))return true;
  string rest=p.Substring(root.Length);int slash=rest.IndexOf('\\');string first=slash<0?rest:rest.Substring(0,slash);if(protectedRoots.Contains(first))return true;foreach(string piece in rest.Split('\\'))if((installedSegments.Contains(piece)||piece.StartsWith("models--",StringComparison.OrdinalIgnoreCase))&&!(models&&Scan.BypassAI(piece)))return true;return false;
 }
 public static void ValidateFile(Entry e,bool managed=false){
  if(e==null||e.Dir||e.Removed||e.Locked)throw new IOException("Выберите обычный файл.");
  string p=Path.GetFullPath(e.Path);
  string root=Path.GetPathRoot(p);
  string[] blocked={Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),root+"Windows",root+"Program Files",root+"Program Files (x86)",root+"ProgramData",root+"Recovery",root+"System Volume Information",root+"$Recycle.Bin",root+"Boot"};
  foreach(string b in blocked)if(Under(p,b))throw new IOException("Защищённая системная папка. Удаление запрещено.");
  if(new DriveInfo(root).DriveType!=DriveType.Fixed)throw new IOException("Перемещение в корзину разрешено только на локальном фиксированном диске.");
  CheckAncestors(p);
  if(String.Equals(p,System.Reflection.Assembly.GetExecutingAssembly().Location,StringComparison.OrdinalIgnoreCase))throw new IOException("Запущенная программа исключена.");
  FileInfo f=new FileInfo(p);
  if(!f.Exists||f.Length!=e.Bytes||f.LastWriteTimeUtc!=e.Modified||String.IsNullOrEmpty(e.Identity)||FileIdentity.Read(p)!=e.Identity)throw new IOException("Файл изменился или исчез. Пересканируйте папку.");
  if(e.ManagedModel){
   if(!managed||!ModelPolicy.Eligible(p,f.Attributes,f.Length))throw new IOException("Модель защищена или не прошла проверку. Используйте подтверждённое перемещение модели.");
  }else if(ProtectedPath(p)||String.IsNullOrEmpty(ProRules.Candidate(p,f.LastWriteTimeUtc,f.Attributes,f.Length)))throw new IOException("Файл не соответствует безопасным правилам очистки. Удаление запрещено.");
  if(new[]{".sys",".dll",".exe",".msi",".efi",".cab",".lnk",".msix",".appx"}.Contains(f.Extension.ToLowerInvariant())&&!ProRules.DownloadInstaller(p)&&!ProRules.PendingUpdater(p))throw new IOException("Исполняемые и системные файлы нельзя удалять из анализатора.");
 }
}
static class ProConfig{
 public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MoOLVa","PCCleaner6");
 public static string History=Path.Combine(Home,"History");
}
static class ProRules {
 public static bool Under(string path,string folder){return !String.IsNullOrEmpty(folder)&&(path.Equals(folder,StringComparison.OrdinalIgnoreCase)||path.StartsWith(folder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase));}
 public static string Downloads=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
  static readonly HashSet<string> downloadFolders=new HashSet<string>(new[]{"Downloads","Загрузки","Download","Installers","Установщики","Дистрибутивы","Setup"},StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> tempFolders=new HashSet<string>(new[]{"Temp","Tmp","Temporary","Временные","Временные файлы"},StringComparer.OrdinalIgnoreCase);
 static bool HasFolder(string path,HashSet<string> names){var parent=Path.GetDirectoryName(path);if(String.IsNullOrEmpty(parent))return false;return parent.Split('\\').Any(x=>names.Contains(x));}
 public static bool DownloadInstaller(string path){return (Under(path,Downloads)||HasFolder(path,downloadFolders))&&new[]{".exe",".msi",".msix",".appx"}.Contains(Path.GetExtension(path).ToLowerInvariant());}
 static bool InAppData(string path){return path.Split('\\').Any(x=>String.Equals(x,"AppData",StringComparison.OrdinalIgnoreCase));}

 public static bool PendingUpdater(string path){
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(!Under(path,local))return false;
  string pending=Path.GetDirectoryName(path),updater=Path.GetDirectoryName(pending);
  if(String.IsNullOrEmpty(updater)||!String.Equals(Path.GetDirectoryName(updater),local,StringComparison.OrdinalIgnoreCase)||!String.Equals(Path.GetFileName(pending),"pending",StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(updater).EndsWith("-updater",StringComparison.OrdinalIgnoreCase))return false;
  string ext=Path.GetExtension(path).ToLowerInvariant();return ext==".exe"||ext==".msi"||String.Equals(Path.GetFileName(path),"update-info.json",StringComparison.OrdinalIgnoreCase);
 }
 public static string Candidate(string path,DateTime modified,FileAttributes attributes,long bytes=0){
  if((attributes&(FileAttributes.Offline|FileAttributes.Directory|FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0||Safety.ProtectedPath(path))return "";
  
  string ext=Path.GetExtension(path).ToLowerInvariant(),local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(path.IndexOf(@"\models\blobs\",StringComparison.OrdinalIgnoreCase)>=0||PendingUpdater(path))return "";
  if(!InAppData(path)&&DownloadInstaller(path)&&!Path.GetFileName(path).StartsWith("MoOLVa_PC_Cleaner",StringComparison.OrdinalIgnoreCase))return "EXE: проверить";
  if(!InAppData(path)&&(ext==".gguf"||ext==".safetensors"||ext==".ggml"))return "Модель: проверить";
  if(modified>=DateTime.UtcNow.AddDays(-7))return "";
  if((Under(path,Path.Combine(local,"Temp"))||(Under(path,Path.GetTempPath())&&Under(path,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))))&&new[]{".tmp",".temp",".log",".dmp"}.Contains(ext))return "Старые временные";
  if(Under(path,Path.Combine(local,"CrashDumps"))&&ext==".dmp")return "Дамп сбоя";
  // Other volumes: only explicit candidate patterns; unknown temp locations,
  // downloaded installables, archives and models are manual-review items.
  if(!InAppData(path)){
   if(HasFolder(path,tempFolders)&&new[]{".tmp",".temp",".log",".dmp"}.Contains(ext))return "Временные: проверить";
   if(ext==".tmp"||ext==".temp"||ext==".crdownload"||ext==".part")return "Остаток: проверить";
   if(bytes>=64L*1024*1024&&new[]{".zip",".7z",".rar",".tar",".gz",".iso"}.Contains(ext))return ext==".iso"?"ISO: проверить":"Архив: проверить";
  }
  if(new[]{".sys",".dll",".exe",".msi",".efi",".cab",".lnk",".msix",".appx",".bat",".cmd",".ps1",".vbs",".scr"}.Contains(ext))return "";
  string[] browsers={Path.Combine(local,@"Google\Chrome\User Data"),Path.Combine(local,@"Microsoft\Edge\User Data"),Path.Combine(local,@"BraveSoftware\Brave-Browser\User Data")};
  foreach(string browser in browsers)if(Under(path,browser)){string rest=path.Substring(browser.Length).TrimStart('\\');string[] parts=rest.Split('\\');if(parts.Length>=4&&(parts[0]=="Default"||parts[0].StartsWith("Profile ",StringComparison.OrdinalIgnoreCase))&&((parts[1]=="Cache"&&parts[2]=="Cache_Data")||parts[1]=="GPUCache"||parts[1]=="Code Cache"))return "";}
  return "";
 }
 public static bool NeedsReview(Entry e){return Cleanup(e).IndexOf("проверить",StringComparison.OrdinalIgnoreCase)>=0;}
 public static string Cleanup(Entry e){return e.Dir?"":e.CleanupReason??Candidate(e.Path,e.Modified,FileAttributes.Normal,e.Bytes);}
 public static string PackageKind(string path){
  string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  string ol=Path.Combine(home,@".ollama\models"),lm=Path.Combine(home,@".lmstudio\models"),hf=Path.Combine(home,@".cache\huggingface\hub");
  if(path.Equals(ol,StringComparison.OrdinalIgnoreCase))return "Ollama — ВСЕ модели";
  if(Under(path,lm)&&!path.Equals(lm,StringComparison.OrdinalIgnoreCase)&&path.Substring(lm.Length).TrimStart('\\').Split('\\').Length==2)return "LM Studio";
  if(Under(path,hf)&&!path.Equals(hf,StringComparison.OrdinalIgnoreCase)&&path.Substring(hf.Length).TrimStart('\\').Split('\\').Length==1&&Path.GetFileName(path).StartsWith("models--",StringComparison.OrdinalIgnoreCase))return "Hugging Face";
  return "";
 }
}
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
  public static string JournalRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MoOLVa","PCCleaner3","QuarantineJournal");
  const string Folder="MoOLVa_Quarantine";
  public static void CheckActive(Entry n){
   if(n.Category!="ИИ и модели")return;
   ModelPolicy.CheckOwner(n);
  }
  public static QuarantineItem Move(Entry n){
   Safety.ValidateFile(n,true);CheckActive(n);ModelPolicy.CheckExclusive(n);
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
   Safety.ValidateFile(n,true);CheckActive(n);
   ModelPolicy.CheckExclusive(n); // fail if currently in use
   Safety.ValidateFile(n,true);Safety.CheckAncestors(dir);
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
    if(!String.Equals(Path.GetFullPath(n.Original),n.Original,StringComparison.OrdinalIgnoreCase)||(Safety.ProtectedPath(n.Original)&&!ModelPolicy.Recognized(n.Original)))throw new IOException("Защищённое назначение.");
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
 static class DiskDiagnostic {
 static string V(ManagementBaseObject o,string key){try{var x=o[key];if(x==null)return "н/д";var arr=x as Array;return arr!=null?String.Join(", ",arr.Cast<object>().Select(y=>y.ToString())):x.ToString();}catch{return "н/д";}}
 static void Query(StringBuilder b,string scope,string query,string[] keys,CancellationToken t){try{
  using(var s=new ManagementObjectSearcher(scope,query)){s.Options.Timeout=TimeSpan.FromSeconds(10);using(var list=s.Get()){foreach(ManagementObject o in list){t.ThrowIfCancellationRequested();using(o){foreach(string k in keys)b.AppendLine(k+": "+V(o,k));b.AppendLine();}}}}
 }catch(OperationCanceledException){throw;}catch(Exception x){b.AppendLine("Недоступно: "+x.Message+"\r\n");}}
 public static string Read(CancellationToken t){
  var b=new StringBuilder("ДИАГНОСТИКА (только чтение)\r\n\r\n");foreach(var d in DriveInfo.GetDrives()){t.ThrowIfCancellationRequested();try{if(d.IsReady)b.AppendLine(d.Name+" "+d.DriveFormat+" | "+Theme.Size(d.AvailableFreeSpace)+" свободно / "+Theme.Size(d.TotalSize));}catch{}}
  b.AppendLine("\r\nСИСТЕМА — WMI");
   Query(b,@"root\cimv2","SELECT * FROM Win32_OperatingSystem",new[]{"Caption","Version","BuildNumber","TotalVisibleMemorySize","FreePhysicalMemory"},t);
   Query(b,@"root\cimv2","SELECT * FROM Win32_Processor",new[]{"Name","NumberOfCores","NumberOfLogicalProcessors","LoadPercentage"},t);
   Query(b,@"root\cimv2","SELECT * FROM Win32_VideoController",new[]{"Name","DriverVersion"},t);
   Query(b,@"root\cimv2","SELECT * FROM Win32_Battery",new[]{"Name","EstimatedChargeRemaining","BatteryStatus"},t);
   b.AppendLine("\r\nФИЗИЧЕСКИЕ ДИСКИ — WMI");Query(b,@"root\cimv2","SELECT * FROM Win32_DiskDrive",new[]{"Model","InterfaceType","Size","Status"},t);
  b.AppendLine("STORAGE — HealthStatus: 0 Healthy, 1 Warning, 2 Unhealthy (если провайдер возвращает значение)");
  Query(b,@"root\Microsoft\Windows\Storage","SELECT * FROM MSFT_PhysicalDisk",new[]{"DeviceId","FriendlyName","MediaType","HealthStatus","OperationalStatus","Size"},t);
  b.AppendLine("СЧЁТЧИКИ НАДЁЖНОСТИ — температура °C, Wear (если поддерживается)");Query(b,@"root\Microsoft\Windows\Storage","SELECT * FROM MSFT_StorageReliabilityCounter",new[]{"DeviceId","Temperature","TemperatureMax","Wear","PowerOnHours","ReadErrorsTotal","WriteErrorsTotal"},t);
  b.AppendLine("Отсутствующее значение не означает исправность. Данные WMI/Storage зависят от драйвера, прав и контроллера; это не полный SMART-тест.");return b.ToString();
 }
}
}

