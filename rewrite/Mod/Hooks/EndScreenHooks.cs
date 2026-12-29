using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using PegasusUtil;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // After a game: the hero XP bar (its level-up, and "press Enter to continue" once the bar has finished), the reward
    // track XP popup (quest XP, XP gained, level-ups) and skipping the fixed rewards popup, which can't be read.
    // Optional end-* hooks.
    internal static class EndScreenHooks
    {
        // Not on the Lich King's victory screens: Enter does nothing there until their lines have played, and
        // IccFinale says it then
        private static void SignalEnterToContinue()
        {
            if (!IccFinale.WaitsForLines(EndGameScreen.Get()))
            {
                Ui.Output(EndScreen.Get(), Sayings.PRESS_ENTER_TO_CONTINUE);
            }
        }

        // HeroXPBar: the end screen's own bar (others aren't read)
        private static bool IsEndScreenBar(object bar)
        {
            var twoScoop = EndGameScreen.Get()?.m_twoScoop;
            return bar != null && twoScoop != null && ReferenceEquals(twoScoop.Field<HeroXPBar>("m_xpBar"), bar);
        }

        private class XpState
        {
            internal int CurLevel;
            internal int IntroXpGained;
        }

        private static readonly ConditionalWeakTable<QuestXpReward, XpState> s_xp = new ConditionalWeakTable<QuestXpReward, XpState>();

        private static XpState StateFor(QuestXpReward reward) => s_xp.Of(reward, r => new XpState());

        // The pet's name when the bar is the pet's experience (QuestXpReward.Initialize, RewardTrackType.PET), else null
        private static string PetOfTrack(RewardTrackDataModel model)
        {
            if (model.RewardTrackType != Assets.Global.RewardTrackType.PET || model.PetId <= 0)
            {
                return null;
            }
            var record = GameDbf.Pet.GetRecord(model.PetId);
            string name = record == null ? null : (string)record.Name;
            return string.IsNullOrEmpty(name) ? null : name;
        }

        internal static void Register()
        {
            // EndGameTwoScoop.Show: "press Enter to continue" is said there only when there's no XP bar to animate (the
            // bar says it once it's done), and not at all for tutorials, spectating or when no bar is wanted. Without the
            // bar's hook, it's always said there.
            if (Hooks.IsInstalled("end-xp-bar")) MatchHooks.TwoScoopSpeaks = twoScoop =>
            {
                var mgr = GameMgr.Get();
                if (mgr.IsTraditionalTutorial() || mgr.IsSpectator())
                {
                    return false;
                }
                return twoScoop.Field<HeroXPBar>("m_xpBar") == null;
            };

            // How far the game brought the Journey's quest. It stays until it's clicked, over the end screen, and the end
            // screen goes on when it's gone.
            After("end-journey", (i, a, r) =>
            {
                var toast = (SpjMissionToast.SpjStateUpdate)a[0];
                EndScreen.Get().ShowOverlay(StoryQuests.News(toast.NewState, toast.StatToUse), SpjMissionToast.HideSpjMissionToast);
            });

            After("end-xp-bar", (i, a, r) =>
            {
                if (!MatchHooks.Active || !IsEndScreenBar(i))
                {
                    return;
                }
                var heroLevel = a[0] as NetCache.HeroLevel;
                if (heroLevel == null)
                {
                    SignalEnterToContinue();
                    return;
                }
                if ((i as HeroXPBar).m_isAnimated && heroLevel.PrevLevel != null)
                {
                    if (heroLevel.PrevLevel.IsMaxLevel())
                    {
                        SignalEnterToContinue();
                    }
                    // Otherwise the bar animates (AnimateBar)
                    return;
                }
                SignalEnterToContinue();
            });
            After("end-xp-animate", (i, a, r) =>
            {
                var prev = a[0] as NetCache.HeroLevel.LevelInfo;
                var curr = a[1] as NetCache.HeroLevel.LevelInfo;
                if (MatchHooks.Active && IsEndScreenBar(i) && prev != null && curr != null && prev.Level >= curr.Level)
                {
                    SignalEnterToContinue();
                }
            });
            // AnimatePostLevelUpXp (a coroutine) calls the end screen's PlayLevelUpEffect, then it's said
            After("end-level-up", (i, a, r) =>
            {
                var bar = i.Field<HeroXPBar>("m_xpBar");
                var level = bar?.Field<NetCache.HeroLevel>("m_heroLevel")?.CurrentLevel;
                if (MatchHooks.Active && level != null)
                {
                    Ui.Output(EndScreen.Get(), Words.Format(WordKey.SCREEN_END_GAME_SCREEN_HERO_LEVEL_UP, level.Level));
                    SignalEnterToContinue();
                }
            });

            // The ranked stars screen (RankChangeTwoScoop_NEW)
            Before("end-rank-finished", (i, a) => RankChange.For(i as RankChangeTwoScoop_NEW).ReadCurrentRank());
            Before("end-rank-up", (i, a) => RankChange.For(i as RankChangeTwoScoop_NEW).ReadStars());
            Before("end-rank-down", (i, a) => RankChange.For(i as RankChangeTwoScoop_NEW).ReadStars());
            Before("end-rank-stars", (i, a) => RankChange.For(i as RankChangeTwoScoop_NEW).ReadStarChange((bool)a[0], (bool)a[1]));
            After("end-rank-stars", (i, a, r) =>
            {
                var rank = RankChange.For(i as RankChangeTwoScoop_NEW);
                if (rank.StarsUnchanged)
                {
                    rank.ReadCurrentRank();
                }
            });
            Before("end-rank-hide", (i, a) => EndScreen.Get().ClearLines());
            After("end-rank-hide", (i, a, r) =>
            {
                if (i.Field<bool>("m_isRankChangeCheat"))
                {
                    EndScreen.Get().OnDebugEndGameScreenHide();
                }
            });
            After("end-rank-debug", (i, a, r) => EndScreen.Get().OnDebugEndGameScreen((i as RankChangeTwoScoop_NEW).m_debugClickCatcher));

            // Reward scrolls
            Before("end-scroll-show", (i, a) => RewardScrollPopup.Read(i as RewardScroll));
            Before("end-scroll-hide", (i, a) => RewardScrollPopup.Hide(i as RewardScroll));
            Before("end-scroll-destroy", (i, a) => RewardScrollPopup.Hide(i as RewardScroll));

            // A rewards track that ended with rewards left on it
            After("end-roll-show", (i, a, r) => ForgottenRewardsPopup.Get().OnShown(i as RewardTrackSeasonRoll));
            After("end-roll-choose", (i, a, r) => ForgottenRewardsPopup.Get().OnChoosing(i as RewardTrackSeasonRoll));
            Before("end-roll-hide", (i, a) => ForgottenRewardsPopup.Get().OnHidden());

            // The ranked card back progress after a game
            After("end-cardback-shown", (i, a, r) => CardBackProgress.Read(i as RankedCardBackProgressDisplay));
            After("end-cardback-hide", (i, a, r) =>
            {
                if (i.Field<bool>("m_isDebugShow"))
                {
                    EndScreen.Get().OnDebugEndGameScreenHide();
                }
            });
            After("end-cardback-debug", (i, a, r) => EndScreen.Get().OnDebugEndGameScreen((i as RankedCardBackProgressDisplay).m_debugClickCatcher));

            // The fixed rewards popup is skipped (it can't be read)
            Hooks.Prefix("end-fixed-rewards", (i, a) => Ui.IsAccessibilityEnabled());

            // The reward track XP popup
            Before("end-track-xp-init", (i, a) =>
            {
                if (i is QuestXpReward reward && a[0] is IEnumerable<RewardTrackXpChange> changes)
                {
                    StateFor(reward).CurLevel = changes.FirstOrDefault()?.PrevLevel ?? 0;
                }
            });
            Before("end-track-xp-quest", (i, a) =>
            {
                var quest = i.Field<Widget>("m_questTileWidget")?.GetDataModel<QuestDataModel>();
                if (quest != null)
                {
                    Ui.OutputNotification(Words.Format(WordKey.UI_TRACK_REWARD_XP_GAIN_FROM_QUEST, quest.RewardTrackXp));
                    Ui.OutputNotification(quest.Description);
                }
            });
            Before("end-track-xp-intro", (i, a) =>
            {
                if (i is QuestXpReward reward)
                {
                    StateFor(reward).IntroXpGained = (int)(Reflect.Call(reward, "CalculateIntroXpGained") ?? 0);
                }
            });
            Before("end-track-xp-finished", (i, a) =>
            {
                if (!(i is QuestXpReward reward))
                {
                    return;
                }
                var state = StateFor(reward);
                var model = reward.Field<RewardTrackDataModel>("m_dataModel");
                if (model == null)
                {
                    return;
                }
                // The same bar shows your pet's experience after a match: then it's the pet that levels up, in the
                // game's words for that ("Mr. Whiskers has reached Level 3")
                string pet = PetOfTrack(model);
                if (state.CurLevel < model.Level)
                {
                    Ui.OutputNotification(pet != null ? GameStrings.Format("GLUE_PET_REWARD_LEVELUP", pet, model.Level) : Words.Format(WordKey.UI_TRACK_REWARD_LEVEL_UP, model.Level));
                }
                if (state.IntroXpGained > 0)
                {
                    Ui.OutputNotification(pet != null ? Text.Get("ACCESSIBILITY_REWRITE_PET_XP_GAIN", "{0} gained {1} experience", pet, state.IntroXpGained) : Words.Format(WordKey.UI_TRACK_REWARD_XP_GAIN, state.IntroXpGained));
                    state.IntroXpGained = 0;
                }
                state.CurLevel = model.Level;
            });
        }
    }
}
