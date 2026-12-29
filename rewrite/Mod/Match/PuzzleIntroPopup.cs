using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A Puzzle Lab puzzle's opening panel (BOTA_MissionEntity.DoGameSpecificPostIntroActions): the kind of puzzle, its
    // goal and how far along the puzzles you are, which the game waits on until its Confirm button is pressed. It
    // comes again when a puzzle is restarted from the game menu.
    internal class PuzzleIntroPopup : SpokenPopup
    {
        private static readonly PuzzleIntroPopup s_instance = new PuzzleIntroPopup();

        internal static PuzzleIntroPopup Get() => s_instance;

        private PuzzleProgressUI m_wordsOf; // the panel whose words these are
        private string m_words;

        // PuzzleProgressUI.UpdateNameAndText: the kind of puzzle and its goal, from the puzzle card
        // (BOTA_MissionEntity.LookUpPuzzleInfoFromFutureTaskLists)
        internal void OnWords(PuzzleProgressUI panel, string name, string goal)
        {
            m_wordsOf = panel;
            m_words = SpokenText.CombineSentences(name ?? "", goal ?? "");
        }

        // PuzzleProgressUI.UpdateProgressValues, just after: the panel has its words. Confirm is set up just after. The
        // progress is said as a quest's is.
        internal void OnShown(PuzzleProgressUI panel, int progress, int total)
        {
            if (panel == null || GameMgr.Get().IsSpectator())
            {
                return; // the game takes no Confirm from a spectator
            }
            string words = ReferenceEquals(panel, m_wordsOf) ? m_words : "";
            ModLog.Detail($"puzzle {progress} of {total}: {words}");
            Menu = new UiMenu(this, null, null);
            Menu.AddOption(GameStrings.Get("GLOBAL_CONFIRM"), Confirm);
            Forget();
            Ui.ShowUI(this);
            Say(SpokenText.CombineSentences(words, Words.Format(WordKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, progress, total)));
            Menu.StartReading(readMenuName: false);
        }

        private void Confirm()
        {
            var confirm = GameState.Get()?.GetGameEntity()?.Field<NormalButton>("m_confirmButton");
            if (!GameUi.IsOn(confirm))
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            Ui.HideUI(this);
            confirm.TriggerRelease();
        }

        public override void HandlePopupInput()
        {
            // The game went on without it (a concede during the panel)
            var game = GameState.Get()?.GetGameEntity();
            if (game == null || game.Field<bool>("m_confirmButtonPressed") || GameState.Get().IsGameOver())
            {
                Ui.HideUI(this);
                return;
            }
            base.HandlePopupInput();
        }
    }
}
