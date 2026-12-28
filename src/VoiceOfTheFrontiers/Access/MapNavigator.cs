using System;
using System.Threading;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// Travels on the quadrant map the way a player does: right-click the
    /// destination. The map is larger than the screen, so a destination outside
    /// the clear middle of the map (away from the HUD bars and the event log) is
    /// first brought there by dragging the map, checked against a fresh read.
    /// </summary>
    internal sealed class MapNavigator
    {
        private readonly SceneReader _reader;
        private readonly GameWindow _window;

        // The part of the screen where the map can be clicked without hitting the HUD.
        private const float MinX = 120, MaxX = 1180, MinY = 160, MaxY = 840;

        public MapNavigator(SceneReader reader, GameWindow window) { _reader = reader; _window = window; }

        public bool TravelTo(uint markAddr)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var scene = _reader.ReadScene();
                var mark = scene?.Find(n => n.Addr == markAddr);
                if (mark == null) return false;
                float x = mark.WorldX, y = mark.WorldY;
                if (x >= MinX && x <= MaxX && y >= MinY && y <= MaxY)
                {
                    _window.RightClickWorld(x, y, _reader.DesignW, _reader.DesignH);
                    Log.Info($"map: right-click at ({x:0},{y:0})");
                    return true;
                }
                // Drag the map so the target moves toward the middle of the clear area.
                float cx = (MinX + MaxX) / 2, cy = (MinY + MaxY) / 2;
                float dx = Math.Max(-450, Math.Min(450, cx - x));
                float dy = Math.Max(-300, Math.Min(300, cy - y));
                _window.DragWorld(cx - dx / 2, cy - dy / 2, cx + dx / 2, cy + dy / 2, _reader.DesignW, _reader.DesignH);
                Log.Info($"map: pan by ({dx:0},{dy:0}) toward ({x:0},{y:0})");
                Thread.Sleep(350);
            }
            return false;
        }
    }
}
