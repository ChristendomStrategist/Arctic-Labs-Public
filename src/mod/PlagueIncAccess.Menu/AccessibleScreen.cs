using System;
using System.Collections.Generic;
using PlagueIncAccess.Input;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess.Menu;

public class AccessibleScreen
{
	protected readonly List<AccessibleItem> Items = new List<AccessibleItem>();

	protected int FocusIndex = -1;

	private readonly InputContext _context;

	private DateTime _enteredAt = DateTime.MinValue;

	private string _pendingGroup;

	private string _lastSpokenGroup;

	public string Name { get; }

	protected SpeechMgr Speech { get; }

	protected InputMgr Input { get; }

	protected virtual int ActivateCooldownMs => 250;

	public InputContext Context => _context;

	public Action BackAction { get; set; }

	public AccessibleItem Current
	{
		get
		{
			if (FocusIndex < 0 || FocusIndex >= Items.Count)
			{
				return null;
			}
			return Items[FocusIndex];
		}
	}

	public int ItemCount => Items.Count;

	public int ControlCount => Items.FindAll(i => i.Role != ItemRole.GroupHeader && i.Role != ItemRole.StaticText).Count;

	protected bool HasGroups
	{
		get
		{
			for (int i = 0; i < Items.Count; i++)
			{
				if (!string.IsNullOrEmpty(Items[i].Group))
				{
					return true;
				}
			}
			return false;
		}
	}

	public bool IsOverlay { get; set; }

	public AccessibleScreen(string name, SpeechMgr speech, InputMgr input)
	{
		Name = name;
		Speech = speech;
		Input = input;
		_context = new InputContext(name);
	}

	public void AddItem(AccessibleItem item)
	{
		if (item.Role == ItemRole.GroupHeader)
		{
			_pendingGroup = item.Label;
		}
		else if (item.Group == null)
		{
			item.Group = _pendingGroup;
		}
		Items.Add(item);
	}

	public void ClearItems()
	{
		Items.Clear();
		FocusIndex = -1;
		_pendingGroup = null;
		_lastSpokenGroup = null;
	}

	public AccessibleItem GetItemAt(int index)
	{
		if (index < 0 || index >= Items.Count)
		{
			return null;
		}
		return Items[index];
	}

	public int FocusedIndex => FocusIndex;

	// Moves the focus without speaking, for lists rebuilt under the player.
	public bool TryFocusIndex(int index)
	{
		if (index < 0 || index >= Items.Count || !IsNavigable(Items[index]))
		{
			return false;
		}
		FocusIndex = index;
		_lastSpokenGroup = Items[index].Group;
		return true;
	}

	public bool TryFocusLabel(string label)
	{
		if (string.IsNullOrEmpty(label))
		{
			return false;
		}
		for (int i = 0; i < Items.Count; i++)
		{
			if (IsNavigable(Items[i]) && string.Equals(Items[i].Label, label, StringComparison.Ordinal))
			{
				FocusIndex = i;
				return true;
			}
		}
		return false;
	}

	public virtual void OnEnter()
	{
		Input.Push(_context);
		FocusIndex = -1;
		_enteredAt = DateTime.UtcNow;
		Speech.Speak(Name + ".", SpeechPriority.UI, "screen-enter");
	}

	public virtual void OnExit()
	{
		if (Input.Top == _context)
		{
			Input.Pop();
		}
	}

	public virtual void OnGainedFocus()
	{
		Speech.Speak(Name + ".", SpeechPriority.UI, "screen-enter", interrupt: true);
	}

	public virtual string GetHelp()
	{
		return "Up and Down move between options. Enter or Space activate the option. Backspace or Escape go back. Type a letter to jump to a matching option. Shift Down reads a long description. F1 repeats this help.";
	}

	public virtual void HandleAction(LogicalAction action)
	{
		if (Input.IsBlocked && !IsOverlay)
		{
			return;
		}
		switch (action)
		{
		case LogicalAction.MoveNext:
			MoveBy(1, wrap: false);
			break;
		case LogicalAction.MovePrev:
			MoveBy(-1, wrap: false);
			break;
		case LogicalAction.NudgeLeft:
			if (Current?.OnLeft != null)
			{
				try
				{
					Current.OnLeft();
				}
				catch (Exception e2)
				{
					AccessibilityUtils.LogFatalError(e2);
				}
				SpeakCurrent(interrupt: true);
			}
			break;
		case LogicalAction.NudgeRight:
			if (Current?.OnRight != null)
			{
				try
				{
					Current.OnRight();
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
				SpeakCurrent(interrupt: true);
			}
			break;
		case LogicalAction.NextItemWrap:
			MoveBy(1, wrap: false);
			break;
		case LogicalAction.PrevItemWrap:
			MoveBy(-1, wrap: false);
			break;
		case LogicalAction.MoveFirst:
			MoveTo(FirstEnabledIndex());
			break;
		case LogicalAction.MoveLast:
			MoveTo(LastEnabledIndex());
			break;
		case LogicalAction.NextGroup:
			MoveToNextGroup(1);
			break;
		case LogicalAction.PrevGroup:
			MoveToNextGroup(-1);
			break;
		case LogicalAction.Activate:
			ActivateCurrent();
			break;
		case LogicalAction.Back:
			OnBack();
			break;
		case LogicalAction.ReadCurrent:
			SpeakCurrent(interrupt: true, verbose: true);
			break;
		case LogicalAction.ReadContext:
			SpeakContext();
			break;
		case LogicalAction.SilenceSpeech:
			Speech.FlushBelow(SpeechPriority.Critical);
			break;
		}
	}

	protected virtual void OnBack()
	{
		if (BackAction != null)
		{
			AccessibilityUtils.LogDebug("OnBack: invoking screen-specific BackAction");
			Speech.Speak("Back", SpeechPriority.UI, "back", interrupt: true);
			try
			{
				BackAction();
				return;
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
				return;
			}
		}
		AccessibilityUtils.LogDebug("OnBack: no BackAction wired on " + Name);
		Speech.Speak("No back here.", SpeechPriority.UI, null, interrupt: true);
	}

	public virtual void HandleText(char ch)
	{
		if (Items.Count == 0 || !char.IsLetterOrDigit(ch))
		{
			return;
		}
		ch = char.ToLowerInvariant(ch);
		int num = ((FocusIndex < 0) ? (-1) : FocusIndex);
		for (int i = 1; i <= Items.Count; i++)
		{
			int num2 = (num + i + Items.Count) % Items.Count;
			AccessibleItem accessibleItem = Items[num2];
			if (IsNavigable(accessibleItem) && accessibleItem.TypeAheadChar == ch)
			{
				FocusIndex = num2;
				SpeakCurrent(interrupt: true);
				return;
			}
		}
		Speech.Speak("No match for " + ch, SpeechPriority.UI, null, interrupt: true);
	}

	protected void MoveBy(int delta, bool wrap)
	{
		if (Items.Count == 0)
		{
			return;
		}
		PIALog.Info($"MoveBy delta={delta} from={FocusIndex} items={Items.Count}");
		if (FocusIndex < 0)
		{
			int num = ((delta > 0) ? FirstEnabledIndex() : LastEnabledIndex());
			if (num >= 0)
			{
				FocusIndex = num;
				PIALog.Info($"MoveBy first-focus → {num} '{Items[num].Label}'");
				SpeakCurrent(interrupt: true);
			}
			return;
		}
		int num2 = FocusIndex;
		for (int i = 0; i < Items.Count; i++)
		{
			num2 += delta;
			if (num2 < 0)
			{
				if (!wrap)
				{
					break;
				}
				num2 = Items.Count - 1;
			}
			else if (num2 >= Items.Count)
			{
				if (!wrap)
				{
					break;
				}
				num2 = 0;
			}
			if (IsNavigable(Items[num2]))
			{
				FocusIndex = num2;
				SpeakCurrent(interrupt: true);
				break;
			}
		}
	}

	protected void MoveTo(int idx)
	{
		if (idx >= 0 && idx < Items.Count)
		{
			FocusIndex = idx;
			SpeakCurrent(interrupt: true);
		}
	}

	public bool HasFocusableItem()
	{
		return FirstEnabledIndex() >= 0;
	}

	protected int FirstEnabledIndex()
	{
		for (int i = 0; i < Items.Count; i++)
		{
			if (IsNavigable(Items[i]))
			{
				return i;
			}
		}
		return -1;
	}

	protected int LastEnabledIndex()
	{
		for (int num = Items.Count - 1; num >= 0; num--)
		{
			if (IsNavigable(Items[num]))
			{
				return num;
			}
		}
		return -1;
	}

	protected static bool IsNavigable(AccessibleItem it)
	{
		if (it == null || it.IsDisabled)
		{
			return false;
		}
		if (it.Role == ItemRole.GroupHeader)
		{
			return false;
		}
		if (it.Role == ItemRole.StaticText && !(it is AccessibleMultilineText) && it.ValueProvider != null)
		{
			string currentValue = it.CurrentValue;
			if (string.IsNullOrEmpty(currentValue) || currentValue.Trim().Length == 0)
			{
				return false;
			}
		}
		return true;
	}

	protected void MoveToNextGroup(int direction)
	{
		if (!HasGroups)
		{
			MoveBy(direction, wrap: false);
		}
		else
		{
			if (Items.Count == 0)
			{
				return;
			}
			if (FocusIndex < 0)
			{
				MoveBy(direction, wrap: false);
				return;
			}
			string b = Current?.Group;
			int count = Items.Count;
			int focusIndex = FocusIndex;
			for (int i = 1; i <= count; i++)
			{
				int num = focusIndex + direction * i;
				if (num < 0 || num >= count)
				{
					break;
				}
				int num2 = num;
				AccessibleItem accessibleItem = Items[num2];
				if (!IsNavigable(accessibleItem) || StringEq(accessibleItem.Group, b))
				{
					continue;
				}
				if (direction < 0)
				{
					string group = accessibleItem.Group;
					int num3 = num2;
					for (int j = 0; j < count; j++)
					{
						int num4 = num3 - 1;
						if (num4 < 0 || !StringEq(Items[num4].Group, group) || !IsNavigable(Items[num4]))
						{
							break;
						}
						num3 = num4;
					}
					FocusIndex = num3;
				}
				else
				{
					FocusIndex = num2;
				}
				SpeakGroupedCurrent();
				break;
			}
		}
	}

	private static bool StringEq(string a, string b)
	{
		return string.Equals(a, b, StringComparison.Ordinal);
	}

	protected void ActivateCurrent()
	{
		bool flag = (DateTime.UtcNow - _enteredAt).TotalMilliseconds < (double)ActivateCooldownMs;
		AccessibleItem current = Current;
		if (current == null && Items.Count > 0)
		{
			int num = FirstEnabledIndex();
			if (num >= 0)
			{
				FocusIndex = num;
				current = Current;
				SpeakCurrent(interrupt: true);
				if (flag)
				{
					AccessibilityUtils.LogDebug("ActivateCurrent: fresh-screen guard suppressed Activate on '" + current.Label + "' (focus only)");
					return;
				}
			}
		}
		if (current == null || current.IsDisabled)
		{
			AccessibilityUtils.LogDebug("ActivateCurrent: no current item or disabled");
			return;
		}
		if (current.Role == ItemRole.StaticText && current.OnActivate == null)
		{
			SpeakContext();
			return;
		}
		if (current.Role == ItemRole.GroupHeader)
		{
			Speech.Speak(current.Label + ", section header, navigate down for items.", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		PIALog.Info($"ActivateCurrent: invoking OnActivate on '{current.Label}' (role={current.Role})");
		try
		{
			current.OnActivate?.Invoke();
		}
		catch (Exception ex)
		{
			AccessibilityUtils.LogFatalError(ex);
			Speech.Speak("Error: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
		}
	}

	protected void SpeakCurrent(bool interrupt)
	{
		SpeakCurrent(interrupt, verbose: false);
	}

	protected void SpeakCurrent(bool interrupt, bool verbose)
	{
		AccessibleItem current = Current;
		if (current == null)
		{
			Speech.Speak("Empty", SpeechPriority.UI, null, interrupt);
			return;
		}
		string text = current.ToSpeech(verbose);
		string text2;
		if (verbose)
		{
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < Items.Count; i++)
			{
				if (IsNavigable(Items[i]))
				{
					num2++;
					if (i == FocusIndex)
					{
						num = num2;
					}
				}
			}
			string group = current.Group;
			text2 = (string.IsNullOrEmpty(group) ? "" : (group + " group: ")) + text + ", " + num + " of " + num2;
		}
		else
		{
			string group2 = current.Group;
			text2 = ((!StringEq(group2 ?? "", _lastSpokenGroup ?? "") && !string.IsNullOrEmpty(group2)) ? (group2 + ": " + text) : text);
		}
		_lastSpokenGroup = current.Group;
		Speech.Speak(text2, SpeechPriority.UI, "current-item", interrupt);
		try
		{
			current.OnFocus?.Invoke();
		}
		catch
		{
		}
	}

	protected void SpeakGroupedCurrent()
	{
		_lastSpokenGroup = "\u0001force";
		SpeakCurrent(interrupt: true);
	}

	protected virtual void SpeakContext()
	{
		AccessibleItem current = Current;
		if (current != null)
		{
			string currentDescription = current.CurrentDescription;
			if (!string.IsNullOrEmpty(currentDescription))
			{
				Speech.Speak(currentDescription, SpeechPriority.UI, null, interrupt: true);
			}
			else
			{
				SpeakCurrent(interrupt: true);
			}
		}
	}
}
