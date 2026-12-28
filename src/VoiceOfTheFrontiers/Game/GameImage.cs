using System;
using System.Collections.Generic;

namespace VoiceOfTheFrontiers.Game
{
    /// <summary>
    /// A copy of the running game's exe image, read from its memory at attach.
    /// Everything version-specific is worked out from it: the RTTI class map
    /// (<see cref="Rtti.FromImage"/>) and where the game keeps its cocos2d
    /// singletons (<see cref="FindStatics"/>). Nothing depends on addresses
    /// baked in for one game version, so a game update does not break the
    /// companion (the 2026-11 update moved every class and global).
    /// </summary>
    internal sealed class GameImage
    {
        public uint Base;
        public byte[] Img;                       // the mapped image; pages that could not be read are zero
        public uint TextLo, TextHi, RdataLo, RdataHi, DataLo, DataHi;   // section RVAs [lo, hi)

        public static GameImage Read(GameProcess gp)
        {
            var head = gp.ReadBytes(gp.Base, 0x1000);
            if (head == null || head[0] != 'M' || head[1] != 'Z') { Log.Error("image: no MZ header at the exe base"); return null; }
            int pe = BitConverter.ToInt32(head, 0x3C);
            if (pe <= 0 || pe > 0xF00 || BitConverter.ToUInt32(head, pe) != 0x4550) { Log.Error("image: no PE header"); return null; }
            int sections = BitConverter.ToUInt16(head, pe + 6);
            int optSize = BitConverter.ToUInt16(head, pe + 20);
            uint sizeOfImage = BitConverter.ToUInt32(head, pe + 24 + 56);
            if (sizeOfImage == 0 || sizeOfImage > 64 * 1024 * 1024) sizeOfImage = gp.Size;

            var img = new GameImage { Base = gp.Base, Img = new byte[sizeOfImage] };
            Array.Copy(head, img.Img, Math.Min(head.Length, img.Img.Length));
            int table = pe + 24 + optSize;
            for (int i = 0; i < sections && table + 40 * (i + 1) <= head.Length; i++)
            {
                int s = table + 40 * i;
                string name = System.Text.Encoding.ASCII.GetString(head, s, 8).TrimEnd('\0');
                uint vsize = BitConverter.ToUInt32(head, s + 8);
                uint va = BitConverter.ToUInt32(head, s + 12);
                uint raw = BitConverter.ToUInt32(head, s + 16);
                uint hi = va + Math.Max(vsize, raw);
                if (hi > sizeOfImage) hi = sizeOfImage;
                if (name == ".text") { img.TextLo = va; img.TextHi = hi; continue; }   // code: not needed
                if (name == ".rdata") { img.RdataLo = va; img.RdataHi = hi; }
                else if (name == ".data") { img.DataLo = va; img.DataHi = hi; }
                else continue;
                img.ReadRange(gp, va, hi);
            }
            if (img.RdataHi == 0 || img.DataHi == 0) { Log.Error("image: .rdata or .data section not found"); return null; }
            return img;
        }

        /// <summary>Copy [lo, hi) of the live image in chunks, so one unreadable page costs only its chunk.</summary>
        private void ReadRange(GameProcess gp, uint lo, uint hi)
        {
            const int Chunk = 0x10000;
            var buf = new byte[Chunk];
            for (uint at = lo; at < hi; at += Chunk)
            {
                int len = (int)Math.Min(Chunk, hi - at);
                int got = gp.Read(Base + at, buf, len);
                if (got > 0) Array.Copy(buf, 0, Img, at, got);
            }
        }

        public uint U32(uint rva) => rva + 4 <= Img.Length ? BitConverter.ToUInt32(Img, (int)rva) : 0;

        public bool InRdata(uint va) => va - Base >= RdataLo && va - Base < RdataHi;
        public bool InImage(uint va) => va >= Base && va - Base < Img.Length;

        /// <summary>
        /// Where the game keeps a cocos2d singleton (the director, the sprite frame
        /// cache): the static pointer variable in .data / .bss whose target is an
        /// object of that class. Read live (the statics are set as the game starts),
        /// returning the variable's absolute address, or 0 while it is not set yet.
        /// When several statics point at the same object, the one nearest the other
        /// singletons wins (cocos2d keeps them side by side).
        /// </summary>
        public static Dictionary<string, uint> FindStatics(GameProcess gp, GameImage img, Rtti rtti, params string[] classes)
        {
            var found = new Dictionary<string, List<uint>>();
            foreach (var c in classes) found[c] = new List<uint>();
            uint lo = img.Base + img.DataLo, hi = img.Base + img.DataHi;
            var data = new byte[img.DataHi - img.DataLo];
            const int Chunk = 0x10000;
            var buf = new byte[Chunk];
            for (uint at = lo; at < hi; at += Chunk)
            {
                int len = (int)Math.Min(Chunk, hi - at);
                int got = gp.Read(at, buf, len);
                if (got > 0) Array.Copy(buf, 0, data, at - lo, got);
            }
            var classOf = new Dictionary<uint, string>();
            for (int off = 0; off + 4 <= data.Length; off += 4)
            {
                uint v = BitConverter.ToUInt32(data, off);
                if (!GameProcess.Plausible(v) || (v & 3) != 0 || img.InImage(v)) continue;
                if (!classOf.TryGetValue(v, out string cls)) classOf[v] = cls = rtti.ClassOfObject(gp, v);
                if (cls == null) continue;
                foreach (var want in classes)
                    if (rtti.IsA(cls, want)) found[want].Add(lo + (uint)off);
            }
            var result = new Dictionary<string, uint>();
            var all = new List<uint>();
            foreach (var kv in found) all.AddRange(kv.Value);
            foreach (var kv in found)
            {
                if (kv.Value.Count == 0) { result[kv.Key] = 0; continue; }
                uint best = kv.Value[0]; long bestD = long.MaxValue;
                foreach (uint a in kv.Value)
                {
                    long d = long.MaxValue;
                    foreach (uint o in all)
                        if (!kv.Value.Contains(o)) d = Math.Min(d, Math.Abs((long)o - a));
                    if (d < bestD) { bestD = d; best = a; }
                }
                result[kv.Key] = best;
                if (kv.Value.Count > 1) Log.Debug($"statics: {kv.Value.Count} candidates for {kv.Key}; chose RVA {best - img.Base:X}");
            }
            return result;
        }
    }
}
