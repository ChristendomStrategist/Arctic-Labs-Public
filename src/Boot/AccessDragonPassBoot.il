// Access Dragon Pass bootstrap.
//
// King of Dragon Pass is a native Marmalade SDK game. At startup its loader
// LoadLibrary()s every DLL in <game>\extensions and, when the DLL exports
// `_IwMain`, calls it as `int __cdecl _IwMain(void* ctx)`. This assembly is
// that DLL: `.export` turns the static method below into a real unmanaged
// export, so the loader's call starts the CLR and lands here.
//
// The loader then looks for `RegisterExt`, and FreeLibrary()s any extension
// that lacks it. AccessDragonPass.Core pins this module before that happens.
//
// All this does is load <game>\AccessDragonPass\AccessDragonPass.Core.dll and call
// AccessDragonPass.Entry.Start(). Everything else lives in C#.
//
// Build: ilasm /dll /output=AccessDragonPassBoot.dll AccessDragonPassBoot.il
//        (the 32-bit ilasm in C:\Windows\Microsoft.NET\Framework\v4.0.30319)

.assembly extern mscorlib
{
  .publickeytoken = (B7 7A 5C 56 19 34 E0 89)
  .ver 4:0:0:0
}
.assembly AccessDragonPassBoot
{
  .ver 1:0:0:0
}
.module AccessDragonPassBoot.dll

.imagebase 0x6A000000   // out of the way of the exe (0x400000) and the s86 (0x10000000)
.subsystem 0x0003
.corflags 0x00000002    // 32BITREQUIRED: the game is a 32-bit process

.data VT_01 = int32(0)
.vtfixup [1] int32 fromunmanaged at VT_01

.class public abstract auto ansi sealed AccessDragonPassBoot.Boot
       extends [mscorlib]System.Object
{
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvCdecl)
          _IwMain(native int ctx) cil managed
  {
    .vtentry 1 : 1
    .export [1] as _IwMain
    .maxstack 4
    .locals init (string V_0)

    .try
    {
      // <game>\extensions\AccessDragonPassBoot.dll -> <game>\AccessDragonPass\AccessDragonPass.Core.dll
      ldtoken    AccessDragonPassBoot.Boot
      call       class [mscorlib]System.Type [mscorlib]System.Type::GetTypeFromHandle(valuetype [mscorlib]System.RuntimeTypeHandle)
      callvirt   instance class [mscorlib]System.Reflection.Assembly [mscorlib]System.Type::get_Assembly()
      callvirt   instance string [mscorlib]System.Reflection.Assembly::get_Location()
      call       string [mscorlib]System.IO.Path::GetDirectoryName(string)
      call       string [mscorlib]System.IO.Path::GetDirectoryName(string)
      ldstr      "AccessDragonPass\\AccessDragonPass.Core.dll"
      call       string [mscorlib]System.IO.Path::Combine(string, string)
      call       class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::LoadFrom(string)
      ldstr      "AccessDragonPass.Entry"
      ldc.i4.1
      callvirt   instance class [mscorlib]System.Type [mscorlib]System.Reflection.Assembly::GetType(string, bool)
      ldstr      "Start"
      callvirt   instance class [mscorlib]System.Reflection.MethodInfo [mscorlib]System.Type::GetMethod(string)
      ldnull
      ldnull
      callvirt   instance object [mscorlib]System.Reflection.MethodBase::Invoke(object, object[])
      pop
      leave.s    Done
    }
    catch [mscorlib]System.Object
    {
      // Never let an exception escape into the native loader. Core has its
      // own log, but if Core itself failed to load, this file is all there is.
      callvirt   instance string [mscorlib]System.Object::ToString()
      stloc.0
      .try
      {
        call       class [mscorlib]System.AppDomain [mscorlib]System.AppDomain::get_CurrentDomain()
        callvirt   instance string [mscorlib]System.AppDomain::get_BaseDirectory()
        ldstr      "AccessDragonPass-boot-error.txt"
        call       string [mscorlib]System.IO.Path::Combine(string, string)
        ldloc.0
        call       void [mscorlib]System.IO.File::WriteAllText(string, string)
        leave.s    Logged
      }
      catch [mscorlib]System.Object
      {
        pop
        leave.s    Logged
      }
    Logged:
      leave.s    Done
    }
  Done:
    ldc.i4.0
    ret
  }
}
