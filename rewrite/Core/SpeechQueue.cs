using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // One thing to say, and how long the game waits for it. Match narration waits for about as long as the text takes
    // to hear at the game speed (characters a second), so the game doesn't run ahead of it; menus and messages don't
    // wait.
    public sealed class QueuedSpeech
    {
        private readonly SpeechQueue m_queue;
        private readonly Action m_onStart;
        private readonly Action m_onEnd;
        private readonly bool m_interrupt;
        private readonly bool m_wait;
        private readonly bool m_narration;
        private string m_text;
        private float m_playTimeMs;
        private float m_startedAt;
        private bool m_playing;
        private bool m_ended;

        // The frame it was queued in: a key pressed in that frame doesn't cut it (SpeechQueue.Tick)
        internal readonly int Frame;

        internal QueuedSpeech(SpeechQueue queue, string text, Action onStart, Action onEnd, bool interrupt, bool wait, bool narration)
        {
            m_queue = queue;
            m_wait = wait;
            m_onStart = onStart;
            m_onEnd = onEnd;
            m_interrupt = interrupt;
            m_narration = narration;
            Frame = queue.Frame();
            UpdateText(text);
        }

        public string GetText() => m_text;
        public bool IsNarration() => m_narration;
        internal bool FromReadToEnd { get; set; }

        // Only before it's said (a line is shortened once the one before is known)
        public void UpdateText(string text)
        {
            if (m_playing)
            {
                return;
            }
            m_text = text;
            m_playTimeMs = EstimatePlayTimeMs();
        }

        // The game speed changed (F11, F12)
        public void UpdateSpeed()
        {
            if (!m_playing)
            {
                m_playTimeMs = EstimatePlayTimeMs();
            }
        }

        // Whole seconds of characters at the speed (an integer division), so at full speed nothing waits (1000
        // characters a second)
        private float EstimatePlayTimeMs()
        {
            if (!m_wait)
            {
                return 0;
            }
            return m_text.Length / Math.Max(1, m_queue.CharsPerSecond()) * 1000;
        }

        internal void Play()
        {
            bool said = m_queue.Output(m_text, m_interrupt);
            m_playing = true;
            m_startedAt = m_queue.Now();
            m_onStart?.Invoke();
            if (!said)
            {
                End(); // nothing to say (a line shortened to nothing)
            }
        }

        internal void Interrupt()
        {
            End();
        }

        // Its end runs once, even when a key cuts the line just as it finishes
        private void End()
        {
            m_playing = false;
            if (m_ended)
            {
                return;
            }
            m_ended = true;
            m_onEnd?.Invoke();
        }

        internal bool IsPlaying()
        {
            if (m_playing && (m_queue.Now() - m_startedAt) * 1000f >= m_playTimeMs)
            {
                End();
            }
            return m_playing;
        }
    }

    // What the mod says, in order: one line at a time, each with the game waiting for it if it's narration. Any key
    // skips the waiting lines, except the tutorial's, and except lines queued in the same frame as the key (its own
    // answer).
    public sealed class SpeechQueue
    {
        private readonly Queue<QueuedSpeech> m_queued = new Queue<QueuedSpeech>();
        private string m_previous;
        private QueuedSpeech m_current;
        private int m_readToEndFrame = int.MinValue;

        // Says it; false when there was nothing to say
        public Func<string, bool, bool> Output = (text, interrupt) => !string.IsNullOrEmpty(text);
        public Func<int> CharsPerSecond = () => 15;
        // The mod's clean-up of a text before it's said
        public Func<string, string> Curate = text => text ?? "";
        // Shortens a line once the one before is known ("Both minions died."): the line and the one said before it;
        // null keeps the line
        public Func<string, string, string> Shorten = (text, previous) => null;
        public Func<float> Now = () => 0f;
        public Func<int> Frame = () => 0;
        public Action<Exception> Error = e => { };

        public int Waiting => m_queued.Count;
        public bool Playing => m_current != null;

        // Every frame. At most one line starts a frame; the next starts the frame after one ends.
        public void Tick(bool anyKeyDown)
        {
            if (anyKeyDown && m_current != null)
            {
                SkipWaiting(olderThanThisFrame: true);
            }
            else if (anyKeyDown && m_queued.Count > 0 && m_queued.Peek().FromReadToEnd)
            {
                // A long Shift+Down reading can still be waiting between lines. Remove only its
                // remainder. A new prompt, reward or text-field echo may already be behind it.
                int frame = Frame();
                while (m_queued.Count > 0 && m_queued.Peek().FromReadToEnd && m_queued.Peek().Frame != frame)
                {
                    m_queued.Dequeue().Interrupt();
                }
            }
            if (m_current == null)
            {
                if (m_queued.Count == 0)
                {
                    return;
                }
                var next = m_queued.Dequeue();
                try
                {
                    var shorter = Shorten(next.GetText(), m_previous);
                    if (shorter != null)
                    {
                        next.UpdateText(shorter);
                    }
                }
                catch (Exception e)
                {
                    Error(e);
                }
                m_current = next;
                try
                {
                    next.Play();
                }
                catch (Exception e)
                {
                    Error(e);
                    next.Interrupt();
                }
            }
            if (!m_current.IsPlaying())
            {
                m_previous = m_current.GetText();
                m_current = null;
            }
        }

        // Everything waiting to be said is skipped (up to a tutorial line), and the line being waited for ends now
        public void InterruptTexts()
        {
            SkipWaiting(olderThanThisFrame: false);
        }

        private void SkipWaiting(bool olderThanThisFrame)
        {
            int frame = Frame();
            // (A tutorial line too, once it's being said: only the ones after it stay. Were it left waiting, the key would
            // stop the voice and its answer would come only when the line's time was over.)
            m_current?.Interrupt();
            while (m_queued.Count > 0)
            {
                // The tutorial's line stays in the queue, to be said in its turn
                var next = m_queued.Peek();
                if (next.IsNarration() || (olderThanThisFrame && next.Frame == frame))
                {
                    return;
                }
                m_queued.Dequeue();
                next.Interrupt();
            }
        }

        public void BeginReadToEnd() => m_readToEndFrame = Frame();

        // A menu item, a message: said in turn, nothing waits for it
        public void OutputText(string text)
        {
            var next = new QueuedSpeech(this, Curate(text), null, null, false, false, false);
            next.FromReadToEnd = next.Frame == m_readToEndFrame;
            m_queued.Enqueue(next);
        }

        // Cuts in: what's waiting is skipped, and the speech being heard stops
        public void OutputTextImmediately(string text)
        {
            text = Curate(text);
            InterruptTexts();
            m_queued.Enqueue(new QueuedSpeech(this, text, null, null, true, false, false));
        }

        // Match narration: onStart when it's said, onEnd when the game may go on
        public void OutputTextAndWait(string text, Action onStart = null, Action onEnd = null)
        {
            text = Curate(text);
            if (text.Length == 0)
            {
                onStart?.Invoke();
                onEnd?.Invoke();
                return;
            }
            m_queued.Enqueue(new QueuedSpeech(this, text, onStart, onEnd, false, true, false));
        }

        // The tutorial's lines: waited for, and never skipped by a key
        public void OutputNarration(string text)
        {
            text = Curate(text);
            if (text.Length > 0)
            {
                m_queued.Enqueue(new QueuedSpeech(this, text, null, null, false, true, true));
            }
        }

        // The game speed changed: lines not said yet wait for the new time
        public void UpdateSpeed()
        {
            foreach (var text in m_queued)
            {
                text.UpdateSpeed();
            }
        }
    }
}
