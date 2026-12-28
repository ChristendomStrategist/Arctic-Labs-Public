using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkestSkies
{
    /// <summary>Finding game objects by path, with a per-frame cache of the scene roots.</summary>
    internal static class Find
    {
        private static int rootsFrame = -1;
        private static readonly Dictionary<string, Transform> roots = new Dictionary<string, Transform>();

        /// <summary>The root object of that name in any loaded scene (or DontDestroyOnLoad).</summary>
        public static Transform Root(string name)
        {
            if (rootsFrame != Time.frameCount)
            {
                rootsFrame = Time.frameCount;
                roots.Clear();
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var s = SceneManager.GetSceneAt(i);
                    if (!s.isLoaded) continue;
                    foreach (var go in s.GetRootGameObjects())
                        if (go != null && !roots.ContainsKey(go.name)) roots[go.name] = go.transform;
                }
            }
            Transform t;
            if (roots.TryGetValue(name, out t) && t != null) return t;
            // DontDestroyOnLoad objects are in no enumerable scene; GameObject.Find sees active ones.
            var g = GameObject.Find("/" + name);
            if (g != null) { roots[name] = g.transform; return g.transform; }
            return null;
        }

        /// <summary>"Root/child/grandchild"; null when any step is missing.</summary>
        public static Transform Path(string path)
        {
            int slash = path.IndexOf('/');
            var r = Root(slash < 0 ? path : path.Substring(0, slash));
            if (r == null || slash < 0) return r;
            return r.Find(path.Substring(slash + 1));
        }

        /// <summary>The first active child of t whose name starts with prefix.</summary>
        public static Transform Child(Transform t, string prefix)
        {
            if (t == null) return null;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.gameObject.activeSelf && c.name.StartsWith(prefix, StringComparison.Ordinal)) return c;
            }
            return null;
        }
    }
}
