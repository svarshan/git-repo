using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
namespace MoOLVa {
static class ModelPolicy {
 static readonly HashSet<string> Ext=new HashSet<string>(new[]{".gguf",".ggml",".safetensors",".pt",".ckpt",".onnx",".pth"},StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> Places=new HashSet<string>(new[]{"models","model","blobs","checkpoints","weights","loras","vae","voices","embeddings","diffusion_models","unet","clip","controlnet"},StringComparer.OrdinalIgnoreCase);
 static readonly Regex Hash=new Regex(@"^(?:sha256[-:]?)?(?:[a-f0-9]{64}|[a-f0-9]{40})$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 public static bool Recognized(string path){
  try{
   if(String.IsNullOrEmpty(Scan.Storage(path))||Safety.ProtectedPath(path,true))return false;
   var e=Path.GetExtension(path);var name=Path.GetFileName(path);
   var dirs=Path.GetDirectoryName(path).Split('\\');
   bool modelDir=dirs.Any(x=>Places.Contains(x));
   if(Ext.Contains(e))return modelDir||dirs.Any(x=>x.StartsWith("models--",StringComparison.OrdinalIgnoreCase));
   if(e.Equals(".bin",StringComparison.OrdinalIgnoreCase))return modelDir||(Scan.Storage(path)=="OpenClaw"&&name.StartsWith("voices-",StringComparison.OrdinalIgnoreCase));
   return dirs.Any(x=>x.Equals("blobs",StringComparison.OrdinalIgnoreCase))&&Hash.IsMatch(name);
  }catch{return false;}
 }
 public static bool Eligible(string path,FileAttributes attr,long size){
  return size>0&&(attr&(FileAttributes.Directory|FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReadOnly|FileAttributes.ReparsePoint|FileAttributes.Offline))==0&&Recognized(path);
 }
 public static bool Shared(string path)=>path.Split('\\').Any(s=>s.Equals("blobs",StringComparison.OrdinalIgnoreCase)||s.StartsWith("models--",StringComparison.OrdinalIgnoreCase));
 public static void CheckOwner(Entry n){
  string owner=Scan.Storage(n.Path).ToLowerInvariant();
  string[] names;
  switch(owner){
   case "lm studio":names=new[]{"lmstudio","lm studio","lms","llmster"};break;
   case "ollama":names=new[]{"ollama"};break;
   case "msty":names=new[]{"msty","ollama"};break;
   case "openclaw":names=new[]{"openclaw","inkling"};break;
   case "comfyui":names=new[]{"comfy"};break;
   case "hugging face":case "общее хранилище моделей":names=new[]{"ollama","openclaw","lmstudio","lm studio","llmster","llama","comfy","msty","kobold","text-generation"};break;
   case "stable-diffusion":names=new[]{"stable-diffusion"};break;
   case "llama.cpp":names=new[]{"llama","llama-server"};break;
   case "":names=new[]{"ollama","openclaw","lmstudio","lm studio","llmster","llama","comfy","msty","kobold","text-generation"};break;
   default:names=new[]{owner};break;
  }
  foreach(var proc in Process.GetProcesses())using(proc){
   string name;try{name=proc.ProcessName.ToLowerInvariant();}catch{continue;}
   if(names.Any(k=>k=="lms"?name==k:name.Contains(k)))throw new IOException("Обнаружен процесс "+name+". Закройте соответствующую ИИ-среду штатно и повторите проверку.");
  }
 }
 public static void CheckExclusive(Entry n){
  try{using(var guard=new FileStream(n.Path,FileMode.Open,FileAccess.Read,FileShare.None)){}}
  catch(UnauthorizedAccessException){throw new IOException("Нет прав на проверку файла. Права доступа не изменены.");}
  catch(IOException x){throw new IOException("Файл занят, исчез или недоступен. "+x.Message,x);}
 }
}
}
