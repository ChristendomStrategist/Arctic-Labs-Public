namespace PlagueIncAccess.HarmonyPatches;

public static class HarmonyProbe
{
	public static void RunProbe()
	{
		PIALog.Info("Harmony probe ran — HarmonyX is wired and patches can be added.");
	}
}
