using Call911.Police;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>Watches game state every frame and announces what changed.</summary>
    internal static class Game
    {
        public static void Tick()
        {
            Tutorial.Tick();
        }
    }

    internal static class Debugging
    {
        public static bool Run(string cmd, string arg)
        {
            switch (cmd)
            {
                case "radio":
                    {
                        // radio <unit number> <textid> [reg]: the unit radios as the game would.
                        var a = arg.Split(' ');
                        PoliceBase p = null;
                        foreach (var u in GameInfo.Units()) if (GameInfo.UnitCode(u.squad) == "Unit " + a[0]) p = u;
                        if (p == null || a.Length < 2) { Log.Write("CMD ", "radio: no unit " + a[0]); return true; }
                        p.tellOnRadio(a[1], 5, false, "", a.Length > 2 && a[2] == "reg");
                        return true;
                    }
                case "state":
                    {
                        var g = GameInfo.Gm;
                        if (g == null) { Log.Write("CMD ", "state: no GameManager"); return true; }
                        var d = g.DisplayedReport;
                        Log.Write("CMD ", "state: duty=" + g.dutyMode + " deploy=" + g.deploymentMode + " reports=" + g.reportList.Count
                            + " displayed=" + (d == null ? "null" : (d.ofType != null ? d.ofType.id : "?") + " scene=" + (d.eventScene != null)
                            + " window=" + (d.reportWindow != null && d.reportWindow.gameObject.activeInHierarchy) + " addr=" + d.address)
                            + " tutorial=" + (TutorialManager.instance != null ? TutorialManager.instance.state.ToString() : "none")
                            + " speed=" + Time.timeScale);
                        return true;
                    }
            }
            return false;
        }
    }
}
