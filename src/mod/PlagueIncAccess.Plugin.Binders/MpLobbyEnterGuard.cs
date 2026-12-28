using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

internal static class MpLobbyEnterGuard
{
	private static readonly string[] GuardedActions = new string[2] { "INPUT_CONTINUE", "INPUT_WORLD" };

	private static readonly List<CActionMgrGuard> s_guards = new List<CActionMgrGuard>();

	private static GameObject s_lobbyGo;

	public static void Arm(GameObject lobbyGo)
	{
		try
		{
			if (!(lobbyGo == null))
			{
				if (s_lobbyGo != lobbyGo)
				{
					RestoreAll();
					s_lobbyGo = lobbyGo;
				}
				CActionMgrGuard cActionMgrGuard = new CActionMgrGuard();
				cActionMgrGuard.Detach(GuardedActions, lobbyGo);
				if (cActionMgrGuard.DetachedCount > 0)
				{
					s_guards.Add(cActionMgrGuard);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void ReleaseIfLobbyGone()
	{
		try
		{
			if (s_guards.Count != 0)
			{
				bool flag = false;
				try
				{
					flag = s_lobbyGo != null && s_lobbyGo.activeInHierarchy;
				}
				catch
				{
				}
				if (!flag)
				{
					PIALog.Info("MpLobbyEnterGuard: lobby gone, restoring game shortcuts.");
					RestoreAll();
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void ScheduleRelease()
	{
		try
		{
			AccessibilityMgr.RunAfterDelay(0.25f, ReleaseIfLobbyGone);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void RestoreAll()
	{
		for (int num = s_guards.Count - 1; num >= 0; num--)
		{
			try
			{
				s_guards[num].Restore();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		}
		s_guards.Clear();
		s_lobbyGo = null;
	}

	public static GameObject ResolveLobbyGameObject()
	{
		try
		{
			object obj = (TypeCache.Resolve("MultiplayerLobbyScreen")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))?.GetValue(null);
			MonoBehaviour monoBehaviour = (MonoBehaviour)((obj is MonoBehaviour) ? obj : null);
			return (monoBehaviour != null) ? monoBehaviour.gameObject : null;
		}
		catch
		{
			return null;
		}
	}
}
