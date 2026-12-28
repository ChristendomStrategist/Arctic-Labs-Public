using System;
using UnfairFlipsAccess.Windowless;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnfairFlipsAccess;

internal sealed class AccessBehaviour : MonoBehaviour
{
	private WindowlessHost _host;

	private WindowlessCoinScreen _coinScreen;

	private bool _oriented;

	private float _nextResolveAttempt;

	private static AccessBehaviour _instance;

	private void Awake()
	{
		_host = new WindowlessHost();
		_coinScreen = new WindowlessCoinScreen(_host);
		_host.SetRoot(_coinScreen);
		_instance = this;
		ModLog.Info("AccessBehaviour attached.");
	}

	private void Update()
	{
		try
		{
			Pump();
		}
		catch (Exception e)
		{
			ModLog.Error("Update", e);
		}
	}

	private void Pump()
	{
		if (!GameBinding.Ready && Time.realtimeSinceStartup >= _nextResolveAttempt)
		{
			_nextResolveAttempt = Time.realtimeSinceStartup + 1f;
			GameBinding.Resolve();
		}
		CoinSim.Poll();
		MessageWatcher.Tick();
		SuppressUnityUiFocus();
		HandleKeys();
	}

	private static void SuppressUnityUiFocus()
	{
		try
		{
			EventSystem current = EventSystem.current;
			if (current != null && current.currentSelectedGameObject != null)
			{
				current.SetSelectedGameObject(null);
			}
		}
		catch (Exception e)
		{
			ModLog.Error("SuppressUnityUiFocus", e);
		}
	}

	private void HandleKeys()
	{
		if (Input.GetKeyDown(KeyCode.H))
		{
			SpeakHelp();
			return;
		}
		if (Input.GetKeyDown(KeyCode.S))
		{
			Speech.Say(_coinScreen.StatusLine());
			return;
		}
		for (int i = 1; i <= 9; i++)
		{
			if ((Input.GetKeyDown((KeyCode)(48 + i)) || Input.GetKeyDown((KeyCode)(256 + i))) && QuickFacts.Handle(i))
			{
				return;
			}
		}
		if (Input.GetKeyDown(KeyCode.R))
		{
			Speech.Repeat();
			return;
		}
		if (Input.GetKeyDown(KeyCode.LeftBracket))
		{
			Speech.HistoryWalk(1);
			return;
		}
		if (Input.GetKeyDown(KeyCode.RightBracket))
		{
			Speech.HistoryWalk(-1);
			return;
		}
		WindowlessScreen active = _host.Active;
		if (active == null)
		{
			return;
		}
		if (Input.GetKeyDown(KeyCode.UpArrow))
		{
			if (!Orient(active))
			{
				active.Refresh();
				if (active.Move(-1))
				{
					active.SpeakCurrent();
				}
				else
				{
					Speech.Say("Top.");
				}
			}
		}
		else if (Input.GetKeyDown(KeyCode.DownArrow))
		{
			if (!Orient(active))
			{
				active.Refresh();
				if (active.Move(1))
				{
					active.SpeakCurrent();
				}
				else
				{
					Speech.Say("Bottom.");
				}
			}
		}
		else if (Input.GetKeyDown(KeyCode.RightArrow))
		{
			if (!Orient(active))
			{
				active.Refresh();
				if (active.JumpGroup(1))
				{
					active.SpeakCurrent();
				}
				else
				{
					Speech.Say("Last section.");
				}
			}
		}
		else if (Input.GetKeyDown(KeyCode.LeftArrow))
		{
			if (!Orient(active))
			{
				active.Refresh();
				if (active.JumpGroup(-1))
				{
					active.SpeakCurrent();
				}
				else
				{
					Speech.Say("First section.");
				}
			}
		}
		else if (Input.GetKeyDown(KeyCode.Home))
		{
			if (!Orient(active))
			{
				active.Refresh();
				active.MoveTo(0);
				active.SpeakCurrent();
			}
		}
		else if (Input.GetKeyDown(KeyCode.End))
		{
			if (!Orient(active))
			{
				active.Refresh();
				active.MoveTo(active.Count - 1);
				active.SpeakCurrent();
			}
		}
		else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
		{
			if (!Orient(active))
			{
				active.Activate();
			}
		}
		else if (Input.GetKeyDown(KeyCode.Backspace))
		{
			if (!_host.Pop())
			{
				Speech.Say("You are on the main screen. Nothing to go back to.");
			}
		}
		else if (Input.GetKeyDown(KeyCode.I))
		{
			if (!Orient(active))
			{
				active.Refresh();
				active.SpeakDetail();
			}
		}
		else if (Input.GetKeyDown(KeyCode.A) && !Orient(active))
		{
			active.Refresh();
			active.SpeakAll();
		}
	}

	private bool Orient(WindowlessScreen s)
	{
		if (_oriented)
		{
			return false;
		}
		_oriented = true;
		s.Refresh();
		s.ResetGroupAnnounce();
		Speech.Say(s.Title + ", " + s.Count + ((s.Count == 1) ? " row." : " rows."));
		s.SpeakCurrent(interrupt: false);
		return true;
	}

	public static void OnSceneChanged()
	{
		if (!(_instance == null))
		{
			_instance._host.Reset();
			_instance._oriented = false;
		}
	}

	public static void SpeakHelp()
	{
		Speech.Say("Unfair Flips Access keys. Space flips the coin — that is the game's own key, and the mod reads the result when the coin lands. Up and down arrows move through the screen, which is always live. Enter runs the row you are on: the flip, an upgrade, a setting. Backspace goes back out of the upgrades or the settings. To buy an upgrade: down arrow to Upgrades, Enter, pick one, Enter. Left and right arrows jump between sections. I reads the detail for the current row. A reads the whole screen. Home and End jump to the first and last row. S for a one line status. " + QuickFacts.HelpLine() + " R repeats the last thing said. Left and right square brackets walk the speech history. H repeats this list. There are no function keys.");
	}

	private void OnDestroy()
	{
		CoinSim.Reset();
		if (_instance == this)
		{
			_instance = null;
		}
		ModLog.Info("AccessBehaviour destroyed.");
	}
}
