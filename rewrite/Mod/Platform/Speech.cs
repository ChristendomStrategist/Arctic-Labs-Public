using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Platform
{
    // The mod's speech: every utterance logged, then delivered by MacSpeech.
    internal sealed class Speech : ISpeech
    {
        internal static readonly Speech Instance = new Speech();

        private string m_lastFrameText;
        private int m_lastFrame = -1;

        public void Say(string text, bool interrupt)
        {
            Output(text, interrupt);
        }

        // Says it; false when there was nothing to say or the voice didn't take it (the speech queue doesn't wait then)
        internal bool Output(string text, bool interrupt)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            // Two subsystems saying the same thing in the same frame: say it once (ARCHITECTURE.md section 12)
            int frame = UnityEngine.Time.frameCount;
            if (frame == m_lastFrame && text == m_lastFrameText)
            {
                ModLog.Debug("duplicate dropped: " + text);
                return true;
            }
            m_lastFrame = frame;
            m_lastFrameText = text;
            ModLog.Speech(text, interrupt);
            try
            {
                return MacSpeech.Output(text, interrupt);
            }
            catch (Exception e)
            {
                ModLog.Error("speech failed: " + e.Message);
                return false;
            }
        }
    }

    internal sealed class UnityClock : IClock
    {
        internal static readonly UnityClock Instance = new UnityClock();
        public float Now => UnityEngine.Time.realtimeSinceStartup;
    }
}
