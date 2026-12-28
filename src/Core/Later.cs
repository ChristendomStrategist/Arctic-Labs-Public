using System;
using System.Collections.Generic;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>Runs actions a few frames later (after the game's Start/layout has run).</summary>
    internal static class Later
    {
        private class Job { public int Frame; public Action Act; public string Name; }
        private static readonly List<Job> jobs = new List<Job>();

        public static void Run(Action a, int frames = 1, string name = "later")
        {
            jobs.Add(new Job { Frame = Time.frameCount + frames, Act = a, Name = name });
        }

        public static void Tick()
        {
            if (jobs.Count == 0) return;
            var due = jobs.FindAll(j => Time.frameCount >= j.Frame);
            jobs.RemoveAll(j => Time.frameCount >= j.Frame);
            foreach (var j in due)
            {
                try { j.Act(); }
                catch (Exception e) { Log.Error(j.Name, e); }
            }
        }
    }
}
