using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Reflection;
using DISPPARAMS = System.Runtime.InteropServices.ComTypes.DISPPARAMS;
using EXCEPINFO = System.Runtime.InteropServices.ComTypes.EXCEPINFO;
using TYPEATTR = System.Runtime.InteropServices.ComTypes.TYPEATTR;
using ITypeInfo = System.Runtime.InteropServices.ComTypes.ITypeInfo;
using ITypeLib = System.Runtime.InteropServices.ComTypes.ITypeLib;
namespace Genesis {
 internal static class ComDesign {
  [ComImport, Guid("00020400-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface DispatchInfo {
   [PreserveSig] int GetTypeInfoCount(out uint count);
   [PreserveSig] int GetTypeInfo(uint index,uint lcid,out ITypeInfo info);
  }
  static readonly System.Collections.Generic.Dictionary<string,Guid> InterfaceIds=new System.Collections.Generic.Dictionary<string,Guid>(StringComparer.OrdinalIgnoreCase);
  static readonly System.Collections.Generic.Dictionary<string,int> MemberIds=new System.Collections.Generic.Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  internal static object GetParameters(object doc) => Get(doc,"IDocumentDesign","Parameters");
  internal static object Get(object doc,string interfaceName,string member,ushort flags=2,double? put=null) {
   Guid iid;
   if(!InterfaceIds.TryGetValue(interfaceName,out iid)) {
   var dispatch=(DispatchInfo)doc;
   ITypeInfo info; Marshal.ThrowExceptionForHR(dispatch.GetTypeInfo(0,0,out info));
   ITypeLib lib; int index; info.GetContainingTypeLib(out lib,out index);
   ITypeInfo design=null; iid=Guid.Empty;
   for(int i=0;i<lib.GetTypeInfoCount();i++){
    string name, description, help; int context;
    lib.GetDocumentation(i,out name,out description,out context,out help);
    if(!string.Equals(name,interfaceName,StringComparison.OrdinalIgnoreCase))continue;
    lib.GetTypeInfo(i,out design); IntPtr attr; design.GetTypeAttr(out attr);
    try {iid=((TYPEATTR)Marshal.PtrToStructure(attr,typeof(TYPEATTR))).guid;} finally {design.ReleaseTypeAttr(attr);}
    break;
   }
   if(design==null)throw new InvalidOperationException(interfaceName+" absent de la bibliothèque COM.");
   InterfaceIds[interfaceName]=iid;
   }
   IntPtr unknown=Marshal.GetIUnknownForObject(doc), ptr=IntPtr.Zero;
   try {
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown,ref iid,out ptr));
    int[] ids=new int[1]; string key=iid.ToString()+":"+member;
    if(!MemberIds.TryGetValue(key,out ids[0])) {
    var names=(GetDispatchNames)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(ptr),5*IntPtr.Size),typeof(GetDispatchNames));
    Guid empty=Guid.Empty;
    int lookup=names(ptr,ref empty,new[]{member},1,0,ids);
    if(lookup<0)throw new COMException(interfaceName+"."+member+" GetIDsOfNames, IID="+iid,lookup);
    MemberIds[key]=ids[0];
    }
    // Invoke on the specific interface pointer rather than the default RCW dispatch.
    var table=Marshal.ReadIntPtr(ptr);
    var invoke=(InvokeDispatch)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table,6*IntPtr.Size),typeof(InvokeDispatch));
    var args=new DISPPARAMS(); var result=new EXCEPINFO(); uint argError=0; Guid nil=Guid.Empty;
    IntPtr variant=Marshal.AllocCoTaskMem(32);
    for(int j=0;j<32;j++)Marshal.WriteByte(variant,j,0);
   IntPtr input=IntPtr.Zero,named=IntPtr.Zero;
   try {
     if(put.HasValue){input=Marshal.AllocCoTaskMem(32);for(int j=0;j<32;j++)Marshal.WriteByte(input,j,0);Marshal.GetNativeVariantForObject(put.Value,input);named=Marshal.AllocCoTaskMem(4);Marshal.WriteInt32(named,-3);args.rgvarg=input;args.rgdispidNamedArgs=named;args.cArgs=1;args.cNamedArgs=1;}
     for(int j=0;j<32;j++)Marshal.WriteByte(variant,j,0);
     int hr=invoke(ptr,ids[0],ref nil,0,flags,ref args,variant,ref result,out argError);
     if(hr<0)throw new COMException(interfaceName+"."+member+": "+result.bstrDescription,hr);
     if(put.HasValue)return null;
     var value=Marshal.GetObjectForNativeVariant(variant);
     if(value==null)throw new InvalidOperationException(interfaceName+"."+member+" : résultat null.");
     return value;
    }finally{if(input!=IntPtr.Zero){VariantClear(input);Marshal.FreeCoTaskMem(input);}if(named!=IntPtr.Zero)Marshal.FreeCoTaskMem(named);VariantClear(variant);Marshal.FreeCoTaskMem(variant);}
   }finally{if(ptr!=IntPtr.Zero)Marshal.Release(ptr);Marshal.Release(unknown);}
  }
  internal static object Ask(object asks,string member,out object picked) {
   picked=null;
   IntPtr dispatch=IntPtr.Zero,slot=IntPtr.Zero,arg=IntPtr.Zero,result=IntPtr.Zero;
   try {
    dispatch=Marshal.GetIDispatchForObject(asks);
    IntPtr table=Marshal.ReadIntPtr(dispatch);
    var names=(GetDispatchNames)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table,5*IntPtr.Size),typeof(GetDispatchNames));
    var invoke=(InvokeDispatch)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table,6*IntPtr.Size),typeof(InvokeDispatch));
    Guid nil=Guid.Empty;int[] ids=new int[1];
    Marshal.ThrowExceptionForHR(names(dispatch,ref nil,new[]{member},1,0,ids));
    slot=Marshal.AllocCoTaskMem(IntPtr.Size);Marshal.WriteIntPtr(slot,IntPtr.Zero);
    arg=Marshal.AllocCoTaskMem(32);for(int i=0;i<32;i++)Marshal.WriteByte(arg,i,0);
    // VT_DISPATCH | VT_BYREF: output interface pointer, not VARIANT*.
    Marshal.WriteInt16(arg,0,unchecked((short)0x4009));Marshal.WriteIntPtr(arg,8,slot);
    result=Marshal.AllocCoTaskMem(32);for(int i=0;i<32;i++)Marshal.WriteByte(result,i,0);
    var args=new DISPPARAMS{rgvarg=arg,cArgs=1};
    var error=new EXCEPINFO();uint badArg;
    int hr=invoke(dispatch,ids[0],ref nil,0,1,ref args,result,ref error,out badArg);
    if(hr<0)throw new COMException(member+" : "+error.bstrDescription+" (argument "+badArg+")",hr);
    var answer=Marshal.GetObjectForNativeVariant(result);
    IntPtr selected=Marshal.ReadIntPtr(slot);
    if(selected!=IntPtr.Zero)picked=Marshal.GetObjectForIUnknown(selected);
    return answer;
   }finally{
    if(result!=IntPtr.Zero){VariantClear(result);Marshal.FreeCoTaskMem(result);}
    if(arg!=IntPtr.Zero)Marshal.FreeCoTaskMem(arg);
    if(slot!=IntPtr.Zero){IntPtr selected=Marshal.ReadIntPtr(slot);if(selected!=IntPtr.Zero)Marshal.Release(selected);Marshal.FreeCoTaskMem(slot);}
    if(dispatch!=IntPtr.Zero)Marshal.Release(dispatch);
   }
  }
  [UnmanagedFunctionPointer(CallingConvention.StdCall)]
  delegate int GetDispatchNames(IntPtr self,ref Guid iid,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr,SizeParamIndex=3)] string[] names,uint count,uint lcid,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=3)] int[] ids);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)]
  delegate int InvokeDispatch(IntPtr self,int dispid,ref Guid iid,uint lcid,ushort flags,ref DISPPARAMS args,IntPtr result,ref EXCEPINFO ex,out uint argError);
  [DllImport("oleaut32.dll")] static extern int VariantClear(IntPtr variant);
 }
}