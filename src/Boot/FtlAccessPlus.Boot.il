// FtlAccess Plus bootstrap: <game>\FtlAccessPlus\FtlAccessPlus.Boot.dll
//
// The native WINMM.dll proxy next to FTLGame.exe starts one thread at process
// start. That thread loads this assembly with LoadLibraryW and calls its
// "Start" export (void WINAPI Start(void)). `.export` turns the static method
// below into a real unmanaged stdcall export.
//
// Start loads <this folder>\FtlAccessPlus.dll and calls
// FtlAccessPlus.Entry.Start(string bootPath), which returns at once and does
// its waiting on a background thread. Nothing here runs on the game's thread.
//
// Build: ilasm /dll /x86 /output=FtlAccessPlus.Boot.dll FtlAccessPlus.Boot.il
//        (the 32-bit ilasm in C:\Windows\Microsoft.NET\Framework\v4.0.30319)

.assembly extern mscorlib
{
  .publickeytoken = (B7 7A 5C 56 19 34 E0 89)
  .ver 4:0:0:0
}
.assembly FtlAccessPlus.Boot
{
  .ver 1:0:0:0
}
.module FtlAccessPlus.Boot.dll

.imagebase 0x6F400000
.subsystem 0x0003
.corflags 0x00000002   // 32BITREQUIRED

.data VT_01 = int32(0)
.vtfixup [1] int32 fromunmanaged at VT_01

.class public abstract auto ansi sealed FtlAccessPlusBoot.Boot
       extends [mscorlib]System.Object
{
  .field private static int32 s_started

  .method public static void modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall) Start() cil managed
  {
    .vtentry 1 : 1
    .export [1] as Start
    .maxstack 8
    .locals init (string V_0, string V_1)

    ldsflda    int32 FtlAccessPlusBoot.Boot::s_started
    ldc.i4.1
    ldc.i4.0
    call       int32 [mscorlib]System.Threading.Interlocked::CompareExchange(int32&, int32, int32)
    brfalse.s  Go
    ret
  Go:
    .try
    {
      // <game>\FtlAccessPlus\FtlAccessPlus.Boot.dll -> <game>\FtlAccessPlus\FtlAccessPlus.dll
      ldtoken    FtlAccessPlusBoot.Boot
      call       class [mscorlib]System.Type [mscorlib]System.Type::GetTypeFromHandle(valuetype [mscorlib]System.RuntimeTypeHandle)
      callvirt   instance class [mscorlib]System.Reflection.Assembly [mscorlib]System.Type::get_Assembly()
      callvirt   instance string [mscorlib]System.Reflection.Assembly::get_Location()
      stloc.1
      ldloc.1
      call       string [mscorlib]System.IO.Path::GetDirectoryName(string)
      ldstr      "FtlAccessPlus.dll"
      call       string [mscorlib]System.IO.Path::Combine(string, string)
      // UnsafeLoadFrom: a file unpacked from a downloaded zip carries the
      // internet zone mark, and LoadFrom refuses it (0x80131515).
      call       class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::UnsafeLoadFrom(string)
      ldstr      "FtlAccessPlus.Entry"
      ldc.i4.1
      callvirt   instance class [mscorlib]System.Type [mscorlib]System.Reflection.Assembly::GetType(string, bool)
      ldstr      "Start"
      callvirt   instance class [mscorlib]System.Reflection.MethodInfo [mscorlib]System.Type::GetMethod(string)
      ldnull
      ldc.i4.1
      newarr     [mscorlib]System.Object
      dup
      ldc.i4.0
      ldloc.1
      stelem.ref
      callvirt   instance object [mscorlib]System.Reflection.MethodBase::Invoke(object, object[])
      pop
      leave.s    Done
    }
    catch [mscorlib]System.Object
    {
      // Never let an exception escape into the game. If the add-on itself
      // failed to load, this file is the only trace.
      callvirt   instance string [mscorlib]System.Object::ToString()
      stloc.0
      .try
      {
        ldloc.1
        call       string [mscorlib]System.IO.Path::GetDirectoryName(string)
        ldstr      "FtlAccessPlus-boot-error.txt"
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
    ret
  }
}
