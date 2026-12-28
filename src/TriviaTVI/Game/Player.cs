using System;
using TriviaTVI.UE;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The local player, always read through the engine's own chain:
    ///   GameEngine.GameViewport.World.OwningGameInstance.LocalPlayers[0].PlayerController
    /// Searching the object array for "a player controller" picks up stale ones
    /// left over from the previous world during a level change.
    /// </summary>
    internal static class Player
    {
        private static UObj _engine;
        private static UObj _lastPc;

        private static UObj Engine
        {
            get
            {
                if (!_engine.IsNull && _engine.IsLive) return _engine;
                _engine = Objects.FirstInstanceOf(Objects.FindClass("GameEngine"));
                return _engine;
            }
        }

        public static UObj World
        {
            get
            {
                var eng = Engine;
                if (eng.IsNull) return UObj.Null;
                var vp = eng.Obj("GameViewport");
                return vp.IsNull ? UObj.Null : vp.Obj("World");
            }
        }

        public static UObj GameInstance
        {
            get
            {
                var world = World;
                return world.IsNull ? UObj.Null : world.Obj("OwningGameInstance");
            }
        }

        public static UObj Controller
        {
            get
            {
                var gi = GameInstance;
                if (gi.IsNull) return UObj.Null;
                var players = gi.ObjArray("LocalPlayers");
                if (players.Count == 0 || players[0].IsNull) return UObj.Null;
                var pc = players[0].Obj("PlayerController");
                if (pc != _lastPc)
                {
                    _lastPc = pc;
                    if (!pc.IsNull) Log.Info("Player controller: " + pc.FullName);
                }
                return pc;
            }
        }

        public static UObj Pawn
        {
            get
            {
                var pc = Controller;
                return pc.IsNull ? UObj.Null : pc.Obj("Pawn");
            }
        }

        /// <summary>True while the game shows its mouse cursor.</summary>
        public static bool CursorShown
        {
            get
            {
                var pc = Controller;
                return !pc.IsNull && pc.Bool("bShowMouseCursor");
            }
        }
    }
}
