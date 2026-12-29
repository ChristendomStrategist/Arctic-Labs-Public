using System;
using System.Collections.Generic;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using UnityEngine;

namespace HearthstoneAccess
{
    // Claims several rewards with one key: each as soon as the game has answered the one before, because the game never
    // asks for two at once itself. What it would show for each, a scroll at a time, is kept here instead (the hook
    // journal-reward-queued takes it out of the game's queue), so the journal can read it all as one list. Without the
    // hook the game's scrolls simply come one after another.
    internal sealed class RewardCollector
    {
        internal sealed class Claim
        {
            internal Func<bool> Ask; // false when the game refuses
            internal Func<bool> IsClaimed; // the game has answered
        }

        private const float Patience = 5f; // seconds; an answer takes less than half of one

        private static RewardCollector s_current;

        private readonly RewardPresenter m_presenter;
        private readonly Queue<Claim> m_claims;
        private readonly List<(RewardScrollDataModel Scroll, Action Acknowledge)> m_scrolls = new List<(RewardScrollDataModel, Action)>();
        private Claim m_asked;
        private float m_askedAt;

        internal int Count { get; }
        internal int Claimed { get; private set; }

        // The game refused one, or never answered: the rest are left to be claimed again
        internal bool Failed { get; private set; }

        internal RewardCollector(RewardPresenter presenter, List<Claim> claims)
        {
            m_presenter = presenter;
            m_claims = new Queue<Claim>(claims);
            Count = claims.Count;
            s_current = this;
        }

        // Every frame. True when nothing is left to claim or to wait for.
        internal bool IsDone()
        {
            while (m_asked != null || m_claims.Count > 0)
            {
                if (m_asked == null)
                {
                    m_asked = m_claims.Dequeue();
                    m_askedAt = Time.realtimeSinceStartup;
                    if (!m_asked.Ask())
                    {
                        m_asked = null;
                        Failed = true;
                    }
                }
                else if (m_asked.IsClaimed())
                {
                    m_asked = null;
                    Claimed++;
                }
                else if (Time.realtimeSinceStartup - m_askedAt < Patience)
                {
                    return false;
                }
                else
                {
                    ModLog.Info($"claiming {Count} rewards: no answer after {Claimed}");
                    m_asked = null;
                    Failed = true;
                    Stop();
                }
            }
            return true;
        }

        // Asks for no more; the one already asked for is still waited for
        internal void Stop() => m_claims.Clear();

        // What came. The game is told each has been seen, as when its scroll is closed.
        internal List<RewardScrollDataModel> Finish()
        {
            s_current = null;
            var scrolls = m_scrolls.ConvertAll(shown => shown.Scroll);
            foreach (var shown in m_scrolls.ToArray())
            {
                if (shown.Acknowledge != null)
                {
                    Hooks.Guard("reward acknowledged", shown.Acknowledge);
                }
            }
            m_scrolls.Clear();
            return scrolls;
        }

        // The journal went away in the middle of it: the game shows what came itself
        internal void GiveBack()
        {
            if (s_current == this)
            {
                s_current = null;
            }
            Stop();
            foreach (var shown in m_scrolls)
            {
                QueueOf(m_presenter).Enqueue(shown);
            }
            m_scrolls.Clear();
        }

        // The game has queued rewards to show
        internal static void OnQueued(RewardPresenter presenter)
        {
            if (s_current == null || s_current.m_presenter != presenter)
            {
                return;
            }
            var queue = QueueOf(presenter);
            while (queue.Count > 0)
            {
                s_current.m_scrolls.Add(queue.Dequeue());
            }
        }

        private static Queue<(RewardScrollDataModel, Action)> QueueOf(RewardPresenter presenter) => presenter.Field<Queue<(RewardScrollDataModel, Action)>>("m_rewardsToShow");
    }
}
