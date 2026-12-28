using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class ScreenSetActivePatches
{
	[CompilerGenerated]
	private sealed class _003CTargetMethods_003Ed__1 : IEnumerable<MethodBase>, IEnumerable, IEnumerator<MethodBase>, IDisposable, IEnumerator
	{
		private int _003C_003E1__state;

		private MethodBase _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private int _003Cfound_003E5__1;

		private string[] _003C_003Es__2;

		private int _003C_003Es__3;

		private string _003Cname_003E5__4;

		private Type _003Ct_003E5__5;

		private MethodInfo _003Cm_003E5__6;

		private string[] _003C_003Es__7;

		private int _003C_003Es__8;

		private string _003CbaseName_003E5__9;

		private Type _003Cbt_003E5__10;

		private MethodInfo _003Cbm_003E5__11;

		MethodBase IEnumerator<MethodBase>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CTargetMethods_003Ed__1(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003C_003Es__2 = null;
			_003Cname_003E5__4 = null;
			_003Ct_003E5__5 = null;
			_003Cm_003E5__6 = null;
			_003C_003Es__7 = null;
			_003CbaseName_003E5__9 = null;
			_003Cbt_003E5__10 = null;
			_003Cbm_003E5__11 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			switch (_003C_003E1__state)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				_003Cfound_003E5__1 = 0;
				_003C_003Es__2 = s_screenTypeNames;
				_003C_003Es__3 = 0;
				goto IL_007f;
			case 1:
				_003C_003E1__state = -1;
				_003Ct_003E5__5 = null;
				_003Cm_003E5__6 = null;
				_003Cname_003E5__4 = null;
				goto IL_0192;
			case 2:
				{
					_003C_003E1__state = -1;
					_003Cbt_003E5__10 = null;
					_003Cbm_003E5__11 = null;
					_003CbaseName_003E5__9 = null;
					goto IL_0278;
				}
				IL_007f:
				if (_003C_003Es__3 < _003C_003Es__2.Length)
				{
					_003Cname_003E5__4 = _003C_003Es__2[_003C_003Es__3];
					_003Ct_003E5__5 = FindGameType(_003Cname_003E5__4);
					if (!(_003Ct_003E5__5 == null))
					{
						_003Cm_003E5__6 = _003Ct_003E5__5.GetMethod("SetActive", BindingFlags.Instance | BindingFlags.Public, null, new Type[1] { typeof(bool) }, null);
						if (!(_003Cm_003E5__6 == null) && !(_003Cm_003E5__6.DeclaringType != _003Ct_003E5__5))
						{
							_003Cfound_003E5__1++;
							_003C_003E2__current = _003Cm_003E5__6;
							_003C_003E1__state = 1;
							return true;
						}
					}
					goto IL_0192;
				}
				_003C_003Es__2 = null;
				PIALog.Info($"Harmony ScreenSetActivePatches: matched {_003Cfound_003E5__1}/{s_screenTypeNames.Length} screens.");
				_003C_003Es__7 = new string[2] { "IGameScreen", "CGameOverlay" };
				_003C_003Es__8 = 0;
				goto IL_01a5;
				IL_0192:
				_003C_003Es__3++;
				goto IL_007f;
				IL_01a5:
				if (_003C_003Es__8 < _003C_003Es__7.Length)
				{
					_003CbaseName_003E5__9 = _003C_003Es__7[_003C_003Es__8];
					_003Cbt_003E5__10 = FindGameType(_003CbaseName_003E5__9);
					if (!(_003Cbt_003E5__10 == null))
					{
						_003Cbm_003E5__11 = _003Cbt_003E5__10.GetMethod("SetActive", BindingFlags.Instance | BindingFlags.Public, null, new Type[1] { typeof(bool) }, null);
						if (!(_003Cbm_003E5__11 == null) && !(_003Cbm_003E5__11.DeclaringType != _003Cbt_003E5__10))
						{
							PIALog.Info("Harmony ScreenSetActivePatches: also patching base " + _003CbaseName_003E5__9 + ".SetActive(bool) for inherited screens.");
							_003C_003E2__current = _003Cbm_003E5__11;
							_003C_003E1__state = 2;
							return true;
						}
					}
					goto IL_0278;
				}
				_003C_003Es__7 = null;
				return false;
				IL_0278:
				_003C_003Es__8++;
				goto IL_01a5;
			}
		}

		bool IEnumerator.MoveNext()
		{
			return MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<MethodBase> IEnumerable<MethodBase>.GetEnumerator()
		{
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				return this;
			}
			return new _003CTargetMethods_003Ed__1(0);
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<MethodBase>)this).GetEnumerator();
		}
	}

	internal static readonly string[] s_screenTypeNames = new string[114]
	{
		"CMainStartSubScreen", "CMainMenuScreen", "CMainNewSubScreen", "CMainLoadSubScreen", "CMainOptionsSubScreen", "CMainHelpSubScreen", "CMainHowToPlaySubScreen", "CMainAchievementsSubScreen", "CMainCreditsSubScreen", "CMainCustomSubScreen",
		"CMainScoresSubScreen", "CMainStatsSubScreen", "CMainAboutSubScreen", "CMainPrivacySubScreen", "CMainReportSubScreen", "CMainSpeedSubScreen", "CMainOfficialSubScreen", "CMainMultiSubScreen", "CGSScreen", "CGSDiseaseSubScreen",
		"CGSDifficultySubScreen", "CGSGeneSubScreen", "CGSNameSubScreen", "CGSOutbreakSubScreen", "CGSOutbreakLoadoutSubScreen", "CGSDiseaseXSubScreen", "CGSOutbreakRewardsSubScreen", "CGSOutbreakRewardsListSubScreen", "CPauseMPSubScreen", "MultiplayerGameModeScreen",
		"MultiplayerLobbyScreen", "LobbyPlagueEditorUI", "CMultiplayerScreen", "CMultiplayerLoadingSubScreen", "CWorldScreen", "CCountrySelect", "CCountrySelectCure", "CWorldScreenCure", "CWorldScreenApe", "CWorldScreenMP",
		"CCountryScreen", "CCountryScreenCure", "CCountryScreenApe", "CCountryScreenMP", "CCountryGraphSubScreen", "CDiseaseScreen", "CDiseaseStatsSubScreen", "CTechTreeSubScreen", "CDiseaseNecroaSubScreen", "CDiseaseVampireSubScreen",
		"CDiseaseSimianSubScreen", "CDiseaseXenolithSubScreen", "CDiseaseNeuraxSubScreen", "CDiseaseBodySubScreen", "CDiseaseControlSubScreen", "CDiseaseGraphSubScreen", "CDiseaseCureCountrySubScreen", "CDiseaseTechOverviewSubScreen", "CHUDScreen", "CHUDAbilitySubScreen",
		"CHUDGemSubScreen", "CHUDNecroaSubScreen", "CHUDContextSubScreen", "CHUDCureContextSubScreen", "CHUDSimianContextSubScreen", "CHUDXenolithContextSubScreen", "CHUDAbilitiesHelpSubScreen", "CHUDGemsHelpSubScreen", "CPauseScreen", "CPauseMainSubScreen",
		"CPauseSaveSubScreen", "CEndGameScreen", "CResultScreen", "CSplashScreen", "CSplashLoadingScreen", "CEvolutionHistorySubScreen", "CMPEvolutionHistorySubScreen", "CScenarioReportSubScreen", "CMiniMapControllerSubScreen", "CGraphScreen",
		"CLoadSaveSubScreen", "CHUDPopupSubScreen", "CHUDMPPopupSubScreen", "CUpgradeSubScreen", "CMainSubScreen", "BaseGraphScreen", "BaseMapScreen", "ButtonChooseScreen", "ButtonChooseSubScreen", "MultiplayerEndScreen",
		"MultiplayerHowToPlaySubScreen", "MultiplayerPrototypeScreen", "StatsLeaderboardsSelectScreen", "SinglePlayerGraphScreen", "MultiPlayerGraphScreen", "LobbyPlagueEditorBaseItem", "LobbyPlagueEditorDiseaseDetailsUI", "LobbyPlagueEditorDiseaseItem", "LobbyPlagueEditorGeneDetailsUI", "LobbyPlagueEditorGeneItem",
		"LobbyPlagueEditorMenuItem", "LobbyPlayerPlagueDetailsUI", "CPopupOverlay", "CConfirmOverlay", "CGameOverlay", "TutorialPopupOverlay", "MerchandiseScreen", "CChatOverlay", "CConfirmImageOverlay", "CConfirmLocalisationOverlay",
		"MultiplayerData_Overlay", "MultiplayerEventsPopup", "XenolithDLCPopup", "DynamicPopupItem"
	};

	[IteratorStateMachine(typeof(_003CTargetMethods_003Ed__1))]
	private static IEnumerable<MethodBase> TargetMethods()
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CTargetMethods_003Ed__1(-2);
	}

	private static void Postfix(MonoBehaviour __instance, object[] __args)
	{
		try
		{
			bool flag = false;
			int num;
			if (__args != null && __args.Length != 0)
			{
				object obj = __args[0];
				if (obj is bool)
				{
					flag = (bool)obj;
					num = 1;
				}
				else
				{
					num = 0;
				}
			}
			else
			{
				num = 0;
			}
			bool active = (byte)(num & (flag ? 1 : 0)) != 0;
			AccessibilityMgr.OnScreenSetActive(__instance, active);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	internal static Type FindGameType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			catch
			{
				continue;
			}
			if (types == null)
			{
				continue;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (type != null && type.Name == name)
				{
					return type;
				}
			}
		}
		return null;
	}
}
