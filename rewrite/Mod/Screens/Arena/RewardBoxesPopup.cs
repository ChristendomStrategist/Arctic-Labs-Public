using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;
using static RewardBoxesDisplay;

namespace HearthstoneAccess
{
    // Reward boxes, which the game flies in a page at a time (an Arena run's rewards, and others shown the same way):
    // how many there are, once they can be opened, then Right and Left through them and Enter to open one, which reads
    // what's in it. With all of them open, Enter goes on to the next page or closes them.
    internal class RewardBoxesPopup : IUiPopup
    {
        private static readonly RewardBoxesPopup s_instance = new RewardBoxesPopup();

        internal static RewardBoxesPopup Get() => s_instance;

        private RewardBoxesDisplay m_display;
        private readonly List<RewardBoxData> m_landed = new List<RewardBoxData>();
        private UiList<RewardBoxItem> m_boxes; // null until they can be opened

        // Whether these are the boxes shown last
        internal bool HasOpened(RewardBoxesDisplay display) => ReferenceEquals(display, m_display);

        // RewardBoxesDisplay.AnimateRewards: a page of boxes is on its way
        internal void OnBoxesComing(RewardBoxesDisplay display)
        {
            m_display = display;
            m_landed.Clear();
            m_boxes = null;
            Ui.ShowUI(this);
        }

        // RewardBoxesDisplay.RewardPackageOnComplete: a box landed
        internal void OnBoxLanded(RewardBoxesDisplay display, RewardBoxData box)
        {
            if (HasOpened(display))
            {
                m_landed.Add(box);
            }
        }

        // Every frame: the game lets the boxes be opened a moment after they landed (it starts listening to them then)
        internal void Watch()
        {
            if (m_display is null)
            {
                return;
            }
            if (m_display == null)
            {
                m_display = null; // the game has taken them away
                OnClosed();
                return;
            }
            if (m_boxes != null || m_landed.Count == 0)
            {
                return;
            }
            var rewards = m_display.Property<List<RewardData>>("CurrentPageRewards");
            if (m_landed.Count < rewards.Count || !m_landed.All(box => box.m_RewardPackage.HasEventListener(UIEventType.PRESS)))
            {
                return;
            }
            m_boxes = new UiList<RewardBoxItem>(this, m_landed.OrderBy(box => box.m_Index)
                .Select(box => new RewardBoxItem(this, box.m_RewardPackage, rewards[box.m_Index])).ToList());
            Ui.Output(this, Words.Format(WordKey.UI_REWARD_BOXES_DISPLAY_TITLE, m_boxes.Count));
            m_boxes.StartReading();
        }

        // The last page was closed
        internal void OnClosed()
        {
            m_landed.Clear();
            m_boxes = null;
            Ui.HideUI(this);
        }

        private bool AllOpen => m_boxes != null && m_boxes.Items.All(box => box.IsOpen);

        public void HandlePopupInput()
        {
            if (!KeyBinding.CONFIRM.IsPressed())
            {
                m_boxes?.HandlePopupInput();
                return;
            }
            if (m_boxes == null)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            if (AllOpen)
            {
                GoOn();
                return;
            }
            var box = m_boxes.GetItemBeingRead();
            if (!box.IsOpen)
            {
                box.Open();
                box.ReadAllLines();
                if (AllOpen)
                {
                    Ui.Output(this, GetPopupHelp());
                }
            }
        }

        // The button for the next page, the bonus loot or Done: the game listens to it once it has finished appearing
        private void GoOn()
        {
            foreach (var button in new[] { m_display.m_BonusLootNextButton, m_display.m_DoneButton })
            {
                if (button != null && button.HasEventListener(UIEventType.RELEASE))
                {
                    button.TriggerRelease();
                    return;
                }
            }
            Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
        }

        public string GetPopupHelp()
        {
            if (m_boxes == null)
            {
                return CommonWords.GLOBAL_PLEASE_WAIT;
            }
            return AllOpen ? Sayings.PRESS_ENTER_TO_CONTINUE : Words.Format(WordKey.UI_REWARD_BOXES_DISPLAY_HELP, KeyBinding.CONFIRM);
        }
    }
}
