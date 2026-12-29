using System;
using System.Collections.Generic;
using UnityEngine;

namespace HearthstoneAccess.Game
{
    // Ask the game where the pointer can reach a board object or drop a card.
    internal static class HitTest
    {
        internal static bool IsOnScreen(Camera camera, Vector3 place)
        {
            var p = camera.WorldToScreenPoint(place);
            return p.z > 0f && p.x >= 0f && p.y >= 0f && p.x <= UnityEngine.Screen.width && p.y <= UnityEngine.Screen.height;
        }

        // Whether a minion or location dropped with the mouse at this screen point would go onto the board, asked the
        // way InputManager.DropHeldMinionLikeCard asks: the board's hitbox (GameLayer.InvisibleHitBox2) through the
        // main camera. The game's raycast also fails off the screen and under anything with a higher hit priority. Null
        // when it can't be asked.
        internal static bool? OverBattlefield(Vector3 point)
        {
            var input = UniversalInputManager.Get();
            var camera = Camera.main;
            if (input == null || camera == null)
            {
                return null;
            }
            try
            {
                bool over = false;
                if (!AskAt(point, () => over = input.GetInputHitInfo(camera, GameLayer.InvisibleHitBox2, out _)))
                {
                    return null;
                }
                return over;
            }
            catch (Exception e)
            {
                // Never in the way of the drop itself
                ModLog.Debug("couldn't ask whether the mouse is over the board: " + e.Message);
                return null;
            }
        }

        // Where on the screen the mouse is over an object of the board and over no card, so that its button reaches the
        // object and nothing else: the place that's nearest to the object's middle, or to where it's aimed. Null when
        // there's none.
        internal static Vector3? PointOn(GameObject target, Vector3? aim = null)
        {
            const int STEPS = 9;
            var input = UniversalInputManager.Get();
            var camera = Camera.main;
            var collider = target.GetComponent<Collider>();
            if (input == null || camera == null || collider == null)
            {
                return null;
            }
            var bounds = collider.bounds;
            var middle = camera.WorldToScreenPoint(aim ?? bounds.center);
            Vector2 low = middle, high = middle;
            for (int corner = 0; corner < 8; corner++)
            {
                var place = camera.WorldToScreenPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1)));
                low = Vector2.Min(low, place);
                high = Vector2.Max(high, place);
            }
            var points = new List<Vector3> { new Vector3(middle.x, middle.y) };
            for (int i = 0; i < STEPS * STEPS; i++)
            {
                points.Add(new Vector3(Mathf.Lerp(low.x, high.x, (i % STEPS + 0.5f) / STEPS), Mathf.Lerp(low.y, high.y, (i / STEPS + 0.5f) / STEPS)));
            }
            var nearest = points[0];
            points.RemoveAll(point => point.x < 0 || point.y < 0 || point.x > UnityEngine.Screen.width || point.y > UnityEngine.Screen.height);
            points.Sort((a, b) => (a - nearest).sqrMagnitude.CompareTo((b - nearest).sqrMagnitude));
            foreach (var point in points)
            {
                bool reached = false;
                if (AskAt(point, () => reached = input.InputIsOver(target) && !input.GetInputHitInfo(GameLayer.CardRaycast, out _)) && reached)
                {
                    return point;
                }
            }
            return null;
        }

        // The place on the object itself that the mouse is over there, or its middle
        internal static Vector3 PlaceOn(GameObject target)
        {
            var collider = target.GetComponent<Collider>();
            return PointOn(target) is Vector3 point && collider.Raycast(Camera.main.ScreenPointToRay(point), out var hit, 1000f) ? hit.point : collider.bounds.center;
        }

        // Moves the simulated mouse to a screen point, asks the game, and puts the mouse back, all in one call. False
        // when it couldn't be asked: the game reads its mouse from the simulated one only when it was added to its
        // inputs (Pointer.Install), and UniversalInputManager keeps the position it read last (UpdateCachedValues reads
        // it again)
        private static bool AskAt(Vector3 point, Action ask)
        {
            var input = UniversalInputManager.Get();
            if (input == null)
            {
                return false;
            }
            var saved = Pointer.Position;
            try
            {
                Pointer.PlaceNow(point);
                if (InputCollection.GetMousePosition() != point)
                {
                    return false;
                }
                input.UpdateCachedValues();
                ask();
                return true;
            }
            finally
            {
                Pointer.PlaceNow(saved);
                input.UpdateCachedValues();
            }
        }
    }
}
