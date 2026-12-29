using System;
using UnityEngine;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // The Arena (Screens/Arena): the draft and the deck editor, the legendary package popup and the reward boxes open
    // from these hooks; the main menu follows the game's own page, each frame (Frame). The hooks are optional: one a
    // game update breaks only loses what it opens.
    internal static class ArenaHooks
    {
        private static DraftScreen Draft(object display) => DraftScreen.Get().Attach(display as DraftDisplay);

        internal static void Register()
        {
            // DraftDisplay
            After("arena-choices-shown", (i, a, r) => Draft(i).OnChoicesShown());
            Before("arena-hero-clicked", (i, a) => Draft(i).OnHeroPicked());
            After("arena-edit-tray", (i, a, r) => Draft(i).OnEditorOpened());
            After("arena-landing", (i, a, r) => Ui.HideUI(Draft(i)));
            After("arena-midrun", (i, a, r) => Ui.HideUI(Draft(i)));
            After("arena-package-confirm", (i, a, r) => DraftPackagePopup.Get().OnShown(i as DraftDisplay, (int)a[0]));
            // PackageCardsPopup
            After("arena-package-hide", (i, a, r) => DraftPackagePopup.Get().OnHidden());

            // The Arena's first-time introductions are skipped (they can't be read): the coroutine checks these
            // options, so they're set before it runs. The game sets HAS_SEEN_FORGE itself right after.
            Before("arena-ftux", (i, a) =>
            {
                if (Ui.IsAccessibilityEnabled())
                {
                    Options.Get().SetBool(Option.HAS_SEEN_FORGE_REVAMP_UNDERGROUND, true);
                    Options.Get().SetBool(Option.HAS_SEEN_FORGE, true);
                }
            });

            // DraftManager.ShowArenaPopup_DualClass: skipped (a broken popup), straight on to the draft
            Hooks.Prefix("arena-dual-class", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("dual class popup", () => (a[0] as Action)?.Invoke());
                return true;
            });

            // RewardBoxesDisplay
            After("rewardboxes-animate", (i, a, r) => RewardBoxesPopup.Get().OnBoxesComing(i as RewardBoxesDisplay));
            After("rewardboxes-landed", (i, a, r) => RewardBoxesPopup.Get().OnBoxLanded(i as RewardBoxesDisplay, a[0] as RewardBoxesDisplay.RewardBoxData));
            // The button under the boxes: on the last page the game starts to fade them out
            After("rewardboxes-done", (i, a, r) =>
            {
                if (i.Field<bool>("m_hasFadedFullScreenEffectsOut"))
                {
                    RewardBoxesPopup.Get().OnClosed();
                }
            });
        }

        private static ArenaLandingPageManager s_pageShown, s_pageWaiting;
        private static float s_waitStart;

        // Every frame
        internal static void Frame()
        {
            var page = ArenaLandingPageManager.Get();
            if (page == null)
            {
                s_pageShown = null;
            }
            else if (page == s_pageShown)
            {
                ArenaScreen.Get().Watch();
            }
            else if (page.IsLoadingComplete() && CameraArrived(page))
            {
                s_pageShown = page;
                Ui.SetScreen(ArenaScreen.Get().Attach(page));
            }
            RewardBoxesPopup.Get().Watch();
        }

        // The page is ready to be used only when the camera has arrived (ArenaLandingPageManager.OnBoxFinishedAnim);
        // after 3 seconds it's read whatever the camera does
        private static bool CameraArrived(ArenaLandingPageManager page)
        {
            if (page != s_pageWaiting)
            {
                s_pageWaiting = page;
                s_waitStart = Time.realtimeSinceStartup;
            }
            return !GameUi.CameraMoving() || Time.realtimeSinceStartup - s_waitStart > 3f;
        }
    }
}
