using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Management;
using System.Diagnostics;
using Microsoft.VisualBasic.FileIO;

namespace MoOLVa {
static class ProConfig {
 public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MoOLVa","DiskAnalyzer");
 public static string History=Path.Combine(Home,"History");
 public static bool Light=false,Winter=true,Snow=true;public static int FontSize=10;
 public static void Load(){try{string[] a=File.ReadAllLines(Path.Combine(Home,"settings-winter.txt"));Winter=a[0]=="winter";Light=a[0]=="light";int n;if(a.Length>1&&int.TryParse(a[1],out n)&&n>=9&&n<=13)FontSize=n;if(a.Length>2)Snow=a[2]!="off";}catch{}}
 public static void Save(int theme,int size){Winter=theme==0;Light=theme==2;FontSize=size;SaveCurrent();}
 public static void SaveCurrent(){Directory.CreateDirectory(Home);File.WriteAllLines(Path.Combine(Home,"settings-winter.txt"),new[]{Winter?"winter":Light?"light":"dark",FontSize.ToString(),Snow?"on":"off"});}
 public static float Font(float size){return size+FontSize-10;}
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
  if((attributes&(FileAttributes.Directory|FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0||Safety.ProtectedPath(path))return "";
  if(modified>=DateTime.UtcNow.AddDays(-7))return "";
  string ext=Path.GetExtension(path).ToLowerInvariant(),local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(PendingUpdater(path))return "Кеш обновления";
  if(!InAppData(path)&&DownloadInstaller(path))return "EXE: проверить";
  if(!InAppData(path)&&(ext==".gguf"||ext==".safetensors"||ext==".ggml"))return "Модель: проверить";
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
  foreach(string browser in browsers)if(Under(path,browser)){string rest=path.Substring(browser.Length).TrimStart('\\');string[] parts=rest.Split('\\');if(parts.Length>=4&&(parts[0]=="Default"||parts[0].StartsWith("Profile ",StringComparison.OrdinalIgnoreCase))&&((parts[1]=="Cache"&&parts[2]=="Cache_Data")||parts[1]=="GPUCache"||parts[1]=="Code Cache"))return "Кеш браузера";}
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
class HistoryItem {public string Path;public long Bytes,Ticks;}
class HistoryData {public string Root;public DateTime Date;public bool Partial;public Dictionary<string,HistoryItem> Files=new Dictionary<string,HistoryItem>(StringComparer.OrdinalIgnoreCase);}
class HistoryChange {public string State,Path;public long Old,Now;}
static class HistoryStore {
 public static string Write(ScanResult data,CancellationToken token){
  Directory.CreateDirectory(ProConfig.History);string file=Path.Combine(ProConfig.History,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6)+".mda");
  try{
   using(var fs=new FileStream(file+".tmp",FileMode.CreateNew,FileAccess.Write,FileShare.None))
   using(var w=new BinaryWriter(fs,Encoding.UTF8)){
    w.Write("MOOLVA_SAFE_SNAPSHOT_3");w.Write(data.Root.Path);w.Write(DateTime.UtcNow.Ticks);w.Write(data.Partial);w.Write(data.Files.Count(n=>!n.Removed));
    foreach(var n in data.Files){token.ThrowIfCancellationRequested();if(n.Removed)continue;w.Write(n.Path);w.Write(n.Bytes);w.Write(n.Modified.Ticks);}
   }
   File.Move(file+".tmp",file);return file;
  }catch{try{File.Delete(file+".tmp");}catch{}throw;}
 }
 public static HistoryData Read(string file,CancellationToken token){
  var h=new HistoryData();using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))using(var r=new BinaryReader(fs,Encoding.UTF8)){
   if(r.ReadString()!="MOOLVA_SAFE_SNAPSHOT_3")throw new IOException("Снимок старой версии содержит все файлы. Создайте новый безопасный снимок.");
   h.Root=r.ReadString();h.Date=new DateTime(r.ReadInt64(),DateTimeKind.Utc);h.Partial=r.ReadBoolean();int count=r.ReadInt32();if(count<0||count>1500000||fs.Length>1024L*1024*1024)throw new IOException("Недопустимый размер снимка.");
   for(int i=0;i<count;i++){token.ThrowIfCancellationRequested();var n=new HistoryItem{Path=r.ReadString(),Bytes=r.ReadInt64(),Ticks=r.ReadInt64()};h.Files[n.Path]=n;}
  }return h;
 }
 public static List<HistoryChange> Compare(ScanResult current,HistoryData old,CancellationToken token,out int count){
  if(!String.Equals(current.Root.Path.TrimEnd('\\'),old.Root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))throw new IOException("Снимок относится к другому источнику: "+old.Root);
  var changes=new List<HistoryChange>();count=0;
  Action<HistoryChange> add=c=>{if(changes.Count<10000)changes.Add(c);};
  foreach(var n in current.Files){token.ThrowIfCancellationRequested();if(n.Removed)continue;HistoryItem before;
   if(!old.Files.TryGetValue(n.Path,out before)){count++;add(new HistoryChange{State=old.Partial?"Не был в снимке":"Новый",Path=n.Path,Now=n.Bytes});}
   else{if(before.Bytes!=n.Bytes||before.Ticks!=n.Modified.Ticks){count++;add(new HistoryChange{State=n.Bytes>before.Bytes?"Увеличился":n.Bytes<before.Bytes?"Уменьшился":"Изменён",Path=n.Path,Old=before.Bytes,Now=n.Bytes});}old.Files.Remove(n.Path);}
  }
  foreach(var n in old.Files.Values){token.ThrowIfCancellationRequested();if(String.IsNullOrEmpty(ProRules.Candidate(n.Path,new DateTime(n.Ticks,DateTimeKind.Utc),FileAttributes.Normal,n.Bytes)))continue;count++;add(new HistoryChange{State=current.Partial?"Не найден (неполный поиск)":"Не найден",Path=n.Path,Old=n.Bytes});}
  return changes;
 }
}
partial class MainForm {
 Button toolsButton;ToolStripMenuItem histSave,histCompare,aiMenu,dupMenu,cleanupMenu;
 void BuildProMenu(FlowLayoutPanel filters){
  toolsButton=ButtonText("Инструменты ▾",128,false);filters.Controls.Add(toolsButton);
  var menu=new ContextMenuStrip{Renderer=new SoftMenuRenderer(),BackColor=Theme.Panel,ForeColor=Theme.Text};
  histSave=new ToolStripMenuItem("Сохранить снимок диска");histSave.Click+=(s,e)=>SaveSnapshot();menu.Items.Add(histSave);
  histCompare=new ToolStripMenuItem("Сравнить с сохранённым снимком");histCompare.Click+=(s,e)=>CompareSnapshot();menu.Items.Add(histCompare);
  menu.Items.Add(new ToolStripSeparator());
  aiMenu=new ToolStripMenuItem("Скачанные модели ИИ");aiMenu.Click+=(s,e)=>{mode.SelectedIndex=2;category.SelectedIndex=0;search.Clear();RefreshView();};menu.Items.Add(aiMenu);
  cleanupMenu=new ToolStripMenuItem("Кандидаты на очистку");cleanupMenu.Click+=(s,e)=>{mode.SelectedIndex=8;category.SelectedIndex=0;search.Clear();RefreshView();};menu.Items.Add(cleanupMenu);
  dupMenu=new ToolStripMenuItem("Менеджер группы дубликатов");dupMenu.Click+=(s,e)=>ManageDuplicate();menu.Items.Add(dupMenu);
  menu.Items.Add(new ToolStripSeparator());menu.Items.Add("Диагностика накопителей",null,(s,e)=>Diagnostics());menu.Items.Add("Настройки интерфейса",null,(s,e)=>Settings());
  toolsButton.Click+=(s,e)=>{histSave.Enabled=histCompare.Enabled=aiMenu.Enabled=cleanupMenu.Enabled=data!=null&&!busy;dupMenu.Enabled=!busy&&dupReady&&selected!=null&&duplicates.Contains(selected);menu.Show(toolsButton,new Point(0,toolsButton.Height));};
 }
 Form Dialog(string title,int w,int h){return new NightDialog{Text=title,StartPosition=FormStartPosition.CenterParent,Size=new Size(w,h),MinimumSize=new Size(400,270),Font=Font,BackColor=Theme.Back,ForeColor=Theme.Text,AutoScaleMode=AutoScaleMode.Dpi};}
 DataGridView ProGrid(string[] cols){
  var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None,BackgroundColor=Theme.Panel,EnableHeadersVisualStyles=false,BorderStyle=BorderStyle.None,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,ScrollBars=ScrollBars.Both};
  g.DefaultCellStyle.BackColor=Theme.Panel;g.DefaultCellStyle.SelectionBackColor=SoftPaint.Mix(Theme.Panel,Theme.Accent,.22f);g.DefaultCellStyle.SelectionForeColor=Theme.Text;g.AlternatingRowsDefaultCellStyle.BackColor=SoftPaint.Mix(Theme.Panel,Theme.Back,.24f);g.DefaultCellStyle.Padding=new Padding(6,2,6,2);g.DefaultCellStyle.ForeColor=Theme.Text;g.ColumnHeadersDefaultCellStyle.BackColor=Theme.Back;g.ColumnHeadersDefaultCellStyle.ForeColor=Theme.Text;g.RowTemplate.Height=Math.Max(26,Font.Height+8);
  for(int i=0;i<cols.Length;i++){var c=new DataGridViewTextBoxColumn{HeaderText=cols[i],Width=i==cols.Length-1?480:150,SortMode=DataGridViewColumnSortMode.NotSortable};g.Columns.Add(c);}return g;
 }
 void BeginPro(string msg){busy=true;cts=new CancellationTokenSource();status.Text=msg;progress.Visible=true;progress.MarqueeAnimationSpeed=25;UpdateActions();}
 void EndPro(){busy=false;progress.Visible=false;cts.Dispose();cts=null;UpdateActions();if(closeWhenDone)BeginInvoke(new Action(Close));}
 async void SaveSnapshot(){
  if(data==null||busy)return;if(SoftAlert.Show("Сохранить локальный снимок путей, размеров и дат файлов? Содержимое файлов не сохраняется. Снимок будет храниться на этом ПК.","История",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  BeginPro("Запись снимка…");try{var path=await Task.Run(()=>HistoryStore.Write(data,cts.Token));status.Text="Снимок сохранён: "+path;SoftAlert.Show(path,"История");}catch(OperationCanceledException){status.Text="Отменено.";}catch(Exception x){SoftAlert.Show(x.Message);}finally{EndPro();}
 }
 async void CompareSnapshot(){
  if(data==null||busy)return;string path;
  using(var d=new OpenFileDialog{Filter="Снимок MoOLVa (*.mda)|*.mda",InitialDirectory=ProConfig.History}){if(d.ShowDialog()!=DialogResult.OK)return;path=d.FileName;}
  BeginPro("Сравнение снимков…");try{
   int count=0;DateTime date=DateTime.UtcNow;bool partial=false;
   var changes=await Task.Run(()=>{var h=HistoryStore.Read(path,cts.Token);date=h.Date;partial=h.Partial||data.Partial;return HistoryStore.Compare(data,h,cts.Token,out count);});
   if(!closeWhenDone)using(var f=Dialog("Изменения с "+date.ToLocalTime().ToString("g"),960,580)){
    var g=ProGrid(new[]{"Изменение","Было","Стало","Путь"});foreach(var n in changes)g.Rows.Add(n.State,n.Old==0?"—":Theme.Size(n.Old),n.Now==0?"—":Theme.Size(n.Now),n.Path);
    var top=new TextBox{Dock=DockStyle.Top,Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,Height=64,BackColor=Theme.Back,ForeColor=Theme.Text,Text="Изменений: "+count.ToString("N0")+" (показано до 10 000)."+(partial?"\r\nСнимки неполные: отсутствие файла не доказывает его удаление.":"")};
    f.Controls.Add(g);f.Controls.Add(top);f.ShowDialog(this);
   }status.Text="Сравнение завершено: "+count.ToString("N0");
  }catch(OperationCanceledException){status.Text="Отменено.";}catch(Exception x){SoftAlert.Show(x.Message);}finally{EndPro();}
 }
 List<Entry> AIPackages(){
  var seen=new HashSet<Entry>();foreach(var n in data.Files){if(n.Removed||n.Category!="ИИ и модели")continue;for(var p=n.Parent;p!=null;p=p.Parent){if(ProRules.PackageKind(p.Path)!=""){seen.Add(p);break;}}}
  return seen.OrderByDescending(n=>n.Bytes).ToList();
 }
 void ShowAI(){
  if(data==null||busy)return;var packages=AIPackages();
  using(var f=Dialog("AI Cleaner — известные хранилища",1050,610)){
   var g=ProGrid(new[]{"Хранилище","Размер","Файлов","Папка"});foreach(var n in packages)g.Rows.Add(ProRules.PackageKind(n.Path),Theme.Size(n.Bytes),n.Files,n.Path);
   var info=new TextBox{Dock=DockStyle.Top,Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,Height=84,BackColor=Theme.Back,ForeColor=Theme.Text,Text="Модели в текущем источнике: "+data.Files.Count(n=>!n.Removed&&n.Category=="ИИ и модели").ToString("N0")+"; "+Theme.Size(data.Files.Where(n=>!n.Removed&&n.Category=="ИИ и модели").Sum(n=>n.Bytes))+"\r\nПакеты: только стандартные хранилища текущего пользователя. Веса вне них доступны в фильтре «Модели ИИ».\r\nПакет с неполным сканированием или ссылками нельзя удалить."};
   var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=48,WrapContents=false,AutoScroll=true};var go=ButtonText("Проводник",100,false);var remove=ButtonText("Пакет в корзину",150,false);bar.Controls.Add(go);bar.Controls.Add(remove);
   go.Click+=(s,e)=>{if(g.CurrentCell!=null&&g.CurrentCell.RowIndex<packages.Count)OpenExplorer(packages[g.CurrentCell.RowIndex]);};
   remove.Click+=(s,e)=>{if(g.CurrentCell==null||g.CurrentCell.RowIndex>=packages.Count)return;var n=packages[g.CurrentCell.RowIndex];if(RecyclePackage(n)){f.Close();RefreshView();}};
   f.Controls.Add(g);f.Controls.Add(info);f.Controls.Add(bar);f.ShowDialog(this);
  }
 }
 bool RecyclePackage(Entry n){SoftAlert.Show("Удаление целых установленных пакетов отключено в безопасном режиме.","Защита");return false;}
 void ManageDuplicate(){
  if(selected==null||!dupReady||!duplicates.Contains(selected))return;var group=duplicates.Where(n=>!n.Removed&&n.DuplicateGroup==selected.DuplicateGroup).ToList();if(group.Count<2)return;
  using(var f=Dialog("Дубликаты — выберите сохраняемую копию",950,480)){
   var g=ProGrid(new[]{"Размер","Дата","Путь"});foreach(var n in group)g.Rows.Add(Theme.Size(n.Bytes),n.Modified.ToLocalTime().ToString("g"),n.Path);
   var info=new TextBox{Dock=DockStyle.Top,Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,Height=64,BackColor=Theme.Back,ForeColor=Theme.Text,Text="Выберите строку, которую оставить. Остальные копии будут предложены к перемещению в корзину.\r\nНи одна копия автоматически не выбрана для удаления. Hard links могут не дать экономии."};
   var b=ButtonText("Оставить выбранную, убрать остальные",300,false);b.Dock=DockStyle.Bottom;b.Click+=(s,e)=>{
    if(g.CurrentCell==null)return;var keep=group[g.CurrentCell.RowIndex];var remove=group.Where(n=>n!=keep).ToList();
    try{Safety.CheckAncestors(keep.Path);var infoKeep=new FileInfo(keep.Path);if(!infoKeep.Exists||infoKeep.Length!=keep.Bytes||infoKeep.LastWriteTimeUtc!=keep.Modified)throw new IOException("Сохраняемая копия изменилась.");foreach(var n in remove)Safety.ValidateFile(n);
     if(SoftAlert.Show("Оставить:\n"+keep.Path+"\n\nВ корзину остальные "+remove.Count+" копий?\n"+Theme.Size(remove.Sum(n=>n.Bytes))+" (логический объём). Если Windows предлагает удалить без корзины, отмените.","Проверка",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     foreach(var n in remove){if(!File.Exists(keep.Path))throw new IOException("Сохраняемый файл исчез.");Safety.ValidateFile(n);Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(n.Path,UIOption.AllDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);if(File.Exists(n.Path))throw new IOException("Файл остался на месте.");MarkRemoved(n);}
     status.Text="Копии перемещены из исходных папок.";
    }catch(Exception x){SoftAlert.Show(x.Message,"Дубликаты");}
    finally{duplicates.Clear();dupReady=false;f.Close();mode.SelectedIndex=0;map.Set(folder);RefreshView();}
   };f.Controls.Add(g);f.Controls.Add(info);f.Controls.Add(b);f.ShowDialog(this);
  }
 }
 void MarkRemoved(Entry n){if(n.Removed)return;n.Removed=true;marked.Remove(n);for(var p=n.Parent;p!=null;p=p.Parent){p.Bytes-=n.Bytes;p.Files--;p.Children.Sort((a,b)=>(b.Removed?0:b.Bytes).CompareTo(a.Removed?0:a.Bytes));}}
 async void Diagnostics(){
  if(busy)return;BeginPro("Получение сведений о дисках…");try{
   var report=await Task.Run(()=>DiskDiagnostic.Read(cts.Token));
   if(!closeWhenDone)using(var f=Dialog("Диагностика накопителей",850,610)){var t=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Both,WordWrap=true,BackColor=Theme.Panel,ForeColor=Theme.Text,Font=Font,Text=report};f.Controls.Add(t);f.ShowDialog(this);}
   status.Text="Диагностика завершена.";
  }catch(OperationCanceledException){status.Text="Отменено.";}catch(Exception x){SoftAlert.Show(x.Message);}finally{EndPro();}
 }
 void Settings(){
  if(busy)return;using(var f=Dialog("Оформление",480,300)){
   var p=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12),AutoScroll=true};
   p.Controls.Add(LabelText("Тема",10,Theme.Text,FontStyle.Bold));var themes=Combo(210);themes.Items.AddRange(new[]{"Night Drive • Зима 2027","Тёмная","Светлая"});themes.SelectedIndex=ProConfig.Winter?0:ProConfig.Light?2:1;p.Controls.Add(themes);
   p.Controls.Add(LabelText("Размер шрифта",10,Theme.Text,FontStyle.Bold));var size=Combo(110);size.Items.AddRange(new object[]{9,10,11,12,13});size.SelectedIndex=ProConfig.FontSize-9;p.Controls.Add(size);var save=ButtonText("Сохранить настройки",180,true);p.Controls.Add(save);
   save.Click+=(s,e)=>{try{ProConfig.Save(themes.SelectedIndex,(int)size.SelectedItem);SoftAlert.Show("Настройки сохранены. Перезапустите приложение, чтобы применить.","Настройки");f.Close();}catch(Exception x){SoftAlert.Show(x.Message);}};f.Controls.Add(p);f.ShowDialog(this);
  }
 }
}
static class DiskDiagnostic {
 static string V(ManagementBaseObject o,string key){try{var x=o[key];if(x==null)return "н/д";var arr=x as Array;return arr!=null?String.Join(", ",arr.Cast<object>().Select(y=>y.ToString())):x.ToString();}catch{return "н/д";}}
 static void Query(StringBuilder b,string scope,string query,string[] keys,CancellationToken t){try{
  using(var s=new ManagementObjectSearcher(scope,query)){s.Options.Timeout=TimeSpan.FromSeconds(10);using(var list=s.Get()){foreach(ManagementObject o in list){t.ThrowIfCancellationRequested();using(o){foreach(string k in keys)b.AppendLine(k+": "+V(o,k));b.AppendLine();}}}}
 }catch(OperationCanceledException){throw;}catch(Exception x){b.AppendLine("Недоступно: "+x.Message+"\r\n");}}
 public static string Read(CancellationToken t){
  var b=new StringBuilder("ДИАГНОСТИКА (только чтение)\r\n\r\n");foreach(var d in DriveInfo.GetDrives()){t.ThrowIfCancellationRequested();try{if(d.IsReady)b.AppendLine(d.Name+" "+d.DriveFormat+" | "+Theme.Size(d.AvailableFreeSpace)+" свободно / "+Theme.Size(d.TotalSize));}catch{}}
  b.AppendLine("\r\nФИЗИЧЕСКИЕ ДИСКИ — WMI");Query(b,@"root\cimv2","SELECT * FROM Win32_DiskDrive",new[]{"Model","InterfaceType","Size","Status"},t);
  b.AppendLine("STORAGE — HealthStatus: 0 Healthy, 1 Warning, 2 Unhealthy (если провайдер возвращает значение)");
  Query(b,@"root\Microsoft\Windows\Storage","SELECT * FROM MSFT_PhysicalDisk",new[]{"DeviceId","FriendlyName","MediaType","HealthStatus","OperationalStatus","Size"},t);
  b.AppendLine("СЧЁТЧИКИ НАДЁЖНОСТИ — температура °C, Wear (если поддерживается)");Query(b,@"root\Microsoft\Windows\Storage","SELECT * FROM MSFT_StorageReliabilityCounter",new[]{"DeviceId","Temperature","TemperatureMax","Wear","PowerOnHours","ReadErrorsTotal","WriteErrorsTotal"},t);
  b.AppendLine("Отсутствующее значение не означает исправность. Данные WMI/Storage зависят от драйвера, прав и контроллера; это не полный SMART-тест.");return b.ToString();
 }
}
}
