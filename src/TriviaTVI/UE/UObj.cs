using System;
using System.Collections.Generic;
using System.Text;

namespace TriviaTVI.UE
{
    /// <summary>
    /// A UObject* with the 4.27 layout:
    ///   0x00 vtable, 0x08 ObjectFlags, 0x0C InternalIndex, 0x10 ClassPrivate,
    ///   0x18 NamePrivate (FName), 0x20 OuterPrivate.
    /// UField adds Next at 0x28. UStruct: SuperStruct 0x40, Children 0x48,
    /// ChildProperties 0x50, PropertiesSize 0x58. UFunction: FunctionFlags 0xB0,
    /// NumParms 0xB4, ParmsSize 0xB6, ReturnValueOffset 0xB8, Func 0xD8.
    /// (Offsets confirmed against UObject::ProcessEvent in this build.)
    /// </summary>
    internal readonly unsafe struct UObj : IEquatable<UObj>
    {
        public readonly IntPtr P;
        public UObj(IntPtr p) { P = p; }

        public static readonly UObj Null = new UObj(IntPtr.Zero);

        public bool IsNull => P == IntPtr.Zero;
        public uint Flags => *(uint*)((byte*)P + 0x08);
        public int Index => *(int*)((byte*)P + 0x0C);
        public UObj Class => new UObj(*(IntPtr*)((byte*)P + 0x10));
        public int NameId => *(int*)((byte*)P + 0x18);
        public int NameNumber => *(int*)((byte*)P + 0x1C);
        public string Name => Names.Get(NameId, NameNumber);
        public UObj Outer => new UObj(*(IntPtr*)((byte*)P + 0x20));

        // UField / UStruct / UFunction
        public UObj NextField => new UObj(*(IntPtr*)((byte*)P + 0x28));
        public UObj Super => new UObj(*(IntPtr*)((byte*)P + 0x40));
        public UObj Children => new UObj(*(IntPtr*)((byte*)P + 0x48));
        public IntPtr ChildProperties => *(IntPtr*)((byte*)P + 0x50);
        public int PropertiesSize => *(int*)((byte*)P + 0x58);
        public uint FunctionFlags => *(uint*)((byte*)P + 0xB0);
        public int NumParms => *((byte*)P + 0xB4);
        public int ParmsSize => *(ushort*)((byte*)P + 0xB6);
        public int ReturnValueOffset => *(ushort*)((byte*)P + 0xB8);
        public IntPtr Func { get => *(IntPtr*)((byte*)P + 0xD8); set => *(IntPtr*)((byte*)P + 0xD8) = value; }

        public const uint RF_ClassDefaultObject = 0x10;
        public const uint RF_ArchetypeObject = 0x20;
        public bool IsDefault => (Flags & (RF_ClassDefaultObject | RF_ArchetypeObject)) != 0;

        /// <summary>The object is still the one in its GUObjectArray slot and not being destroyed.</summary>
        public bool IsLive
        {
            get
            {
                if (P == IntPtr.Zero) return false;
                return Objects.IsLive(P);
            }
        }

        public bool IsA(UObj cls)
        {
            if (P == IntPtr.Zero || cls.P == IntPtr.Zero) return false;
            for (var c = Class; !c.IsNull; c = c.Super)
                if (c.P == cls.P) return true;
            return false;
        }

        /// <summary>IsA by class name (walks the class chain comparing names).</summary>
        public bool IsA(string className)
        {
            if (P == IntPtr.Zero) return false;
            for (var c = Class; !c.IsNull; c = c.Super)
                if (c.Name == className) return true;
            return false;
        }

        /// <summary>This struct/class derives from (or is) the given one.</summary>
        public bool IsChildOf(UObj baseStruct)
        {
            for (var c = this; !c.IsNull; c = c.Super)
                if (c.P == baseStruct.P) return true;
            return false;
        }

        public string ClassName => P == IntPtr.Zero ? "null" : Class.Name;

        /// <summary>UE's GetPathName(): Package.Outer:Sub.Name.</summary>
        public string PathName
        {
            get
            {
                if (P == IntPtr.Zero) return "None";
                var parts = new List<UObj>();
                for (var o = this; !o.IsNull && parts.Count < 32; o = o.Outer) parts.Add(o);
                var sb = new StringBuilder();
                for (int i = parts.Count - 1; i >= 0; i--)
                {
                    var o = parts[i];
                    if (i < parts.Count - 1)
                    {
                        var outer = parts[i + 1];
                        bool outerIsPackage = outer.ClassName == "Package";
                        bool outerOuterIsPackage = i + 2 < parts.Count && parts[i + 2].ClassName == "Package";
                        sb.Append(!outerIsPackage && outerOuterIsPackage ? ':' : '.');
                    }
                    sb.Append(o.Name);
                }
                return sb.ToString();
            }
        }

        public string FullName => ClassName + " " + PathName;

        public override string ToString() => P == IntPtr.Zero ? "None" : Name;
        public bool Equals(UObj other) => P == other.P;
        public override bool Equals(object obj) => obj is UObj o && o.P == P;
        public override int GetHashCode() => P.GetHashCode();
        public static bool operator ==(UObj a, UObj b) => a.P == b.P;
        public static bool operator !=(UObj a, UObj b) => a.P != b.P;

        // ---- reflected property access (see Reflect) ----------------------------

        public PropInfo Prop(string name) => Reflect.FindProp(Class, name);
        public IntPtr Addr(string prop)
        {
            var p = Prop(prop);
            return p == null ? IntPtr.Zero : (IntPtr)((byte*)P + p.Offset);
        }

        public UObj Obj(string prop)
        {
            if (IsNull) return Null;
            var p = Prop(prop);
            if (p == null) return Null;
            return Values.ReadObject((IntPtr)((byte*)P + p.Offset), p);
        }

        public int Int(string prop, int def = 0)
        {
            var p = Prop(prop);
            if (p == null) return def;
            return (int)Values.ReadInteger((IntPtr)((byte*)P + p.Offset), p);
        }

        public float Float(string prop, float def = 0)
        {
            var p = Prop(prop);
            if (p == null) return def;
            return (float)Values.ReadNumber((IntPtr)((byte*)P + p.Offset), p);
        }

        public bool Bool(string prop, bool def = false)
        {
            var p = Prop(prop);
            if (p == null) return def;
            return Values.ReadBool((IntPtr)P, p);
        }

        public string Str(string prop)
        {
            var p = Prop(prop);
            if (p == null) return null;
            return Values.ToText((IntPtr)((byte*)P + p.Offset), p);
        }

        public List<UObj> ObjArray(string prop)
        {
            var list = new List<UObj>();
            var p = Prop(prop);
            if (p == null || p.Inner == null) return list;
            var arr = new TArray((IntPtr)((byte*)P + p.Offset));
            for (int i = 0; i < arr.Num; i++)
                list.Add(Values.ReadObject(arr.ElemAddr(i, p.Inner.ElementSize), p.Inner));
            return list;
        }

        public UObj Function(string name) => Reflect.FindFunction(Class, name);

        /// <summary>Calls a UFunction on this object through ProcessEvent (game thread only).</summary>
        public object Call(string function, params object[] args) => Invoke.Call(this, function, args);
    }
}
