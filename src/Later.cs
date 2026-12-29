using System;
using System.Collections.Generic;
using UnityEngine;

namespace TypeToContinueAccess
{
    /// <summary>Runs actions some frames or seconds later (after the game's layout or animation has run).</summary>
    internal static class Later
    {
        private class Job { public int Frame; public float Time; public Action Act; public string Name; }
        private static readonly List<Job> jobs = new List<Job>();

        public static void Run(Action a, int frames = 1, string name = "later")
        {
            jobs.Add(new Job { Frame = UnityEngine.Time.frameCount + frames, Time = 0, Act = a, Name = name });
        }

        public static void After(float seconds, Action a, string name = "later")
        {
            jobs.Add(new Job { Frame = 0, Time = UnityEngine.Time.realtimeSinceStartup + seconds, Act = a, Name = name });
        }

        public static void Tick()
        {
            if (jobs.Count == 0) return;
            int f = UnityEngine.Time.frameCount;
            float t = UnityEngine.Time.realtimeSinceStartup;
            var due = jobs.FindAll(j => f >= j.Frame && t >= j.Time);
            jobs.RemoveAll(j => f >= j.Frame && t >= j.Time);
            foreach (var j in due)
            {
                try { j.Act(); }
                catch (Exception e) { Log.Error(j.Name, e); }
            }
        }
    }
}
