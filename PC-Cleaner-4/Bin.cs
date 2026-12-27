using System;
using System.IO;
using System.Runtime.InteropServices;
namespace MoOLVa {
[ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IOps{
 void Advise();void Unadvise();void SetOperationFlags(uint flags);void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow(IntPtr hwnd);
 void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();void MoveItem();void MoveItems();void CopyItem();void CopyItems();
 void DeleteItem(IntPtr item,[MarshalAs(UnmanagedType.Interface)] ISink sink);void DeleteItems();void NewItem();void PerformOperations();void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
}
[ComVisible(true),Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISink{
 void StartOperations();void FinishOperations(int hr);
 void PreRenameItem(uint flags,IntPtr item,IntPtr name);void PostRenameItem(uint flags,IntPtr item,IntPtr name,int hr,IntPtr created);
 void PreMoveItem(uint flags,IntPtr item,IntPtr dest,IntPtr name);void PostMoveItem(uint flags,IntPtr item,IntPtr dest,IntPtr name,int hr,IntPtr created);
 void PreCopyItem(uint flags,IntPtr item,IntPtr dest,IntPtr name);void PostCopyItem(uint flags,IntPtr item,IntPtr dest,IntPtr name,int hr,IntPtr created);
 [PreserveSig]int PreDeleteItem(uint flags,IntPtr item);
 void PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr created);
 void PreNewItem(uint flags,IntPtr dest,IntPtr name);void PostNewItem(uint flags,IntPtr dest,IntPtr name,IntPtr template,uint attrs,int hr,IntPtr created);
 void UpdateProgress(uint total,uint done);void ResetTimer();void PauseTimer();void ResumeTimer();
}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public class Bin:ISink{
 internal Entry Candidate;public bool Done;
 public void StartOperations(){}public void FinishOperations(int hr){}
 public void PreRenameItem(uint a,IntPtr b,IntPtr c){}public void PostRenameItem(uint a,IntPtr b,IntPtr c,int d,IntPtr e){}
 public void PreMoveItem(uint a,IntPtr b,IntPtr c,IntPtr d){}public void PostMoveItem(uint a,IntPtr b,IntPtr c,IntPtr d,int e,IntPtr f){}
 public void PreCopyItem(uint a,IntPtr b,IntPtr c,IntPtr d){}public void PostCopyItem(uint a,IntPtr b,IntPtr c,IntPtr d,int e,IntPtr f){}
 public int PreDeleteItem(uint flags,IntPtr item){
  try{if((flags&0x80)!=0){Safety.ValidateFile(Candidate);Quarantine.CheckActive(Candidate);return 0;}}catch{}
  return unchecked((int)0x80004004);
 }
 public void PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr created){Done=hr>=0&&created!=IntPtr.Zero;}
 public void PreNewItem(uint a,IntPtr b,IntPtr c){}public void PostNewItem(uint a,IntPtr b,IntPtr c,IntPtr d,uint e,int f,IntPtr g){}
 public void UpdateProgress(uint a,uint b){}public void ResetTimer(){}public void PauseTimer(){}public void ResumeTimer(){}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]static extern void SHCreateItemFromParsingName(string path,IntPtr binding,ref Guid iid,out IntPtr item);
 internal static void Send(Entry file,IntPtr hwnd){
  Safety.ValidateFile(file);Quarantine.CheckActive(file);
  using(var guard=File.Open(file.Path,FileMode.Open,FileAccess.Read,FileShare.None)){}
  var ops=(IOps)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09")));
  var id=new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");IntPtr item=IntPtr.Zero;
  try{
   SHCreateItemFromParsingName(file.Path,IntPtr.Zero,ref id,out item);
   ops.SetOwnerWindow(hwnd);ops.SetOperationFlags(0x80000|0x40);
   var sink=new Bin{Candidate=file};ops.DeleteItem(item,sink);ops.PerformOperations();bool aborted;ops.GetAnyOperationsAborted(out aborted);
   if(aborted||!sink.Done||File.Exists(file.Path))throw new IOException("Помещение в корзину не подтверждено. Проверьте исходную папку и корзину.");
  }finally{if(item!=IntPtr.Zero)Marshal.Release(item);Marshal.FinalReleaseComObject(ops);}
 }
}
}