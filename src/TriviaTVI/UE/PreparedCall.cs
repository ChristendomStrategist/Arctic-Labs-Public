using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TriviaTVI.UE
{
    /// <summary>
    /// A UFunction call made many times per frame (collision traces): the
    /// parameter buffer and offsets are prepared once, and each call only writes
    /// the changing arguments and runs ProcessEvent. Game thread only.
    /// </summary>
    internal sealed unsafe class PreparedCall : IDisposable
    {
        private readonly UObj _target;
        private readonly UObj _fn;
        private readonly IntPtr _buf;
        private readonly int _size;
        private readonly Dictionary<string, PropInfo> _params = new Dictionary<string, PropInfo>();

        public PreparedCall(UObj target, string function)
        {
            _target = target;
            _fn = Reflect.FindFunction(target.Class, function);
            if (_fn.IsNull) throw new MissingMethodException(target.ClassName + "." + function);
            _size = Math.Max(_fn.ParmsSize, 1);
            _buf = Marshal.AllocHGlobal(_size + 16);
            for (int i = 0; i < _size + 16; i++) ((byte*)_buf)[i] = 0;
            foreach (var p in Reflect.Params(_fn)) _params[p.Name] = p;
        }

        public bool Has(string name) => _params.ContainsKey(name);
        public PropInfo Param(string name) => _params.TryGetValue(name, out var p) ? p : throw new KeyNotFoundException(_fn.Name + "." + name);
        public IntPtr Addr(string name) => (IntPtr)((byte*)_buf + Param(name).Offset);

        public void SetVec(string name, Vec3 v) => v.Write(Addr(name));
        public void SetFloat(string name, float v) => *(float*)Addr(name) = v;
        public void SetPtr(string name, IntPtr v) => *(IntPtr*)Addr(name) = v;
        public void SetByte(string name, byte v) => *(byte*)Addr(name) = v;

        public void SetBool(string name, bool v)
        {
            var p = Param(name);
            byte* b = (byte*)_buf + p.Offset + p.BoolByteOffset;
            if (v) *b |= p.BoolFieldMask; else *b &= (byte)~p.BoolFieldMask;
        }

        public void SetName(string name, string value)
        {
            int id = Names.Find(value);
            *(int*)Addr(name) = id < 0 ? 0 : id;
            *(int*)((byte*)Addr(name) + 4) = 0;
        }

        /// <summary>Points a TArray parameter at caller-owned memory (the engine only reads const&amp; arrays).</summary>
        public void SetArray(string name, IntPtr data, int count)
        {
            IntPtr a = Addr(name);
            *(IntPtr*)a = data;
            *(int*)((byte*)a + 8) = count;
            *(int*)((byte*)a + 12) = count;
        }

        public void Call()
        {
            TriviaTVI.UE.Invoke.ProcessEvent(_target.P, _fn.P, _buf);
        }

        public bool ReturnBool()
        {
            foreach (var p in _params.Values)
                if (p.IsReturn) return (*((byte*)_buf + p.Offset + p.BoolByteOffset) & p.BoolFieldMask) != 0;
            return false;
        }

        public void Dispose() => Marshal.FreeHGlobal(_buf);
    }
}
