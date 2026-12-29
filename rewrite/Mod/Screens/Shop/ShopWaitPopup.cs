using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The popup while a deck is saved, renamed or made from a code (CollectionManagerSpinnerPopup): waiting, then
    // success or failure. Its words are fixed game strings (SetupPopupText, StartFailureState and StartTimeoutState).
    // Driven by DetailHooks.cs.
    internal class ShopWaitPopup : SpokenPopup
    {
        private static readonly ShopWaitPopup s_instance = new ShopWaitPopup();

        internal static ShopWaitPopup Get() => s_instance;

        private CollectionManagerSpinnerPopup m_target;

        internal ShopWaitPopup Attach(CollectionManagerSpinnerPopup target)
        {
            m_target = target;
            return this;
        }

        private string State => m_target?.Field<object>("m_currentState")?.ToString();

        // The OK button is up
        private bool Finished => State == "Success" || State == "Failure" || State == "Timeout";

        internal void OnWaiting()
        {
            Forget();
            Say(GameStrings.Get("GLUE_COLLECTION_SPINNER_WAITING"));
        }

        internal void OnSuccess()
        {
            Forget();
            Say(GameStrings.Get("GLUE_COLLECTION_SPINNER_SUCCESS_HEADLINE"));
            Say(Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM));
        }

        internal void OnFailure()
        {
            Forget();
            Say(GameStrings.Get("GLUE_COLLECTION_SPINNER_FAIL_HEADLINE"));
            Say(GameStrings.Get(State == "Timeout" ? "GLUE_COLLECTION_SPINNER_TIMEOUT_BODY" : "GLUE_COLLECTION_SPINNER_FAIL_BODY"));
            Say(Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM));
        }

        public override void HandlePopupInput()
        {
            if (Finished && KeyBinding.CONFIRM.IsPressed())
            {
                m_target.m_okButton.TriggerRelease();
            }
        }

        public override string GetPopupHelp()
        {
            return Finished ? Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM) : CommonWords.GLOBAL_LOADING;
        }
    }
}
