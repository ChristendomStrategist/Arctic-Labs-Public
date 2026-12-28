using System;
using System.Collections.Generic;
using AccessDragonPass.Game;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// What the clan has explored. The map image is covered by a grid of hexes,
    /// 32 rows of 27; a byte per hex at RVA 0x4B1E80 (row-major) is non-zero once
    /// the hex is explored. MapView paints the explored map through the explored
    /// hexes and the blank parchment everywhere else (RVA 0x170D30); a hex's
    /// rectangle comes from RVA 0x14FDF0: top-left x = 30 * column + (3 on even
    /// rows, -12 on odd rows), y = 26 * row, 32 x 34 pixels, in map-image pixels.
    /// </summary>
    internal static class ExploreGrid
    {
        public const int Rows = 32, Cols = 27;
        private const uint G_Explored = 0x4B1E80;
        private const int MapW = 780, MapH = 826;

        private static byte[] _explored;
        private static DateTime _readAt = DateTime.MinValue;

        public static int CentreX(int r, int c) => 30 * c + (r % 2 == 0 ? 3 : -12) + 16;
        public static int CentreY(int r) => 26 * r + 17;

        /// <summary>Hexes whose centre lies on the map picture.</summary>
        public static bool OnMap(int r, int c)
        {
            if (r < 0 || r >= Rows || c < 0 || c >= Cols) return false;
            int x = CentreX(r, c), y = CentreY(r);
            return x >= 0 && x < MapW && y >= 0 && y < MapH;
        }

        /// <summary>The hex whose centre is nearest a map point.</summary>
        public static (int R, int C) HexAt(int x, int y)
        {
            int r0 = (int)Math.Round((y - 17) / 26.0);
            (int, int) best = (Clamp(r0, 0, Rows - 1), 0);
            double bestD = double.MaxValue;
            for (int r = r0 - 1; r <= r0 + 1; r++)
            {
                if (r < 0 || r >= Rows) continue;
                int c0 = (int)Math.Round((x - CentreX(r, 0)) / 30.0);
                for (int c = c0 - 1; c <= c0 + 1; c++)
                {
                    if (c < 0 || c >= Cols) continue;
                    double d = Sq(CentreX(r, c) - x) + Sq(CentreY(r) - y);
                    if (d < bestD) { bestD = d; best = (r, c); }
                }
            }
            return best;
        }

        /// <summary>Whether a hex is explored; null if the game data could not be read.</summary>
        public static bool? Explored(int r, int c)
        {
            Refresh();
            if (_explored == null || r < 0 || r >= Rows || c < 0 || c >= Cols) return null;
            return _explored[r * Cols + c] != 0;
        }

        public static bool? ExploredAt(int x, int y)
        {
            var (r, c) = HexAt(x, y);
            return Explored(r, c);
        }

        private static void Refresh()
        {
            if (_explored != null && (DateTime.Now - _readAt).TotalSeconds < 1) return;
            _readAt = DateTime.Now;
            var grid = new byte[Rows * Cols];
            bool ok = false;
            GameThread.RunParked(() => Mem.Guard("explored hexes", () =>
            {
                uint a = GameImage.Rva(G_Explored);
                for (int i = 0; i < grid.Length; i++) grid[i] = Mem.U8(a + (uint)i);
                ok = true;
            }));
            if (ok) _explored = grid;
        }

        /// <summary>
        /// For each of the eight compass directions from our tula, the nearest
        /// unexplored hex on the map within that direction's 45-degree slice.
        /// </summary>
        public static List<(int Sector, int X, int Y)> Frontier(int homeX, int homeY)
        {
            Refresh();
            var result = new List<(int, int, int)>();
            if (_explored == null) return result;
            var best = new double[8];
            var at = new (int X, int Y)[8];
            for (int i = 0; i < 8; i++) best[i] = double.MaxValue;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (!OnMap(r, c) || _explored[r * Cols + c] != 0) continue;
                    int x = CentreX(r, c), y = CentreY(r);
                    int s = ClanMap.Sector(x - homeX, y - homeY);
                    double d = Sq(x - homeX) + Sq(y - homeY);
                    if (d < best[s]) { best[s] = d; at[s] = (x, y); }
                }
            for (int s = 0; s < 8; s++)
                if (best[s] < double.MaxValue) result.Add((s, at[s].X, at[s].Y));
            return result;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
        private static double Sq(double v) => v * v;
    }
}
