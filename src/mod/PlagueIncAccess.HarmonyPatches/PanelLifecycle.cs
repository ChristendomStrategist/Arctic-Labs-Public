using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace PlagueIncAccess.HarmonyPatches;

internal static class PanelLifecycle
{
	[CompilerGenerated]
	private sealed class _003CFind_003Ed__0 : IEnumerable<MethodBase>, IEnumerable, IEnumerator<MethodBase>, IDisposable, IEnumerator
	{
		private int _003C_003E1__state;

		private MethodBase _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private string methodName;

		public string _003C_003E3__methodName;

		private int _003Cfound_003E5__1;

		private string[] _003C_003Es__2;

		private int _003C_003Es__3;

		private string _003Cname_003E5__4;

		private Type _003Ct_003E5__5;

		private MethodInfo _003Csa_003E5__6;

		private MethodInfo _003Clm_003E5__7;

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
		public _003CFind_003Ed__0(int _003C_003E1__state)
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
			_003Csa_003E5__6 = null;
			_003Clm_003E5__7 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			int num = _003C_003E1__state;
			if (num != 0)
			{
				if (num != 1)
				{
					return false;
				}
				_003C_003E1__state = -1;
				_003Ct_003E5__5 = null;
				_003Csa_003E5__6 = null;
				_003Clm_003E5__7 = null;
				_003Cname_003E5__4 = null;
				goto IL_0057;
			}
			_003C_003E1__state = -1;
			_003Cfound_003E5__1 = 0;
			_003C_003Es__2 = ScreenSetActivePatches.s_screenTypeNames;
			_003C_003Es__3 = 0;
			goto IL_0065;
			IL_0057:
			_003C_003Es__3++;
			goto IL_0065;
			IL_0065:
			if (_003C_003Es__3 < _003C_003Es__2.Length)
			{
				_003Cname_003E5__4 = _003C_003Es__2[_003C_003Es__3];
				_003Ct_003E5__5 = ScreenSetActivePatches.FindGameType(_003Cname_003E5__4);
				if (!(_003Ct_003E5__5 == null))
				{
					_003Csa_003E5__6 = _003Ct_003E5__5.GetMethod("SetActive", BindingFlags.Instance | BindingFlags.Public, null, new Type[1] { typeof(bool) }, null);
					if (!(_003Csa_003E5__6 != null) || !(_003Csa_003E5__6.DeclaringType == _003Ct_003E5__5))
					{
						_003Clm_003E5__7 = _003Ct_003E5__5.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
						if (!(_003Clm_003E5__7 == null) && !(_003Clm_003E5__7.DeclaringType != _003Ct_003E5__5))
						{
							_003Cfound_003E5__1++;
							_003C_003E2__current = _003Clm_003E5__7;
							_003C_003E1__state = 1;
							return true;
						}
					}
				}
				goto IL_0057;
			}
			_003C_003Es__2 = null;
			PIALog.Info($"Harmony Screen{methodName}Patches: matched {_003Cfound_003E5__1} panel screens.");
			return false;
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
			_003CFind_003Ed__0 _003CFind_003Ed__;
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				_003CFind_003Ed__ = this;
			}
			else
			{
				_003CFind_003Ed__ = new _003CFind_003Ed__0(0);
			}
			_003CFind_003Ed__.methodName = _003C_003E3__methodName;
			return _003CFind_003Ed__;
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<MethodBase>)this).GetEnumerator();
		}
	}

	[IteratorStateMachine(typeof(_003CFind_003Ed__0))]
	public static IEnumerable<MethodBase> Find(string methodName)
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CFind_003Ed__0(-2)
		{
			_003C_003E3__methodName = methodName
		};
	}
}
