using System;
using UnityEngine;

namespace HearthstoneAccess
{
    class MassOpenPrompt
    {
        private static int s_maxQuantity;

        public delegate void OnValidInputSubmittedDelegate(int qty);

        private static OnValidInputSubmittedDelegate s_onValidInputSubmitted;

        private static Action s_onInputCanceled;

        public static void OnInputUpdated(string input)
        {
            Ui.Output(PackOpeningScreen.Get(), input);
        }

        public static void onInputSubmitted(string input)
        {
            var submitted = s_onValidInputSubmitted;
            var canceled = s_onInputCanceled;
            s_onValidInputSubmitted = null;
            s_onInputCanceled = null;
            if (submitted == null)
            {
                return;
            }
            if (int.TryParse(input, out var quantity))
            {
                if (quantity > 1 && quantity <= s_maxQuantity)
                {
                    submitted(quantity);
                    return;
                }
            }

            Ui.Output(PackOpeningScreen.Get(), Words.Format(WordKey.MASS_PACK_OPENING_QUANTITY_PROMPT_ERROR, 2, s_maxQuantity));
            canceled?.Invoke();
        }

        public static void OnInputCanceled(bool unused, GameObject unused2)
        {
            var canceled = s_onInputCanceled;
            s_onValidInputSubmitted = null;
            s_onInputCanceled = null;
            canceled?.Invoke();
        }

        public static void show(int maxQuantity, OnValidInputSubmittedDelegate onValidInputSubmitted, Action onInputCanceled)
        {
            s_maxQuantity = maxQuantity;
            s_onValidInputSubmitted = onValidInputSubmitted;
            s_onInputCanceled = onInputCanceled;

            var parms = new UniversalInputManager.TextInputParams
            {
                m_canceledCallback = OnInputCanceled,
                m_completedCallback = onInputSubmitted,
                m_maxCharacters = maxQuantity.ToString().Length,
                m_number = true,
                m_owner = PackOpening.Get().gameObject,
                m_rect = new Rect(0, 0, Screen.width, Screen.height),
                m_updatedCallback = OnInputUpdated
            };

            UniversalInputManager.Get().UseTextInput(parms);
            Ui.AllowTextInput();
            Ui.Output(PackOpeningScreen.Get(), Words.Format(WordKey.MASS_PACK_OPENING_QUANTITY_PROMPT, 2, s_maxQuantity));
        }
    }
}
