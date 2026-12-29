using System;
using System.Reflection;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // Small things every screen needs from the game: whether it's moving between screens, pressing a button that
    // starts something only once, keeping what's read in view, the turn timer.
    internal static class GameUi
    {
        // The camera is still moving into the screen (Box.IsTransitioningToSceneMode). Some screens switch their
        // buttons on only when it arrives (PackOpening.Show, ArenaLandingPageManager.OnBoxFinishedAnim): a screen read
        // before then can miss them, and pressing them can fail.
        internal static bool CameraMoving()
        {
            try
            {
                var box = Box.Get();
                return box != null && box.IsTransitioningToSceneMode();
            }
            catch (Exception)
            {
                return false;
            }
        }

        // A scene change is already under way
        internal static bool SceneChanging()
        {
            try
            {
                return SceneMgr.Get()?.IsTransitionNowOrPending() == true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // The game is on its way from this scene to another: asked for it (for the rest of that frame), or in it already
        // while this one is still there until the other has loaded. What's still here isn't read any more then.
        internal static bool Leaving(SceneMgr.Mode here)
        {
            var scenes = SceneMgr.Get();
            return scenes != null && (scenes.WillTransition() || scenes.GetMode() != here);
        }

        // The game is looking for a match
        internal static bool FindingGame()
        {
            try
            {
                return GameMgr.Get()?.IsFindingGame() == true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ... or has one and is going into it
        internal static bool GameStarting()
        {
            var scenes = SceneMgr.Get();
            return FindingGame() || (scenes != null && (scenes.GetNextMode() == SceneMgr.Mode.GAMEPLAY || scenes.GetMode() == SceneMgr.Mode.GAMEPLAY));
        }

        // Runs a screen's play, back or other scene-changing button handler, which the mod calls directly instead of
        // pressing the game's button. The game switches that button off once it's pressed; called again while the scene
        // change or the search for a match was under way, it started a second one. Says "Please wait" instead then.
        internal static void PressOnce(IUiComponent speaker, Action press)
        {
            if (SceneChanging() || FindingGame())
            {
                Ui.Output(speaker, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            press();
        }

        internal static void GoBackToHub()
        {
            Navigation.Clear();
            SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
        }

        // A screen of the mod is one object that's attached to the game's object each time that screen opens. This
        // gives it the state of a newly made one (every instance field, from a fresh instance), so each visit starts
        // fresh.
        internal static void StartFresh(object screen)
        {
            var type = screen.GetType();
            var fresh = Activator.CreateInstance(type, true);
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    field.SetValue(screen, field.GetValue(fresh));
                }
            }
        }

        // The words typed into a game layout itself (a banner's, a button's label): no data draws them and the game
        // keeps them nowhere else. Only for those: anything the game fills in is read from what it's filled in from.
        internal static string FixedText(UberText label) => label == null || label.Text == null ? null : GameStrings.Format(label.Text);

        // Whether the game has one of its buttons on: its own decision, which a click obeys. For what it keeps no other
        // record of (a cancel button it switches on when cancelling is possible); what else there is comes from the
        // data.
        internal static bool IsOn(PegUIElement button) => button != null && button.IsEnabled();

        // The same for an object the game switches on and off as its own record of something
        // (PackOpening.m_InputBlocker)
        internal static bool IsOn(GameObject mark) => mark != null && mark.activeSelf;

        // A tray can be switched off by an event without hiding its button.
        // Its visual controller holds that state until the game resets it.
        internal static bool IsOn(Transform button, string disabled) => button != null && !Array.Exists(button.GetComponentsInChildren<VisualController>(), controller => controller.State == disabled);

        // Another component of an object the mod already has (a popup's widget). Never for finding something on a
        // screen.
        internal static T Part<T>(Component of) where T : Component => of == null ? null : of.GetComponent<T>();

        // A part of one of the game's own layouts, by its place in it, or null: for pressing what the game has there and
        // keeps nowhere else (what takes the click that closes a card). Nothing that's said comes from it.
        internal static Transform LayoutPart(Component layout, string place) => layout == null ? null : layout.transform.Find(place);

        // Some templates put the event receiver inside a named button.
        internal static Clickable LayoutPart(Component layout, Predicate<Clickable> matches) => layout == null ? null : Array.Find(layout.GetComponentsInChildren<Clickable>(), matches);

        // What a click on one of the game's buttons does, sent to the button itself: the same events, in the same
        // order, as the game's own quick click (PegUI.MouseInputUpdate). Some things listen for TAP only (the decks in
        // My Decks), others for RELEASE. The game ignores it when the button is off.
        internal static void Press(PegUIElement button)
        {
            if (button == null)
            {
                ModLog.Error("press: the button isn't there");
                return;
            }
            button.TriggerPress();
            button.TriggerTap();
            button.TriggerRelease();
            button.TriggerReleaseAll(true);
        }

        // Sends one of the game's pages one of its own events, as a button of its layout does
        internal static void Send(Widget page, string eventName)
        {
            if (page == null)
            {
                ModLog.Error("send " + eventName + ": the page isn't there");
                return;
            }
            page.TriggerEvent(eventName, TriggerEventParameters.Standard);
        }

        // ... with what it's about (the reward or the mode that was picked), where the game's own handlers look for it
        internal static void Send(Widget page, string eventName, object about)
        {
            page?.BindDataModel(new EventDataModel { SourceName = eventName, Payload = about });
            Send(page, eventName);
        }

        // The same for everything on the page, as a button whose event goes down into what it belongs to
        internal static void SendDown(Widget page, string eventName)
        {
            if (page == null)
            {
                ModLog.Error("send down " + eventName + ": the page isn't there");
                return;
            }
            page.TriggerEvent(eventName, TriggerEventParameters.StandardPropagateDownward);
        }

        // The sound the game's small buttons make, for what the mod does without pressing one
        internal static void ClickSound()
        {
            SoundManager.Get().LoadAndPlay("Small_Click.prefab:2a1c5335bf08dc84eb6e04fc58160681");
        }

        // Scrolls the game's list to what's being read, for people who can see some of the screen
        internal static void CenterInView(UIBScrollable scrollbar, GameObject gameObject)
        {
            scrollbar.CenterObjectInView(gameObject, 0f, null, iTween.EaseType.linear, 0f);
        }

        // A game against another person, or Battlegrounds: the turn timer runs, so nothing may hold the game up
        internal static bool IsInPvPGame()
        {
            if (SceneMgr.Get().GetMode() != SceneMgr.Mode.GAMEPLAY)
            {
                return false;
            }
            switch (GameMgr.Get()?.GetGameType())
            {
                case PegasusShared.GameType.GT_VS_FRIEND:
                case PegasusShared.GameType.GT_ARENA:
                case PegasusShared.GameType.GT_RANKED:
                case PegasusShared.GameType.GT_CASUAL:
                case PegasusShared.GameType.GT_TAVERNBRAWL:
                case PegasusShared.GameType.GT_BATTLEGROUNDS:
                case PegasusShared.GameType.GT_BATTLEGROUNDS_FRIENDLY:
                case PegasusShared.GameType.GT_BATTLEGROUNDS_DUO:
                case PegasusShared.GameType.GT_BATTLEGROUNDS_DUO_FRIENDLY:
                case PegasusShared.GameType.GT_UNDERGROUND_ARENA:
                    return true;
                default:
                    return false;
            }
        }

        // Timed Mercenaries matches share the speed and timer rules. Keep this separate
        // from IsInPvPGame, which also controls the opening announcements.
        internal static bool IsMercenariesVsPlayer()
        {
            if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.GAMEPLAY) return false;
            var gameType = GameMgr.Get()?.GetGameType();
            return gameType == PegasusShared.GameType.GT_MERCENARIES_PVP || gameType == PegasusShared.GameType.GT_MERCENARIES_FRIENDLY;
        }

        // The turn timer reaches 10 seconds
        internal static void OutputTimerIfNecessary(int seconds, int secondsBefore)
        {
            if (seconds < secondsBefore && seconds == 10)
            {
                var state = GameState.Get();
                if (state != null && !state.WasConcedeRequested() && !state.IsGameOverNowOrPending())
                {
                    OutputSecondsRemaining(seconds);
                }
            }
        }

        internal static void OutputSecondsRemaining(int seconds)
        {
            Ui.OutputNotification(Words.Format(WordKey.GAMEPLAY_N_SECONDS_REMAINING, seconds));
        }
    }
}
