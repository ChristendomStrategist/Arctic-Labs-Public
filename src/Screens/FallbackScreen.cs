using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>Last resort: every visible control on every canvas, so nothing is a dead end.</summary>
    internal class FallbackScreen : Screen
    {
        public override string Id { get { return "fallback"; } }

        public override bool IsActive()
        {
            return Object.FindObjectOfType<UnityEngine.UI.Selectable>() != null;
        }

        protected override void Build(List<Item> items)
        {
            var canvases = Object.FindObjectsOfType<Canvas>()
                .Where(c => c.isRootCanvas && c.enabled && c.gameObject.activeInHierarchy)
                .OrderByDescending(c => c.sortingOrder);
            foreach (var c in canvases)
                UiItems.Collect(c.gameObject, items, false);
        }
    }
}
