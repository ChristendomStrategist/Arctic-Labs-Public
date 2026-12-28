using System;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Plugin;

// The multiplayer chat box. The game opens it on Enter and Tab, the keys a keyboard player uses for
// everything else, and while it is open it takes the text cursor back every frame and switches off
// the game's own shortcuts. Here it opens only on F10 or slash, and Escape always closes it.
internal static class MpChat
{
	private static MonoBehaviour s_open;

	private static bool s_allowOpen;

	private static int s_openFrame = -100;

	private static int s_closedFrame = -100;

	private static bool s_sent;

	// The game marks the box open one frame after it is asked to open it.
	public static bool IsOpen
	{
		get
		{
			if (s_open == null)
			{
				return false;
			}
			return GameSaysOpen(s_open) || Time.frameCount - s_openFrame <= 3;
		}
	}

	// Also true on the frame it closes, so the Enter that sent a message does nothing else.
	public static bool OwnsKeyboard => IsOpen || Time.frameCount - s_closedFrame <= 1;

	private static bool GameSaysOpen(MonoBehaviour chat)
	{
		return ReflCache.ReadMember(chat, "isOpen") is bool open && open;
	}

	public static MonoBehaviour Find()
	{
		// The computer has nothing to say, though the box is there.
		if (GameRef.Static("CGameManager", "IsAIGame") is bool ai && ai)
		{
			return null;
		}
		foreach (UnityEngine.Object found in SceneFind.All(TypeCache.Resolve("CChatOverlay")))
		{
			if (found is MonoBehaviour chat && chat.isActiveAndEnabled && ReflCache.ReadMember(chat, "game") as UnityEngine.Object != null)
			{
				return chat;
			}
		}
		return null;
	}

	public static bool IsMuted(MonoBehaviour chat)
	{
		return ReflCache.ReadMember(ReflCache.ReadMember(chat, "game"), "isChatMuted") is bool muted && muted;
	}

	public static void SetMuted(MonoBehaviour chat, bool muted)
	{
		object toggle = ReflCache.ReadMember(chat, "muteChatTgl");
		ReflCache.Prop(toggle?.GetType(), "value")?.SetValue(toggle, muted, null);
	}

	public static void Toggle()
	{
		if (IsOpen)
		{
			Close();
			return;
		}
		MonoBehaviour chat = Find();
		if (chat == null)
		{
			Say("Chat is only available in a multiplayer match against another player.");
			return;
		}
		if (IsMuted(chat))
		{
			Say("Chat is muted. The pause menu, on Escape, has a switch to turn it back on.");
			return;
		}
		s_allowOpen = true;
		try
		{
			ReflCache.Method(chat.GetType(), "Toggle", 1)?.Invoke(chat, new object[1] { false });
		}
		finally
		{
			s_allowOpen = false;
		}
		Say(IsOpen ? "Chat open. Type a message and press Enter to send it. Escape closes the chat." : "Chat could not be opened.");
	}

	public static void Close()
	{
		MonoBehaviour chat = s_open;
		if (chat == null)
		{
			return;
		}
		try
		{
			if (GameSaysOpen(chat))
			{
				ReflCache.Method(chat.GetType(), "Hide", 1)?.Invoke(chat, new object[1] { false });
			}
			else
			{
				// Asked to close before the game finished opening it.
				AccessibilityMgr.RunAfterDelay(0.1f, Close);
				return;
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		ReleaseKeyboard();
	}

	public static void Send()
	{
		try
		{
			if (s_open != null)
			{
				ReflCache.Method(s_open.GetType(), "SubmitEnter", 0)?.Invoke(s_open, null);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void ReadTyped()
	{
		string text = ReflCache.ReadMember(ReflCache.ReadMember(s_open, "chatIpt"), "value") as string;
		Say(string.IsNullOrEmpty(text) ? "Nothing typed yet." : text);
	}

	// The game re-enables its shortcuts a frame after closing the box, from a coroutine that dies
	// with the screen. A match that ends while the chat is open would leave them off for good.
	private static void ReleaseKeyboard()
	{
		AccessibilityMgr.RunAfterDelay(0.1f, delegate
		{
			if (IsOpen)
			{
				return;
			}
			Type type = TypeCache.Resolve("CActionManager");
			if (type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) is Behaviour manager && manager != null && !manager.enabled)
			{
				manager.enabled = true;
				PIALog.Info("MpChat: put the game's shortcuts back after chat");
			}
		});
	}

	public static void Tick()
	{
		if (s_openFrame > 0 && (s_open == null || !s_open.isActiveAndEnabled))
		{
			PIALog.Info("MpChat: the chat went away while it was open");
			s_open = null;
			s_openFrame = -100;
			ReleaseKeyboard();
		}
	}

	internal static bool AllowToggle(MonoBehaviour chat, bool fromMouse)
	{
		if (s_allowOpen || fromMouse || GameSaysOpen(chat))
		{
			return true;
		}
		PIALog.Info("MpChat: kept the chat closed on a game shortcut");
		return false;
	}

	internal static void Opened(MonoBehaviour chat)
	{
		s_open = chat;
		s_openFrame = Time.frameCount;
		s_sent = false;
	}

	internal static void Sent()
	{
		s_sent = true;
	}

	internal static void Closed()
	{
		s_open = null;
		s_openFrame = -100;
		s_closedFrame = Time.frameCount;
		// A sent message is read back as it joins the conversation.
		if (!s_sent)
		{
			Say("Chat closed.");
		}
		s_sent = false;
		ReleaseKeyboard();
	}

	private static void Say(string text)
	{
		AccessibilityMgr.Core?.Output(text, SpeechPriority.UI, null, interrupt: true);
	}
}
