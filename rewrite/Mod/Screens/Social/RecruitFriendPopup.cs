using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Recruit A Friend (RAFFrame, from the social menu): what you earn, your recruits and their levels when you have
    // some, the rewards, Recruit Friends (the link to share, with Copy) and How it works (RAFInfo). Everything comes
    // from RAFManager's data and the game's words. Driven by the raf-* hooks (MenuHooks.cs). The recruits' BattleTags
    // are said, never logged.
    internal class RecruitFriendPopup : IUiPopup
    {
        private static readonly RecruitFriendPopup s_instance = new RecruitFriendPopup();

        internal static RecruitFriendPopup Get() => s_instance;

        // The level a recruit reaches for its chest to open (RAFFrame.SetProgressData)
        private const int RewardLevel = 20;

        private RAFFrame m_frame;
        private UiMenu m_menu;
        private int m_mainIndex; // where the frame's own menu was when the link or the info opened

        internal void OnShown(RAFFrame frame)
        {
            m_frame = frame;
            m_mainIndex = 0;
            ReadMainMenu(true);
        }

        internal void OnHidden(RAFFrame frame)
        {
            if (frame == m_frame)
            {
                m_frame = null;
                Ui.HideUI(this);
            }
        }

        private void ReadMainMenu(bool fromTop)
        {
            if (m_frame == null)
            {
                return;
            }
            var manager = RAFManager.Get();
            uint total = manager.GetTotalRecruitCount();
            var title = GameStrings.Get(total > 0 ? "GLUE_RAF_PROGRESS_FRAME_PROGRESS_TITLE" : "GLUE_RAF_HERO_FRAME_TITLE");
            var frame = m_frame;
            m_menu = new UiMenu(this, title, () => Reflect.Call(frame, "Hide", true), true);
            if (total == 0)
            {
                AddLines(GameStrings.Get("GLUE_RAF_HERO_FRAME_TEXT"));
            }
            else
            {
                var recruits = TopRecruits();
                for (int i = 0; i < recruits.Count; i++)
                {
                    int index = i;
                    AddInfo(() => RecruitLine(index));
                }
                // The others beyond the ones shown (RAFFrame.SetProgressData)
                if (total > recruits.Count && total > 5)
                {
                    int others = (int)(total - 5);
                    AddInfo(GameStrings.Format("GLUE_RAF_PROGRESS_FRAME_RECRUIT_COUNT", others, others));
                }
                AddRewards(recruits);
            }
            m_menu.AddOption(GameStrings.Get("GLUE_RAF_RECRUIT_BUTTON"), Recruit);
            m_menu.AddOption(GameStrings.Get("GLUE_RAF_INFO_HEADLINE"), () =>
            {
                m_mainIndex = m_menu.GetIndex();
                frame.m_infoButton.TriggerRelease();
            });
            Ui.ShowUI(this);
            if (fromTop)
            {
                m_menu.StartReading();
            }
            else
            {
                m_menu.SetIndex(System.Math.Min(m_mainIndex, m_menu.GetNumItems() - 1));
                m_menu.ReadCurrentOption();
            }
        }

        // A line to read, which Enter reads again
        private void AddInfo(string text)
        {
            var menu = m_menu;
            menu.AddOption(text, menu.ReadCurrentOption);
        }

        private void AddInfo(UiMenu.GetTextDelegate text)
        {
            var menu = m_menu;
            menu.AddOption(text, menu.ReadCurrentOption);
        }

        // Each paragraph of the game's text as a line of its own
        private void AddLines(string text)
        {
            foreach (var line in (text ?? "").Split('\n'))
            {
                if (line.Trim().Length > 0)
                {
                    AddInfo(line.Trim());
                }
            }
        }

        private static List<RAFManager.RecruitData> TopRecruits() => RAFManager.Get().Field<List<RAFManager.RecruitData>>("m_topRecruits") ?? new List<RAFManager.RecruitData>();

        // A recruit's BattleTag (the game's "Player" until it's known) and level, as their bar shows them
        private static string RecruitLine(int index)
        {
            var recruits = TopRecruits();
            if (index >= recruits.Count)
            {
                return "";
            }
            var recruit = recruits[index];
            var name = recruit.m_recruitBattleTag ?? GameStrings.Get("GLOBAL_PLAYER_PLAYER");
            return Text.Get("ACCESSIBILITY_REWRITE_RAF_RECRUIT", "{0}, level {1}", name, (int)recruit.m_recruit.Progress);
        }

        // The chests: the hero's first, then the packs, each opened by the recruit beside it reaching level 20
        private void AddRewards(List<RAFManager.RecruitData> recruits)
        {
            int chests = m_frame.m_chestList?.Count ?? 0;
            if (chests == 0)
            {
                return;
            }
            bool heroEarned = IsEarned(recruits, 0);
            AddInfo(GameStrings.Get(heroEarned ? "GLUE_RAF_HERO_TOOLTIP_REDEEMED_TITLE" : "GLUE_RAF_HERO_TOOLTIP_TITLE"));
            int packs = chests - 1;
            if (packs > 0)
            {
                int earned = 0;
                for (int i = 1; i < chests; i++)
                {
                    if (IsEarned(recruits, i))
                    {
                        earned++;
                    }
                }
                var line = GameStrings.Get(earned > 0 ? "GLUE_RAF_PACK_TOOLTIP_REDEEMED_TITLE" : "GLUE_RAF_PACK_TOOLTIP_TITLE");
                AddInfo(line + " " + Text.Get("ACCESSIBILITY_REWRITE_RAF_PACKS_EARNED", "{0} of {1} packs earned", earned, packs));
            }
        }

        private static bool IsEarned(List<RAFManager.RecruitData> recruits, int chest) => chest < recruits.Count && (int)recruits[chest].m_recruit.Progress >= RewardLevel;

        // The game's Recruit Friends button. The first time, the game asks Battle.net for the link and shows it when it
        // comes.
        private void Recruit()
        {
            bool known = RAFManager.Get().Field<string>("m_rafDisplayURL") != null;
            m_mainIndex = m_menu.GetIndex();
            m_frame.m_recruitFriendsButton.TriggerRelease();
            if (!known)
            {
                Ui.Output(this, CommonWords.GLOBAL_LOADING);
            }
        }

        // ---- The link to share (RAFLinkFrame)

        internal void OnLinkShown(RAFLinkFrame link)
        {
            if (m_frame == null || link == null)
            {
                return;
            }
            m_menu = new UiMenu(this, GameStrings.Get("GLUE_RAF_URL_TITLE"), link.Hide, true);
            var url = RAFManager.Get().Field<string>("m_rafDisplayURL");
            if (!string.IsNullOrEmpty(url))
            {
                AddInfo(url);
            }
            m_menu.AddOption(GameStrings.Get("GLUE_RAF_URL_BUTTON"), link.m_copyButton.TriggerRelease);
            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        // ---- How it works (RAFInfo)

        internal void OnInfoShown(RAFInfo info)
        {
            if (m_frame == null || info == null)
            {
                return;
            }
            m_menu = new UiMenu(this, GameStrings.Get("GLUE_RAF_INFO_HEADLINE"), info.m_cancelButton.TriggerRelease, true);
            AddLines(GameStrings.Get("GLUE_RAF_INFO_BODY"));
            m_menu.AddOption(GameStrings.Get("GLUE_RAF_INFO_MORE_INFO_BUTTON"), info.m_okayButton.TriggerRelease);
            m_menu.AddOption(GameStrings.Get("GLUE_RAF_INFO_GOT_IT_BUTTON"), info.m_cancelButton.TriggerRelease);
            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        // The link or the info has closed: back to the frame, where it was
        internal void OnPartHidden()
        {
            if (m_frame != null && m_frame.IsShown())
            {
                ReadMainMenu(false);
            }
        }

        public void HandlePopupInput() => m_menu?.HandlePopupInput();

        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
