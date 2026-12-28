// Trivia TVI bootstrap, shipped as XINPUT1_3.dll.
//
// AreYouSmarterThanA5thGrader is an Unreal Engine 4.27 game with no mod loader. Its
// exe imports exactly two functions from XINPUT1_3.dll, by ordinal: #2
// XInputGetState and #3 XInputSetState. XINPUT1_3 is not a KnownDLL, so a file
// of that name next to FifthGrader-Win64-Shipping.exe is loaded instead of the system
// one. This assembly is that file: `.export` turns the static methods below into
// real unmanaged exports with the same ordinals.
//
// UE4 polls XInputGetState on the game's first frame. That call starts the CLR
// and lands in GetState(), which loads
//   <exe dir>\TriviaTVI\TriviaTVI.dll
// and calls TriviaTVI.Entry.Start(). Start() repoints the exe's import
// slots at the real system XInput, so every later call bypasses this DLL, and
// starts the mod on its own thread. Everything else lives in C#.
//
// Every export also forwards its own call to the system xinput1_4.dll, so the
// game's controllers keep working even if the mod itself fails to load.
//
// Build: ilasm /dll /x64 /pe64 /output=XINPUT1_3.dll XInputBoot.il
//        (the 64-bit ilasm in C:\Windows\Microsoft.NET\Framework64\v4.0.30319)

.assembly extern mscorlib
{
  .publickeytoken = (B7 7A 5C 56 19 34 E0 89)
  .ver 4:0:0:0
}
.assembly XINPUT1_3
{
  .ver 1:0:0:0
}
.module XINPUT1_3.dll

.imagebase 0x7FF0A0000000
.subsystem 0x0003
.corflags 0x00000000

.data VT_01 = int64(0)
.data VT_02 = int64(0)
.data VT_03 = int64(0)
.data VT_04 = int64(0)
.data VT_05 = int64(0)
.data VT_06 = int64(0)
.data VT_07 = int64(0)
.vtfixup [1] int64 fromunmanaged at VT_01
.vtfixup [1] int64 fromunmanaged at VT_02
.vtfixup [1] int64 fromunmanaged at VT_03
.vtfixup [1] int64 fromunmanaged at VT_04
.vtfixup [1] int64 fromunmanaged at VT_05
.vtfixup [1] int64 fromunmanaged at VT_06
.vtfixup [1] int64 fromunmanaged at VT_07

.class public abstract auto ansi sealed TriviaTVIBoot.Boot
       extends [mscorlib]System.Object
{
  .field private static int32 s_started

  // ---- forwarding targets in the system XInput ---------------------------

  .method private hidebysig static pinvokeimpl("xinput1_4.dll" as "XInputGetState" winapi)
          uint32 RealGetState(uint32 idx, native int pState) cil managed preservesig {}
  .method private hidebysig static pinvokeimpl("xinput1_4.dll" as "XInputSetState" winapi)
          uint32 RealSetState(uint32 idx, native int pVib) cil managed preservesig {}
  .method private hidebysig static pinvokeimpl("xinput1_4.dll" as "XInputGetCapabilities" winapi)
          uint32 RealGetCapabilities(uint32 idx, uint32 capFlags, native int pCaps) cil managed preservesig {}
  .method private hidebysig static pinvokeimpl("xinput1_4.dll" as "XInputEnable" winapi)
          void RealEnable(int32 enableFlag) cil managed preservesig {}
  .method private hidebysig static pinvokeimpl("xinput1_4.dll" as "XInputGetBatteryInformation" winapi)
          uint32 RealGetBatteryInformation(uint32 idx, uint8 devKind, native int pInfo) cil managed preservesig {}
  .method private hidebysig static pinvokeimpl("xinput1_4.dll" as "XInputGetKeystroke" winapi)
          uint32 RealGetKeystroke(uint32 idx, uint32 rsv, native int pKey) cil managed preservesig {}

  // ---- start the mod once -------------------------------------------------

  .method private hidebysig static void EnsureStarted() cil managed
  {
    .maxstack 8
    .locals init (string V_0, string V_1)

    ldsflda    int32 TriviaTVIBoot.Boot::s_started
    ldc.i4.1
    ldc.i4.0
    call       int32 [mscorlib]System.Threading.Interlocked::CompareExchange(int32&, int32, int32)
    brfalse.s  Go
    ret
  Go:
    .try
    {
      // <exe dir>\XINPUT1_3.dll -> <exe dir>\TriviaTVI\TriviaTVI.dll
      ldtoken    TriviaTVIBoot.Boot
      call       class [mscorlib]System.Type [mscorlib]System.Type::GetTypeFromHandle(valuetype [mscorlib]System.RuntimeTypeHandle)
      callvirt   instance class [mscorlib]System.Reflection.Assembly [mscorlib]System.Type::get_Assembly()
      callvirt   instance string [mscorlib]System.Reflection.Assembly::get_Location()
      stloc.1
      ldloc.1
      call       string [mscorlib]System.IO.Path::GetDirectoryName(string)
      ldstr      "TriviaTVI\\TriviaTVI.dll"
      call       string [mscorlib]System.IO.Path::Combine(string, string)
      call       class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::UnsafeLoadFrom(string)
      ldstr      "TriviaTVI.Entry"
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
      // Never let an exception escape into the game. The core has its own
      // log; if the core itself failed to load, this file is all there is.
      callvirt   instance string [mscorlib]System.Object::ToString()
      stloc.0
      .try
      {
        call       class [mscorlib]System.AppDomain [mscorlib]System.AppDomain::get_CurrentDomain()
        callvirt   instance string [mscorlib]System.AppDomain::get_BaseDirectory()
        ldstr      "TriviaTVI-boot-error.txt"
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

  // ---- exports --------------------------------------------------------------

  .method public static uint32 XInputGetState(uint32 idx, native int pState) cil managed
  {
    .vtentry 1 : 1
    .export [2] as XInputGetState
    .maxstack 2
    // Guarded here as well: a failure to even compile EnsureStarted must
    // not escape into the game.
    .try
    {
      call       void TriviaTVIBoot.Boot::EnsureStarted()
      leave.s    Forward
    }
    catch [mscorlib]System.Object
    {
      pop
      leave.s    Forward
    }
  Forward:
    ldarg.0
    ldarg.1
    call       uint32 TriviaTVIBoot.Boot::RealGetState(uint32, native int)
    ret
  }

  .method public static uint32 XInputSetState(uint32 idx, native int pVib) cil managed
  {
    .vtentry 2 : 1
    .export [3] as XInputSetState
    .maxstack 2
    // Guarded here as well: a failure to even compile EnsureStarted must
    // not escape into the game.
    .try
    {
      call       void TriviaTVIBoot.Boot::EnsureStarted()
      leave.s    Forward
    }
    catch [mscorlib]System.Object
    {
      pop
      leave.s    Forward
    }
  Forward:
    ldarg.0
    ldarg.1
    call       uint32 TriviaTVIBoot.Boot::RealSetState(uint32, native int)
    ret
  }

  .method public static uint32 XInputGetCapabilities(uint32 idx, uint32 capFlags, native int pCaps) cil managed
  {
    .vtentry 3 : 1
    .export [4] as XInputGetCapabilities
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call       uint32 TriviaTVIBoot.Boot::RealGetCapabilities(uint32, uint32, native int)
    ret
  }

  .method public static void XInputEnable(int32 enableFlag) cil managed
  {
    .vtentry 4 : 1
    .export [5] as XInputEnable
    .maxstack 1
    ldarg.0
    call       void TriviaTVIBoot.Boot::RealEnable(int32)
    ret
  }

  .method public static uint32 XInputGetDSoundAudioDeviceGuids(uint32 idx, native int pRender, native int pCapture) cil managed
  {
    .vtentry 5 : 1
    .export [6] as XInputGetDSoundAudioDeviceGuids
    .maxstack 1
    // Not in xinput1_4; 1167 = ERROR_DEVICE_NOT_CONNECTED.
    ldc.i4     1167
    ret
  }

  .method public static uint32 XInputGetBatteryInformation(uint32 idx, uint8 devKind, native int pInfo) cil managed
  {
    .vtentry 6 : 1
    .export [7] as XInputGetBatteryInformation
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call       uint32 TriviaTVIBoot.Boot::RealGetBatteryInformation(uint32, uint8, native int)
    ret
  }

  .method public static uint32 XInputGetKeystroke(uint32 idx, uint32 rsv, native int pKey) cil managed
  {
    .vtentry 7 : 1
    .export [8] as XInputGetKeystroke
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call       uint32 TriviaTVIBoot.Boot::RealGetKeystroke(uint32, uint32, native int)
    ret
  }
}
