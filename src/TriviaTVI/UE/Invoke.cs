using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TriviaTVI.UE
{
    /// <summary>A plain 3-float vector for UFunction arguments and results.</summary>
    internal struct Vec3
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator *(Vec3 a, float s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public float Length2D => (float)Math.Sqrt(X * X + Y * Y);
        public override string ToString() => $"({X:0}, {Y:0}, {Z:0})";
        public static unsafe Vec3 Read(IntPtr p) => new Vec3(*(float*)p, *(float*)((byte*)p + 4), *(float*)((byte*)p + 8));
        public unsafe void Write(IntPtr p) { *(float*)p = X; *(float*)((byte*)p + 4) = Y; *(float*)((byte*)p + 8) = Z; }
    }

    /// <summary>Pitch, Yaw, Roll in degrees (FRotator order).</summary>
    internal struct Rot3
    {
        public float Pitch, Yaw, Roll;
        public Rot3(float p, float y, float r) { Pitch = p; Yaw = y; Roll = r; }
        public static unsafe Rot3 Read(IntPtr p) => new Rot3(*(float*)p, *(float*)((byte*)p + 4), *(float*)((byte*)p + 8));
        public unsafe void Write(IntPtr p) { *(float*)p = Pitch; *(float*)((byte*)p + 4) = Yaw; *(float*)((byte*)p + 8) = Roll; }
    }

    /// <summary>Marks an argument as an FName (instead of an FString).</summary>
    internal readonly struct NameArg
    {
        public readonly string Value;
        public NameArg(string v) { Value = v; }
    }

    /// <summary>
    /// Calls UFunctions through UObject::ProcessEvent (vtable slot 68), marshaling
    /// arguments by the function's own parameter properties. Game thread only.
    ///
    /// Arguments map to parameters in order, skipping the return value. Results:
    /// the return value (if any) is returned; out parameters are written back into
    /// the args array (object[] is by reference) when the caller passes a slot.
    /// Engine-allocated strings/arrays in results are copied and freed.
    /// </summary>
    internal static unsafe class Invoke
    {
        public static object Call(UObj obj, string function, params object[] args)
        {
            if (obj.IsNull) throw new ArgumentException("Call on null object: " + function);
            var fn = Reflect.FindFunction(obj.Class, function);
            if (fn.IsNull) throw new MissingMethodException(obj.ClassName + "." + function);
            return Call(obj, fn, args);
        }

        public static object Call(UObj obj, UObj fn, params object[] args)
        {
            int size = Math.Max(fn.ParmsSize, 1);
            IntPtr buf = Marshal.AllocHGlobal(size + 16);
            var temps = new List<IntPtr>();
            try
            {
                byte* parms = (byte*)buf;
                for (int i = 0; i < size + 16; i++) parms[i] = 0;
                var ps = Reflect.Params(fn);
                int ai = 0;
                foreach (var p in ps)
                {
                    if (p.IsReturn) continue;
                    if (ai < args.Length && args[ai] != null)
                        WriteArg((IntPtr)(parms + p.Offset), p, args[ai], temps);
                    ai++;
                }

                ProcessEvent(obj.P, fn.P, buf);

                object ret = null;
                ai = 0;
                foreach (var p in ps)
                {
                    if (p.IsReturn) { ret = ReadResult((IntPtr)(parms + p.Offset), p); continue; }
                    if (p.IsOut && ai < args.Length)
                        args[ai] = ReadResult((IntPtr)(parms + p.Offset), p);
                    ai++;
                }
                return ret;
            }
            finally
            {
                foreach (var t in temps) Marshal.FreeHGlobal(t);
                Marshal.FreeHGlobal(buf);
            }
        }

        public static void ProcessEvent(IntPtr obj, IntPtr fn, IntPtr parms)
        {
            IntPtr* vt = *(IntPtr**)obj;
            ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void>)vt[Globals.ProcessEventVtableIndex])(obj, fn, parms);
        }

        private static void WriteArg(IntPtr at, PropInfo p, object v, List<IntPtr> temps)
        {
            switch (p.Type)
            {
                case "BoolProperty":
                    {
                        bool b = Convert.ToBoolean(v);
                        byte* bp = (byte*)at + p.BoolByteOffset;
                        if (b) *bp |= p.BoolFieldMask; else *bp &= (byte)~p.BoolFieldMask;
                        return;
                    }
                case "ByteProperty":
                case "EnumProperty":
                    if (v is string es && !p.Enum.IsNull) v = Reflect.EnumValue(p.Enum, es);
                    if (p.Type == "EnumProperty" && p.Inner != null) { WriteInteger(at, p.Inner, Convert.ToInt64(v)); return; }
                    *(byte*)at = Convert.ToByte(v);
                    return;
                case "Int8Property":
                case "Int16Property":
                case "UInt16Property":
                case "IntProperty":
                case "UInt32Property":
                case "Int64Property":
                case "UInt64Property":
                    WriteInteger(at, p, Convert.ToInt64(v));
                    return;
                case "FloatProperty": *(float*)at = Convert.ToSingle(v); return;
                case "DoubleProperty": *(double*)at = Convert.ToDouble(v); return;
                case "ObjectProperty":
                case "ClassProperty":
                case "InterfaceProperty":
                    *(IntPtr*)at = v is UObj o ? o.P : (IntPtr)v;
                    if (p.Type == "InterfaceProperty" && v is UObj io)
                        *(IntPtr*)((byte*)at + 8) = io.P; // FScriptInterface { Object; InterfacePointer }
                    return;
                case "StrProperty":
                    {
                        string s = v.ToString();
                        IntPtr data = Marshal.AllocHGlobal((s.Length + 1) * 2);
                        temps.Add(data);
                        char* c = (char*)data;
                        for (int i = 0; i < s.Length; i++) c[i] = s[i];
                        c[s.Length] = '\0';
                        *(IntPtr*)at = data;
                        *(int*)((byte*)at + 8) = s.Length + 1;
                        *(int*)((byte*)at + 12) = s.Length + 1;
                        return;
                    }
                case "NameProperty":
                    {
                        string s = v is NameArg na ? na.Value : v.ToString();
                        int id = Names.Find(s);
                        if (id < 0) id = MakeName(s);
                        *(int*)at = id;
                        *(int*)((byte*)at + 4) = 0;
                        return;
                    }
                case "TextProperty":
                    if (v is byte[] raw) { Marshal.Copy(raw, 0, at, Math.Min(raw.Length, p.ElementSize)); return; }
                    MakeText(v.ToString(), at);
                    return;
                case "StructProperty":
                    if (v is UObj none && none.IsNull) return; // "null": leave the struct zeroed (out params)
                    if (v is Vec3 vec) { vec.Write(at); return; }
                    if (v is Rot3 rot) { rot.Write(at); return; }
                    if (v is byte[] bytes) { Marshal.Copy(bytes, 0, at, Math.Min(bytes.Length, p.ElementSize)); return; }
                    if (v is IntPtr src) { Buffer.MemoryCopy((void*)src, (void*)at, p.ElementSize, p.ElementSize); return; }
                    throw new ArgumentException($"Cannot pass {v.GetType().Name} as struct {p.Struct.Name}");
                default:
                    throw new ArgumentException($"Cannot pass {v.GetType().Name} as {p.Type} {p.Name}");
            }
        }

        private static void WriteInteger(IntPtr at, PropInfo p, long v)
        {
            switch (p.ElementSize)
            {
                case 1: *(byte*)at = (byte)v; break;
                case 2: *(short*)at = (short)v; break;
                case 4: *(int*)at = (int)v; break;
                default: *(long*)at = v; break;
            }
        }

        private static object ReadResult(IntPtr at, PropInfo p)
        {
            switch (p.Type)
            {
                case "BoolProperty": return (*(byte*)((byte*)at + p.BoolByteOffset) & p.BoolFieldMask) != 0;
                case "FloatProperty": return *(float*)at;
                case "DoubleProperty": return *(double*)at;
                case "ByteProperty":
                case "EnumProperty":
                case "Int8Property":
                case "Int16Property":
                case "UInt16Property":
                case "IntProperty":
                case "UInt32Property":
                case "Int64Property":
                case "UInt64Property":
                    return Values.ReadInteger(at, p);
                case "ObjectProperty":
                case "ClassProperty":
                case "InterfaceProperty":
                case "WeakObjectProperty":
                case "SoftObjectProperty":
                    return Values.ReadObject(at, p);
                case "NameProperty": return Names.Read(at);
                case "StrProperty":
                    {
                        string s = Mem.FString(at);
                        Globals.Free(*(IntPtr*)at);
                        return s;
                    }
                case "TextProperty":
                    {
                        // Returned FText owns a reference; keep its bytes (the text stays
                        // alive, a tiny leak) so it can be passed on to another call.
                        string s = Values.FText(at);
                        return s;
                    }
                case "StructProperty":
                    {
                        string sn = p.Struct.Name;
                        if (sn == "Vector") return Vec3.Read(at);
                        if (sn == "Rotator") return Rot3.Read(at);
                        var bytes = new byte[p.ElementSize];
                        Marshal.Copy(at, bytes, 0, bytes.Length);
                        return bytes;
                    }
                case "ArrayProperty":
                    {
                        var arr = new TArray(at);
                        var list = new List<object>();
                        if (p.Inner != null)
                        {
                            for (int i = 0; i < arr.Num; i++)
                                list.Add(ReadResult(arr.ElemAddr(i, p.Inner.ElementSize), p.Inner));
                        }
                        Globals.Free(arr.Data);
                        return list;
                    }
                default:
                    return null;
            }
        }

        // ---- names and texts through Kismet libraries ------------------------------

        private static UObj _stringLib, _textLib;

        /// <summary>FName for a string not yet in the pool, via KismetStringLibrary.Conv_StringToName.</summary>
        private static int MakeName(string s)
        {
            if (_stringLib.IsNull) _stringLib = Objects.DefaultOf(Objects.FindClass("KismetStringLibrary"));
            var fn = Reflect.FindFunction(_stringLib.Class, "Conv_StringToName");
            int size = fn.ParmsSize;
            IntPtr buf = Marshal.AllocHGlobal(size + 16);
            var temps = new List<IntPtr>();
            try
            {
                for (int i = 0; i < size + 16; i++) ((byte*)buf)[i] = 0;
                PropInfo inS = null, ret = null;
                foreach (var p in Reflect.Params(fn)) { if (p.IsReturn) ret = p; else inS = p; }
                WriteArg((IntPtr)((byte*)buf + inS.Offset), inS, s, temps);
                ProcessEvent(_stringLib.P, fn.P, buf);
                return *(int*)((byte*)buf + ret.Offset);
            }
            finally
            {
                foreach (var t in temps) Marshal.FreeHGlobal(t);
                Marshal.FreeHGlobal(buf);
            }
        }

        /// <summary>Builds an FText at 'at' via KismetTextLibrary.Conv_StringToText (the reference is leaked on purpose).</summary>
        private static void MakeText(string s, IntPtr at)
        {
            if (_textLib.IsNull) _textLib = Objects.DefaultOf(Objects.FindClass("KismetTextLibrary"));
            var fn = Reflect.FindFunction(_textLib.Class, "Conv_StringToText");
            int size = fn.ParmsSize;
            IntPtr buf = Marshal.AllocHGlobal(size + 16);
            var temps = new List<IntPtr>();
            try
            {
                for (int i = 0; i < size + 16; i++) ((byte*)buf)[i] = 0;
                PropInfo inS = null, ret = null;
                foreach (var p in Reflect.Params(fn)) { if (p.IsReturn) ret = p; else inS = p; }
                WriteArg((IntPtr)((byte*)buf + inS.Offset), inS, s, temps);
                ProcessEvent(_textLib.P, fn.P, buf);
                Buffer.MemoryCopy((byte*)buf + ret.Offset, (void*)at, 0x18, 0x18);
            }
            finally
            {
                foreach (var t in temps) Marshal.FreeHGlobal(t);
                Marshal.FreeHGlobal(buf);
            }
        }
    }
}
