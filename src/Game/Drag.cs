using UnityEngine;
using UnityEngine.EventSystems;

namespace AccessibleOperator
{
    /// <summary>
    /// Replays the game's own mouse drag-and-drop (begin drag on the tag, drop
    /// on the target, end drag), so management uses the game's rules,
    /// prices and confirmation boxes unchanged.
    /// </summary>
    internal static class Drag
    {
        public static bool Run(DragableTag tag, GameObject dropTarget)
        {
            if (tag == null) { Log.Write("DRAG", "no tag"); return false; }
            if (!tag.gameObject.activeInHierarchy) { Log.Write("DRAG", "tag inactive " + Ui.Path(tag.transform)); return false; }
            if (dropTarget != null && !dropTarget.activeInHierarchy) { Log.Write("DRAG", "target inactive " + Ui.Path(dropTarget.transform)); return false; }
            if (tag.myCanvas == null) tag.myCanvas = Call911.Managers.ManagmentManager.instance.Canvas;
            Log.Write("DRAG", Ui.Path(tag.transform) + " -> " + (dropTarget != null ? Ui.Path(dropTarget.transform) : "(nowhere)"));
            var ped = Ui.Ped();
            ped.pointerDrag = tag.gameObject;
            ExecuteEvents.Execute(tag.gameObject, ped, ExecuteEvents.beginDragHandler);
            if (dropTarget != null) ExecuteEvents.Execute(dropTarget, ped, ExecuteEvents.dropHandler);
            // The drop may have destroyed the tag (bought or dismissed); end drag only if it still exists.
            if (tag != null && tag.gameObject != null) ExecuteEvents.Execute(tag.gameObject, ped, ExecuteEvents.endDragHandler);
            return true;
        }
    }
}
