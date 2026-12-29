using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // Mercenaries (Mod/Mercenaries: the village, the tavern collection, the bounty map, the tutorial popups and the
    // experience screen; battles are MatchPlay.Mercenaries), driven by the merc-* hooks in the game's Lettuce* classes
    // and a watch each frame. Each hook is optional.
    internal static class MercenariesHooks
    {
        private static bool On => MercenariesWords.IsSupportEnabled();

        private static MercenariesExperienceTwoScoop s_readExperience;

        // Experience screens already closed (each closes once)
        private static readonly HashSet<MercenariesExperienceTwoScoop> s_closedScoops = new HashSet<MercenariesExperienceTwoScoop>();

        internal static void Register()
        {
            // The bounty map (LettuceMapDisplay.Start)
            After("merc-map-start", (i, a, r) =>
            {
                if (On)
                {
                    MercenariesMapScreen.Get().OnMapDisplayStarted(i as LettuceMapDisplay);
                }
            });
            // The tavern collection, at the end of WaitUntilReady (a coroutine)
            DetailHooks.WrapCoroutine("merc-collection-ready", typeof(LettuceCollectionDisplay), "WaitUntilReady", null, null, (i, a) =>
            {
                if (On)
                {
                    MercenariesCollectionScreen.Get().OnCollectionReady(i as LettuceCollectionDisplay);
                }
                return null;
            }, null);

            // The search boxes of the lists of mercenaries and tasks: once the game has searched
            After("cm-search", (i, a, r) => MercenariesSearch.OnSearched(i as CollectionSearch));

            // The banner of a part of a battle's round
            After("merc-phase", (i, a, r) =>
            {
                if (On && MatchHooks.Active)
                {
                    MatchPlay.Get().OnMercenariesPhase(a[0] as string);
                }
            });

            MercenariesTutorialPopups.Register();
            MercenariesRewardPopup.Register();
            DetailHooks.AtCoroutineEnd("merc-pit-rating", typeof(LettuceTwoScoop), "PlayRatingChangeAnimation", (scoop, args) =>
            {
                if (On && MatchHooks.Active)
                    BattlegroundsHooks.ReadRatingChange(scoop.Field<int>("m_ratingChange"), scoop.Field<int>("m_newRating"));
            });

            // The experience each mercenary got after a fight
            After("merc-xp", (i, a, r) => ShowExperience(i as MercenariesExperienceTwoScoop));
            Hooks.Prefix("merc-xp-closed", (i, a) =>
            {
                var scoop = i as MercenariesExperienceTwoScoop;
                if (!Ui.IsAccessibilityEnabled() || !On || scoop == null)
                {
                    return false;
                }
                s_closedScoops.RemoveWhere(s => s == null);
                return !s_closedScoops.Add(scoop);
            });
        }

        // Reads the experience each mercenary got, and Enter closes the screen
        private static void ShowExperience(MercenariesExperienceTwoScoop scoop)
        {
            // The game calls Bind both from Initialize and when the root widget is ready.
            if (scoop == null || scoop == s_readExperience || !Ui.IsAccessibilityEnabled() || !On ||
                !scoop.Field<bool>("m_initialized"))
            {
                return;
            }
            List<string> lines = new List<string>();
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EXPERIENCE_GAINED", "Experience gained"));
            foreach (MercenaryExpRewardData reward in scoop.Field<List<MercenaryExpRewardData>>("m_mercenaryExpRewards") ?? new List<MercenaryExpRewardData>())
            {
                lines.Add(MercenariesWords.ExperienceGained(reward));
            }
            s_readExperience = scoop;
            EndScreen.Get().ShowOverlay(lines, delegate
            {
                Reflect.Call(scoop, "OnClosed");
                if (scoop != null)
                {
                    scoop.gameObject.SetActive(false);
                }
            });
        }

        private static SceneMgr.Mode s_scene;
        private static UnityEngine.Object s_opened;

        // Every frame: the page the game made for this scene becomes the screen once it has loaded
        internal static void Frame()
        {
            var scenes = SceneMgr.Get();
            if (scenes == null || !On)
            {
                return;
            }
            if (scenes.GetMode() != s_scene)
            {
                s_scene = scenes.GetMode();
                s_opened = null;
            }
            switch (s_scene)
            {
                case SceneMgr.Mode.LETTUCE_VILLAGE:
                    Open<Hearthstone.LettuceVillage>(village => village.VillageIsReady, village => MercenariesVillageScreen.Get().OnVillageReady(village));
                    break;
                case SceneMgr.Mode.LETTUCE_BOUNTY_BOARD when !scenes.IsTransitioning():
                    Open<LettuceBountyBoardDisplay>(board => board.m_initialized, board => Ui.SetScreen(MercenariesBountyScreen.Get().Attach(board)));
                    break;
                case SceneMgr.Mode.LETTUCE_BOUNTY_TEAM_SELECT when !scenes.IsTransitioning():
                    Open<LettuceBountyTeamSelectDisplay>(MercenariesTeamScreen.IsReady, teams => Ui.SetScreen(MercenariesTeamScreen.Get().Attach(teams)));
                    break;
                case SceneMgr.Mode.LETTUCE_PLAY when !scenes.IsTransitioning():
                    Open<LettucePlayDisplay>(MercenariesFightingPitScreen.IsReady, pvp => Ui.SetScreen(MercenariesFightingPitScreen.Get().Attach(pvp)));
                    break;
                case SceneMgr.Mode.LETTUCE_FRIENDLY when !scenes.IsTransitioning():
                    Open<LettuceFriendlyDisplay>(MercenariesFriendlyScreen.IsReady, friendly => Ui.SetScreen(MercenariesFriendlyScreen.Get().Attach(friendly)));
                    break;
            }
        }

        private static void Open<T>(Func<T, bool> isReady, Action<T> open) where T : UnityEngine.Object
        {
            var page = Live.Newest<T>();
            if (page != null && page != s_opened && isReady(page))
            {
                s_opened = page;
                open(page);
            }
        }
    }
}
