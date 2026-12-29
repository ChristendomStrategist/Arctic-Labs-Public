using System;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // The mouse as the game sees it while the mod is on: it goes where the mod points it, and the real one is ignored.
    // In a match this is how cards are hovered (the game shows a card, its keywords and its targets for what's under
    // the mouse) and dropped. A click is sent straight to the card that was pointed at; only where there's no such way
    // is it a simulated click at that place on the screen. Menus don't use it: their buttons are pressed directly
    // (GameUi).
    internal sealed class Pointer : MonoBehaviour
    {
        // The game's own list of inputs asks this one first (Install)
        private sealed class Mouse : IInput
        {
            private readonly bool[] m_down = new bool[3];
            private readonly bool[] m_wasDown = new bool[3];

            internal Vector3 Position;
            internal bool Enabled = true;

            // Once a frame for each button
            internal void SetButton(int button, bool down)
            {
                m_wasDown[button] = m_down[button];
                m_down[button] = down;
            }

            public bool GetMousePosition(out Vector3 position)
            {
                position = Position;
                return Enabled;
            }

            // The keyboard stays the real one
            public bool GetAnyKey(out bool value)
            {
                value = Input.anyKey;
                return Enabled;
            }

            public bool GetAnyKeyDown(out bool value)
            {
                value = Input.anyKeyDown;
                return Enabled;
            }

            public bool GetKey(KeyCode keycode, out bool value)
            {
                value = Input.GetKey(keycode);
                return Enabled;
            }

            public bool GetKeyDown(KeyCode keycode, out bool value)
            {
                value = Input.GetKeyDown(keycode);
                return Enabled;
            }

            public bool GetKeyUp(KeyCode keycode, out bool value)
            {
                value = Input.GetKeyUp(keycode);
                return Enabled;
            }

            private bool Has(int button) => button >= 0 && button < m_down.Length;

            public bool GetMouseButton(int button, out bool value)
            {
                value = Has(button) && m_down[button];
                return Has(button) && Enabled;
            }

            public bool GetMouseButtonDown(int button, out bool value)
            {
                value = Has(button) && m_down[button] && !m_wasDown[button];
                return Has(button) && Enabled;
            }

            public bool GetMouseButtonUp(int button, out bool value)
            {
                value = Has(button) && !m_down[button] && m_wasDown[button];
                return Has(button) && Enabled;
            }
        }

        private static readonly Mouse s_mouse = new Mouse();
        private static readonly bool[] s_clicks = new bool[3];
        private static Vector3 s_aim = Vector3.zero;

        // The card that was last pointed at; none once the mouse goes elsewhere
        private static Card s_card;

        // The number of inputs the game has with this one, or -1 when its list couldn't be found
        internal static int Install(GameObject root)
        {
            root.AddComponent<Pointer>();
            var inputs = Reflect.StaticField<System.Collections.Generic.List<IInput>>(typeof(InputCollection), "m_Inputs");
            if (inputs != null && !inputs.Contains(s_mouse))
            {
                inputs.Insert(0, s_mouse);
            }
            return inputs?.Count ?? -1;
        }

        // What was aimed and clicked this frame is what the game sees in the next one. A click is down for one frame.
        private void LateUpdate()
        {
            s_mouse.Position = s_aim;
            for (int button = 0; button < s_clicks.Length; button++)
            {
                s_mouse.SetButton(button, s_clicks[button]);
                s_clicks[button] = false;
            }
            // F8 turns the mod off and on (the mouse is the real one while it's off); F14 and F15 do it without a word
            if (KeyBinding.TOGGLE_ACCESSIBILITY.IsPressed())
            {
                s_mouse.Enabled = !s_mouse.Enabled;
                Ui.ToggleEnabled();
            }
            if (KeyBinding.SILENTLY_ENABLE_ACCESSIBILITY.IsPressed())
            {
                s_mouse.Enabled = true;
                Ui.SetEnabled();
            }
            if (KeyBinding.SILENTLY_DISABLE_ACCESSIBILITY.IsPressed())
            {
                s_mouse.Enabled = false;
                Ui.SetDisabled();
            }
        }

        // ---- Pointing

        // Where it's being moved to, and where the game has it now
        internal static Vector3 AimedPosition => s_aim;
        internal static Vector3 Position => s_mouse.Position;

        // Puts it somewhere at once, for asking the game what's there (HitTest puts it back)
        internal static void PlaceNow(Vector3 position) => s_mouse.Position = position;

        internal static Vector3 ScreenPosition(Vector3 worldPosition) => ScreenPosition(Camera.main, worldPosition);

        private static Vector3 ScreenPosition(Camera camera, Vector3 worldPosition)
        {
            var position = camera.WorldToScreenPoint(worldPosition);
            position.z = 0;
            return position;
        }

        internal static Vector3 ScreenPosition(Component component) => ScreenPosition(component.transform.position);

        private static void Aim(Vector3 position)
        {
            if (position != s_aim)
            {
                s_card = null;
                ModLog.Detail("pointer: " + position);
            }
            s_aim = position;
        }

        internal static void MoveToWorldPosition(Vector3 worldPosition) => Aim(ScreenPosition(worldPosition));

        internal static void MoveToScreenPosition(Vector3 position) => Aim(position);

        internal static void MoveTo(Component component)
        {
            if (component == null)
            {
                return;
            }
            MoveToWorldPosition(component.transform.position);
            if (component is Card card)
            {
                s_card = card;
            }
        }

        // Nothing is hovered
        internal static void Hide() => Aim(Vector3.zero);

        internal static void SetTargetCard(Card card) => s_card = card;

        // ---- Places in a match

        // A card in a hand, by its mana gem: the next card lies over the rest of it. (No gem: one still being drawn, or
        // a mercenary on the bench.)
        internal static void MoveToHandCard(Card card)
        {
            var gem = card.GetActor()?.m_manaObject;
            if (gem == null)
            {
                MoveTo(card);
                return;
            }
            MoveTo(gem.transform);
            s_card = card;
        }

        internal static Vector3 MiddleOf(Zone zone)
        {
            // Board decorations can be browsed before the zones have their hit boxes.
            var collider = GameUi.Part<Collider>(zone);
            if (collider != null) return collider.bounds.center;
            return zone != null && zone.transform != null ? zone.transform.position : Vector3.zero;
        }

        internal static void MoveToMiddle(Zone zone) => MoveToWorldPosition(MiddleOf(zone));

        // A slot in a row of minions (1 is the leftmost), for the card that's being placed or moved
        internal static bool MoveToSlot(Zone zone, int slot, BoardSlots<Card> slots)
        {
            // A board can already accept keyboard input before its camera and geometry load.
            var camera = Camera.main;
            s_card = null;
            if (zone == null || camera == null) return false;
            Vector3 world;
            if (slot == 1 || slot == slots.Last)
            {
                var collider = GameUi.Part<Collider>(zone);
                if (collider == null) return false;
                var bounds = collider.bounds;
                world = bounds.center;
                if (slots.Last > 1)
                {
                    // Keep the preview inside the edge, past the outermost minion (DropAim).
                    bool right = slot == slots.Last;
                    var end = new DropAim.End(world.x, right ? bounds.max.x : bounds.min.x, right);
                    for (int i = 1; i < slots.Last; i++)
                    {
                        var card = slots.CardAt(i);
                        if (card == null || card.transform == null) return false;
                        end.Include(card.transform.position.x);
                    }
                    world.x = end.X;
                }
            }
            else
            {
                var left = slots.CardAt(slot - 1);
                var right = slots.CardAt(slot);
                if (left == null || right == null || left.transform == null || right.transform == null) return false;
                world = (left.transform.position + right.transform.position) / 2;
            }
            Aim(ScreenPosition(camera, world));
            return true;
        }

        // Over the deck, where a held card is traded, forged or prepared. Once the game counts the card as there, the
        // pointer stays put: the aim goes by where the card is, and the card follows the pointer, so it would walk on
        // until it's off the other side.
        internal static void MoveToDeck(Card held)
        {
            var deck = Board.Get().FindCollider("DeckActionArea");
            if (deck == null || held.IsInDeckActionArea())
            {
                return;
            }
            var position = deck.bounds.ClosestPoint(held.transform.position);
            position.x += held.GetActor().GetMeshRenderer().bounds.size.x / 2;
            MoveToWorldPosition(position);
        }

        // ---- Clicking

        // What was pointed at last
        internal static void Click()
        {
            if (!ClickCard())
            {
                SimulateClick();
            }
        }

        internal static void RightClick()
        {
            ModLog.Detail("pointer: right click at " + s_aim);
            s_clicks[1] = true;
        }

        internal static void Click(Component component)
        {
            if (component != null)
            {
                MoveTo(component);
                Click();
            }
        }

        // A click at the place where it's pointed, whatever is there
        private static void SimulateClick()
        {
            ModLog.Detail("pointer: click at " + s_aim);
            s_clicks[0] = true;
        }

        // The button is down in the next frame: called in every frame, it's held down
        internal static void HoldButton() => s_clicks[0] = true;

        // How a sighted player clicks a popup away
        internal static void SimulateClickAtCenter()
        {
            s_card = null;
            Aim(new Vector3(Screen.width / 2, Screen.height / 2));
            SimulateClick();
        }

        // ---- Cards

        private static readonly System.Reflection.MethodInfo s_handleClickOnCard = Reflect.FindMethod(typeof(InputManager), "HandleClickOnCard", 2);

        // Whether a click now would go straight to the game for this card (no aiming)
        internal static bool CanClickDirectly(Card card)
        {
            var input = InputManager.Get();
            return s_handleClickOnCard != null && input != null && GameState.Get() != null && MatchHooks.Active
                && card != null && card.GetEntity() != null && (input.GetHeldCard() == null || IsTargetOnBoard(card));
        }

        // Choosing the target of a spell or battlecry while its card is held: the game's own click handling takes a
        // target directly (InputManager.HandleClickOnCardInBattlefield, in target mode: the held card is played on it,
        // or the game says why it's not a valid target), where a simulated click sometimes never reached it. A card in
        // a hand stays a simulated click.
        private static bool IsTargetOnBoard(Card card)
        {
            try
            {
                return GameState.Get().IsInTargetMode() && !(card.GetZone() is ZoneHand) && card.GetZone() != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Sent to the game's own click handling for that card (InputManager.HandleClickOnCard: pick up from hand,
        // mulligan, choices, targets, attacks, hero power...). A simulated click could land on the wrong card or not
        // register. Dropping a held card stays a simulated click (the game decides where it lands from the mouse; the
        // slot the player chose is given to it by the drop-slot hook).
        private static bool ClickCard()
        {
            if (!CanClickDirectly(s_card))
            {
                return false;
            }
            try
            {
                ModLog.Debug($"direct click on {s_card.GetEntity().GetName()}");
                s_handleClickOnCard.Invoke(InputManager.Get(), new object[] { s_card.gameObject, true });
                return true;
            }
            catch (Exception e)
            {
                ModLog.Error("direct card click failed, using the simulated mouse: " + e);
                return false;
            }
        }
    }
}
