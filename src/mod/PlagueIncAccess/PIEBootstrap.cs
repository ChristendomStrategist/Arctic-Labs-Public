using System;
using Accessibility;

namespace PlagueIncAccess;

public static class PIEBootstrap
{
	private static bool s_called;

	public static void Initialize()
	{
		if (s_called)
		{
			return;
		}
		s_called = true;
		try
		{
			AccessibilityMgr.Initialize();
		}
		catch (Exception ex)
		{
			try
			{
				PIALog.Error("PIEBootstrap.Initialize failed: " + ex);
			}
			catch
			{
			}
		}
	}
}
