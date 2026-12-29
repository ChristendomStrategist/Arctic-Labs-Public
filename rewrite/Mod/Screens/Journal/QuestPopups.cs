using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.InGameMessage;
using Hearthstone.InGameMessage.UI;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;

// What the game shows by itself about quests and achievements, and its news messages. MenuHooks.cs drives them.
namespace HearthstoneAccess
{
    using QuestProgressToast = Hearthstone.Progression.QuestProgressToast; // not the older quests' class of the same name

    // The daily or weekly quests, shown at the main menu when there are new ones (QuestNotificationPopup)
    internal class QuestNewsPopup : IUiPopup
    {
        private static readonly ConditionalWeakTable<QuestNotificationPopup, QuestNewsPopup> s_popups = new ConditionalWeakTable<QuestNotificationPopup, QuestNewsPopup>();

        internal static QuestNewsPopup For(QuestNotificationPopup popup) => s_popups.Of(popup, shown => new QuestNewsPopup(shown));

        private readonly QuestNotificationPopup m_popup;
        private QuestListDataModel m_quests;
        private bool m_weekly;
        private UiList<QuestItem> m_list;

        private QuestNewsPopup(QuestNotificationPopup popup)
        {
            m_popup = popup;
        }

        // Before the game leaves out the quests that don't fit on its one row
        internal void OnInitialize(QuestListDataModel quests)
        {
            m_quests = quests;
            m_weekly = quests != null && quests.Quests.Count > 0 && quests.Quests.All(quest => quest.PoolType == QuestPool.QuestPoolType.WEEKLY);
        }

        internal void ReadPopup()
        {
            if (m_quests == null)
            {
                return;
            }
            Ui.ShowUI(this);
            Ui.Output(this, CommonWords.UI_POPUP, true);
            Ui.Output(this, GameStrings.Get(m_weekly ? "GLOBAL_PROGRESSION_WEEKLY_QUESTS_POPUP_TITLE" : "GLOBAL_PROGRESSION_DAILY_QUESTS_POPUP_TITLE"));
            m_list = new UiList<QuestItem>(this, m_quests.Quests.Select(quest => new QuestItem(this, quest)).ToList());
            m_list.StartReading();
        }

        internal void OnHidden()
        {
            Ui.HideUI(this);
        }

        public void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                GameUi.Send(m_popup.Field<WidgetTemplate>("m_widget"), "CODE_HIDE");
            }
            else
            {
                m_list?.HandlePopupInput();
            }
        }

        public string GetPopupHelp()
        {
            return SpokenText.CombineSentences(Words.Get(WordKey.UI_QUEST_NOTIFICATION_POPUP_HELP), Sayings.PRESS_ENTER_TO_CONTINUE);
        }
    }

    // The messages that come up by themselves during a match
    internal static class Toasts
    {
        internal static void ReadQuestToast(QuestProgressToast toast)
        {
            var quest = toast.Field<WidgetTemplate>("m_toast")?.GetDataModel<QuestDataModel>();
            if (quest != null && quest.Quota > 0)
            {
                Ui.OutputNotification(Words.Get(WordKey.TOAST_QUEST_PROGRESS_TOAST_TITLE));
                Ui.OutputNotification(quest.Description);
                Ui.OutputNotification(QuestItem.GetProgress(quest));
            }
        }

        // An achievement, the tier of one that was reached, or how many more there are (tier -1: AchievementToast)
        internal static void ReadAchievementToast(AchievementToast toast)
        {
            var achievement = toast.Field<WidgetTemplate>("m_toast")?.GetDataModel<AchievementDataModel>();
            if (achievement == null)
            {
                return;
            }
            var text = achievement.Tier == 1 && achievement.NextTierID == 0 ? GameStrings.Format("GLUE_PROGRESSION_ACHIEVEMENT_TOAST", achievement.Name)
                : achievement.Tier == -1 ? GameStrings.Format("GLUE_PROGRESSION_ACHIEVEMENT_TOAST_AND_X_MORE", achievement.Name)
                : GameStrings.Format("GLUE_PROGRESSION_ACHIEVEMENT_TOAST_TIER", achievement.Name, achievement.Tier);
            Ui.Output(null, text);
        }
    }

    // The game's news messages (MessagePopupDisplay). Enter still advances, with the optional action below it.
    internal class MessagePopup : SpokenPopup
    {
        private static readonly MessagePopup s_instance = new MessagePopup();

        internal static MessagePopup Get() => s_instance;

        private MessageModal m_modal;
        private List<MessageUIData> m_messages;
        private int m_index;

        internal void ReadMessages(MessageModal modal, List<MessageUIData> messages)
        {
            if (messages == null || messages.Count == 0)
            {
                return;
            }
            m_modal = modal;
            m_messages = messages;
            m_index = 0;
            ReadMessage();
        }

        internal void OnClosed()
        {
            m_messages = null;
            m_modal = null;
            Menu = null;
            Forget();
            Ui.HideUI(this);
        }

        private void ReadMessage()
        {
            var modal = m_modal;
            var message = m_messages[m_index];
            Open();
            if (m_messages.Count > 1)
                Say(Text.Get("ACCESSIBILITY_REWRITE_NEWS_PAGE", "Message {0} of {1}", m_index + 1, m_messages.Count));
            foreach (var line in Lines(message?.MessageData)) Say(line);

            Menu = new UiMenu(this, "", modal.OnClosePressed);
            bool more = m_index + 1 < m_messages.Count;
            if (more) Menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_NEWS_NEXT", "Next message"), () => Turn(1));
            else Menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_CLOSE"), modal.OnClosePressed);
            if (message?.LayoutType == MessageLayoutType.SHOP)
            {
                Menu.AddOption(GameStrings.Get("GLUE_INGAME_MESSAGING_SEE_IN_SHOP"), () => modal.OnEventMessage("ShopButtonPressed"));
            }
            else
            {
                string link = Address(message?.MessageData);
                if (!string.IsNullOrWhiteSpace(link))
                {
                    if (DeepLinkManager.TryParseUri(link, out var destination))
                        Menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_NEWS_VISIT", "Open in Hearthstone"), () =>
                        {
                            modal.OnEventMessage("OPEN_URL");
                            DeepLinkManager.ExecuteDeepLink(destination, DeepLinkManager.DeepLinkSource.IN_GAME_MESSAGE, 0);
                            modal.OnClosePressed();
                        });
                    else if (Uri.TryCreate(link, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp))
                        Menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_NEWS_BROWSER", "Open {0} in your browser", url.Host), () =>
                        {
                            modal.OnEventMessage("OPEN_URL");
                            UnityEngine.Application.OpenURL(url.AbsoluteUri);
                            modal.OnClosePressed();
                        });
                }
            }
            if (m_index > 0) Menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_NEWS_PREVIOUS", "Previous message"), () => Turn(-1));
            if (more) Menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_CLOSE"), modal.OnClosePressed);
            Menu.StartReading();
        }

        private static string Address(IMessageContent message)
        {
            switch (message)
            {
                case TextMessageContent text when text.ImageType != "external_shop": return text.Url;
                case LaunchMessageContent launch: return launch.Url;
                case ChangeMessageContent change: return change.Url;
                case MercenaryMessageContent mercs: return mercs.Url;
                case MercenaryMessageBountyContent bounty: return bounty.Url;
                default: return null;
            }
        }

        public override void HandlePopupInput()
        {
            if (m_modal == null || m_messages == null || m_messages.Count == 0)
            {
                OnClosed();
                return;
            }
            if (KeyBinding.READ_NEXT_ITEM.IsPressed()) Turn(1);
            else if (KeyBinding.READ_PREV_ITEM.IsPressed()) Turn(-1);
            else base.HandlePopupInput();
        }

        private void Turn(int step)
        {
            if (m_modal == null || m_messages == null) return;
            var modal = m_modal;
            int next = m_index + step;
            if (next < 0 || next >= m_messages.Count) return;
            try
            {
                modal.OnEventMessage(step > 0 ? "NextButtonPressed" : "PreviousButtonPressed");
            }
            catch (ArgumentOutOfRangeException) when (modal.Field<int>("m_currentMessageIndex") == next)
            {
                // The page can already have moved when drawing its arrows fails. Never send the event twice.
                ModLog.Info("News changed page before its controls finished loading.");
            }
            if (m_modal != modal || m_messages == null || next >= m_messages.Count) return;
            m_index = next;
            ReadMessage();
        }

        // The message's title and text, then the cards and so on it shows (the ones that changed, for example)
        private static List<string> Lines(IMessageContent message)
        {
            if (message == null)
            {
                return new List<string>();
            }
            var lines = new List<string> { message.Title };
            var shown = new List<string>();
            switch (message)
            {
                case TextMessageContent text:
                    lines.Add(text.TextBody);
                    AddNames(text.DisplayItems, item => NameOf(item.ItemType, item.ItemId));
                    break;
                case LaunchMessageContent launch:
                    lines.Add(launch.TextBody);
                    break;
                case ShopMessageContent shop:
                    lines.Add(shop.TextBody);
                    break;
                case ChangeMessageContent change:
                    lines.Add(change.BodyText);
                    AddNames(change.ChangeItems, item => NameOf(item.ItemType, item.ItemId));
                    break;
                case MercenaryMessageContent mercenaries:
                    lines.Add(mercenaries.BodyText);
                    AddNames(mercenaries.Items, item => NameOf(item.ItemType, item.ItemId));
                    break;
                case MercenaryMessageBountyContent bounties:
                    lines.Add(bounties.BodyText);
                    AddNames(bounties.Items, item => NameOf(item.ItemType, item.ItemId.ToString()));
                    break;
            }
            lines.Add(SpokenText.HumanizeList(shown.Where(name => !string.IsNullOrEmpty(name)).ToList()));
            return lines.FindAll(line => !string.IsNullOrEmpty(line));

            // (A message can come without any)
            void AddNames<T>(List<T> items, Func<T, string> name) => shown.AddRange((items ?? new List<T>()).Select(name));
        }

        private static string NameOf(InGameMessageItemDisplayContent.ItemType type, string id)
        {
            switch (type)
            {
                case InGameMessageItemDisplayContent.ItemType.Merc:
                    return int.TryParse(id, out var mercenary) ? GameDbf.LettuceMercenary.GetRecord(mercenary)?.MercenaryArtVariations.FirstOrDefault()?.CardRecord?.Name?.GetString() : null;
                case InGameMessageItemDisplayContent.ItemType.Bounty:
                    return int.TryParse(id, out var boss) ? GameDbf.Card.GetRecord(boss)?.Name?.GetString() : null;
                default:
                    return DefLoader.Get().GetEntityDef(id)?.GetName();
            }
        }
    }
}
