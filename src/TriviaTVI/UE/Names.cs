using System;
using System.Collections.Generic;
using System.Text;

namespace TriviaTVI.UE
{
    /// <summary>
    /// FName decoding against the 4.27 FNamePool:
    ///   { FRWLock Lock; uint32 CurrentBlock; uint32 CurrentByteCursor; uint8* Blocks[8192]; }
    /// An FNameEntryId is (block &lt;&lt; 16 | offset / 2); each entry starts with a
    /// uint16 header { bIsWide:1, LowercaseProbeHash:5, Len:10 } and its characters.
    /// </summary>
    internal static unsafe class Names
    {
        private static readonly Dictionary<int, string> Cache = new Dictionary<int, string>();
        private static Dictionary<string, int> _reverse;

        private static byte** Blocks => (byte**)((byte*)Globals.NamePool + 0x10);

        public static bool Validate()
        {
            try
            {
                string none = Entry(0);
                byte* b0 = Blocks[0];
                // "None" header (2) + 4 chars = 6 -> next entry id 3.
                string second = Entry(3);
                Log.Info($"Name pool check: [0]='{none}' [3]='{second}' blocks={CurrentBlock}");
                return none == "None" && second == "ByteProperty";
            }
            catch (Exception ex)
            {
                Log.Exception("Names.Validate", ex);
                return false;
            }
        }

        public static int CurrentBlock => *(int*)((byte*)Globals.NamePool + 8);
        public static int CurrentCursor => *(int*)((byte*)Globals.NamePool + 12);

        /// <summary>The plain entry string for a comparison index (no _N suffix).</summary>
        public static string Entry(int id)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(id, out var s)) return s;
                int block = (int)((uint)id >> 16);
                int offset = (id & 0xFFFF) * 2;
                if (block > CurrentBlock) return "<bad name " + id + ">";
                byte* blk = Blocks[block];
                if (blk == null) return "<bad name " + id + ">";
                byte* e = blk + offset;
                ushort header = *(ushort*)e;
                int len = header >> 6;
                bool wide = (header & 1) != 0;
                if (len == 0 || len > 1024) return "<bad name " + id + ">";
                s = wide ? new string((char*)(e + 2), 0, len) : Latin1(e + 2, len);
                Cache[id] = s;
                return s;
            }
        }

        private static string Latin1(byte* p, int len)
        {
            var chars = new char[len];
            for (int i = 0; i < len; i++) chars[i] = (char)p[i];
            return new string(chars);
        }

        /// <summary>FName { ComparisonIndex; Number } as UE prints it ("Name_2" when Number is 3).</summary>
        public static string Get(int id, int number)
        {
            string s = Entry(id);
            return number == 0 ? s : s + "_" + (number - 1);
        }

        public static string Read(IntPtr fname) => Get(*(int*)fname, *(int*)((byte*)fname + 4));

        /// <summary>
        /// Comparison index of an existing name (case-insensitive like FName), or -1.
        /// The reverse index is built incrementally: each call scans only the
        /// entries added to the pool since the last call.
        /// </summary>
        public static int Find(string name)
        {
            lock (Cache)
            {
                ExtendReverse();
                return _reverse.TryGetValue(name, out int id) ? id : -1;
            }
        }

        private static int _scanBlock, _scanOffset;

        private static void ExtendReverse()
        {
            if (_reverse == null) _reverse = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int lastBlock = CurrentBlock, lastCursor = CurrentCursor;
            if (_scanBlock == lastBlock && _scanOffset == lastCursor) return;
            int added = 0;
            for (int b = _scanBlock; b <= lastBlock; b++)
            {
                byte* blk = Blocks[b];
                if (blk == null) continue;
                int limit = b == lastBlock ? lastCursor : 0x20000 - 2; // block = 2 * 64K bytes
                int off = b == _scanBlock ? _scanOffset : 0;
                while (off + 2 <= limit)
                {
                    ushort header = *(ushort*)(blk + off);
                    int len = header >> 6;
                    if (len == 0) break; // end of the used part of a full block
                    bool wide = (header & 1) != 0;
                    int bytes = 2 + len * (wide ? 2 : 1);
                    string str = wide ? new string((char*)(blk + off + 2), 0, len) : Latin1(blk + off + 2, len);
                    int id = (b << 16) | (off / 2);
                    if (!_reverse.ContainsKey(str)) _reverse[str] = id;
                    off += (bytes + 1) & ~1;
                    added++;
                }
                if (b == lastBlock) _scanOffset = off;
            }
            _scanBlock = lastBlock;
            if (added > 1000) Log.Debug($"Name pool reverse index: +{added} names, {_reverse.Count} total");
        }
    }
}
