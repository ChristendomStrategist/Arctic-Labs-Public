using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess;

// What a game update broke, collected while the mod starts and spoken with the binder self-test.
public static class ModHealth
{
	private static readonly List<string> s_issues = new List<string>();

	public static IList<string> Issues => s_issues;

	public static void Report(string issue)
	{
		if (!s_issues.Contains(issue))
		{
			s_issues.Add(issue);
		}
	}

	// The folder holding the running exe, whichever application this is and wherever the mod is.
	public static string AppFolder()
	{
		try
		{
			return Path.GetDirectoryName(Path.GetFullPath(Application.dataPath));
		}
		catch
		{
			return null;
		}
	}

	public static string ModFolder()
	{
		try
		{
			return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
		}
		catch
		{
			return null;
		}
	}
}
