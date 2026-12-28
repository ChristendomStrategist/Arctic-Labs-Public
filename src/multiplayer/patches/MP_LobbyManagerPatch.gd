# MP_LobbyManagerPatch.gd — patch for res://multiplayer/scripts/MP_LobbyManager.gd
#
# Real vanilla location confirmed FLAT, directly under
# vanilla_baseline/multiplayer/scripts/MP_LobbyManager.gd (no "global
# scripts"/"user scripts" subfolder — class_name LobbyManager, note: NOT
# "MP_LobbyManager", the class name doesn't match the filename here).
#
# The most heavily modified of the 13 MP files (12 separate insertion
# points across 9 functions). Several of them change an existing vanilla
# statement rather than purely adding one (a widened guard condition, a
# variable typo fix, a focus call that was previously gated/dead) — those
# are reproduced as full-function reimplementations rather than
# Prefix/Postfix wrapping, per CONVENTIONS.md's guidance that Prefix/Postfix
# only fits pure insertions. Every such case is called out below.
extends "res://multiplayer/scripts/MP_LobbyManager.gd"

# --- Pipe(alias, sub_alias): Pattern E (single branch mirrored) ------------
# Only the "start game" match arm gained an announce, as its first statement.
# No awaits in Pipe().
func Pipe(alias: String = "", sub_alias: String = ""):
	if alias == "start game":
		_a11y("Starting the match.")
	super.Pipe(alias, sub_alias)

# --- ShowInviteDialogue(): full reimplementation (branch replaced, not -----
# added) ------------------------------------------------------------------
# Vanilla unconditionally opens Steam's own overlay invite dialog, which a
# screen reader can't read at all. This REPLACES that call with the mod's
# own speech-driven invite picker when available, falling back to the Steam
# overlay only if AccessibilityManager isn't present — not something
# Prefix/Postfix around super() can express, since super() would always take
# the Steam-overlay path.
func ShowInviteDialogue():
	if GlobalSteam.LOBBY_ID == 0: return
	var _am = get_node_or_null("/root/AccessibilityManager")
	if _am and _am.has_method("_invite_open"):
		_am._invite_open()
	else:
		Steam.activateGameOverlayInviteDialog(GlobalSteam.LOBBY_ID)

# --- JoinLobbyWithPastedID(): full reimplementation (guard condition -------
# widened, not just supplemented) ------------------------------------------
# The length check gained an extra `or not current_clipboard.is_valid_int()`
# clause (a real bug fix — a garbage 18-character clipboard string used to
# reach `int(current_clipboard)` and misbehave), plus an announce in each
# branch. Since the guard's own condition changed, this can't be layered
# around super() — the whole function is reproduced.
func JoinLobbyWithPastedID():
	var current_clipboard = DisplayServer.clipboard_get()
	if current_clipboard.length() != 18 or not current_clipboard.is_valid_int():
		_a11y("No lobby ID in your clipboard. To join by ID: get the eighteen digit code the host sends you, copy it, then press Join with game ID again.")
		Console_Copypaste(tr("MP_UI LOBBY ID ERROR INVALID CLIPBOARD"))
		return
	_a11y("Lobby ID found. Joining the game.")
	leave_lobby()
	join_lobby(int(current_clipboard))

# --- CopyLobbyID(): Pattern C (order-independent, hoisted to Prefix) -------
# The announce doesn't read the clipboard or anything super() sets, so firing
# it before or after DisplayServer.clipboard_set()/Console_Copypaste() is
# equivalent.
func CopyLobbyID():
	_a11y("Lobby ID copied to your clipboard. Send it to the other player so they can paste it and join.")
	super.CopyLobbyID()

# --- ToggleLobbyFriendsOnly(): Pattern A (trailing, gate re-derived) -------
# Both announces are the last statement of their branch, reading
# GlobalSteam.is_lobby_friends_only — which super() already toggled and
# nothing mutates again afterward. The outer gate
# (LOBBY_ID != 0 && STEAM_ID == HOST_ID) is re-checked post-call: it's a
# pure read of GlobalSteam state with no side effects, so re-deriving it here
# is safe and avoids needing a local to smuggle the branch decision out.
func ToggleLobbyFriendsOnly():
	super.ToggleLobbyFriendsOnly()
	if GlobalSteam.LOBBY_ID != 0 and GlobalSteam.STEAM_ID == GlobalSteam.HOST_ID:
		if GlobalSteam.is_lobby_friends_only:
			_a11y("Lobby is now friends only. Private.")
		else:
			_a11y("Lobby is now public. Anyone can join.")

# --- TogglePlayerLimit(): Pattern A (trailing, gate re-derived) ------------
# Same shape as ToggleLobbyFriendsOnly() above.
func TogglePlayerLimit():
	super.TogglePlayerLimit()
	if GlobalSteam.LOBBY_ID != 0 and GlobalSteam.STEAM_ID == GlobalSteam.HOST_ID:
		_a11y("Player limit: %s." % str(GlobalSteam.lobby_player_limit))

# --- _on_lobby_created(connect, this_lobby_id): full reimplementation ------
# (tail statements replaced, not added) -------------------------------
# Two changes: (1) an announce as the last statement inside `if connect==1:`
# (a clean trailing addition on its own); (2) the function's TAIL —
# `if GlobalVariables.controllerEnabled: lobby_ui.GetFirstUIFocus()` —
# is replaced with an unconditional `if lobby_ui != null: var ff =
# lobby_ui.GetFirstUIFocus(); if ff != null: ff.grab_focus()`. That's a real
# bug fix bundled in: vanilla called GetFirstUIFocus() but never used its
# return value, so hosting never actually focused anything for a keyboard/
# screen-reader user. Since the tail applies unconditionally (both
# connect==0 and connect==1) and changes existing logic, the whole function
# is reproduced. No awaits in the original body.
func _on_lobby_created(connect: int, this_lobby_id: int) -> void:
	if connect == 1:
		GlobalSteam.is_lobby_friends_only = true
		GlobalSteam.LOBBY_ID = this_lobby_id
		GlobalVariables.steam_id_version_checked_array.append(GlobalSteam.STEAM_ID)
		print("Created a lobby: %s" % GlobalSteam.LOBBY_ID)
		Steam.setLobbyJoinable(GlobalSteam.LOBBY_ID, true)
		var set_relay: bool = Steam.allowP2PPacketRelay(true)
		print("Allowing Steam to be relay backup: %s" % set_relay)
		_a11y("Lobby created. You are the host. Waiting for another player. Press Start Game when ready.")
	if GlobalVariables.sending_lobby_change_alerts_to_console: Console("created lobby with connection: " + str(connect) + " and id: " + str(this_lobby_id))
	if lobby_ui != null:
		var ff = lobby_ui.GetFirstUIFocus()
		if ff != null: ff.grab_focus()

# --- _on_lobby_joined(...): full reimplementation (two independent --------
# trailing announces inside a large multi-branch function) -----------------
# One announce trails the success branch; the other trails the failure
# branch and depends on `p_fail_reason`, a local computed by a 10-arm match
# statement earlier in the SAME function that isn't recoverable after the
# fact. Reproducing the whole function (rather than duplicating just the
# match table) keeps this simple and unambiguous. No awaits in the original
# body.
func _on_lobby_joined(this_lobby_id: int, _permissions: int, _locked: bool, response: int) -> void:
	GlobalVariables.lobby_id_found_in_command_line = 0
	if response == Steam.CHAT_ROOM_ENTER_RESPONSE_SUCCESS:
		GlobalSteam.LOBBY_ID = this_lobby_id
		get_lobby_members()
		make_p2p_handshake()
		check_version()
		_a11y("Joined the lobby.")
	else:
		var fail_reason: String
		var p_fail_reason: String

		match response:
			Steam.CHAT_ROOM_ENTER_RESPONSE_DOESNT_EXIST: p_fail_reason = "This lobby no longer exists."
			Steam.CHAT_ROOM_ENTER_RESPONSE_NOT_ALLOWED: p_fail_reason = "You don't have permission to join this lobby."
			Steam.CHAT_ROOM_ENTER_RESPONSE_FULL: p_fail_reason = "The lobby is now full."
			Steam.CHAT_ROOM_ENTER_RESPONSE_ERROR: p_fail_reason = "Uh... something unexpected happened!"
			Steam.CHAT_ROOM_ENTER_RESPONSE_BANNED: p_fail_reason = "You are banned from this lobby."
			Steam.CHAT_ROOM_ENTER_RESPONSE_LIMITED: p_fail_reason = "You cannot join due to having a limited account."
			Steam.CHAT_ROOM_ENTER_RESPONSE_CLAN_DISABLED: p_fail_reason = "This lobby is locked or disabled."
			Steam.CHAT_ROOM_ENTER_RESPONSE_COMMUNITY_BAN: p_fail_reason = "This lobby is community locked."
			Steam.CHAT_ROOM_ENTER_RESPONSE_MEMBER_BLOCKED_YOU: p_fail_reason = "A user in the lobby has blocked you from joining."
			Steam.CHAT_ROOM_ENTER_RESPONSE_YOU_BLOCKED_MEMBER: p_fail_reason = "A user you have blocked is in the lobby."

		match response:
			Steam.CHAT_ROOM_ENTER_RESPONSE_DOESNT_EXIST: fail_reason = tr("MP_UI LOBBY ID ERROR DISBANDED")
			Steam.CHAT_ROOM_ENTER_RESPONSE_FULL: fail_reason = tr("MP_UI LOBBY FULL")
			Steam.CHAT_ROOM_ENTER_RESPONSE_LIMITED: fail_reason = tr("MP_UI LOBBY LIMITED")
			Steam.CHAT_ROOM_ENTER_RESPONSE_MEMBER_BLOCKED_YOU: fail_reason = tr("MP_UI LOBBY BLOCKED YOU")
			Steam.CHAT_ROOM_ENTER_RESPONSE_YOU_BLOCKED_MEMBER: fail_reason = tr("MP_UI LOBBY BLOCKED MEMBER")
			Steam.CHAT_ROOM_ENTER_RESPONSE_NOT_ALLOWED: fail_reason = tr("#MP_ERROR GAME STARTED")
			_: fail_reason = tr("MP_UI LOBBY FAIL GENERIC")

		print("Failed to join this chat room: %s" % p_fail_reason)
		lobby_ui.ShowPopupWindow(fail_reason)
		_a11y("Could not join lobby. " + p_fail_reason)

	if GlobalVariables.sending_lobby_change_alerts_to_console: Console("joined lobby: " + str(this_lobby_id) + " with response: " + str(response))
	if lobby_ui != null:
		if cursor != null && cursor.controller_active:
			lobby_ui.GetFirstUIFocus().grab_focus()
		if cursor != null && cursor.controller != null:
			cursor.controller.previousFocus = lobby_ui.GetFirstUIFocus()

# --- _on_lobby_chat_update(...): full reimplementation (a LOCAL variable ---
# is conditionally reassigned before its four uses) ------------------------
# `changer_name` is a function-local, not a parameter — there's no way to
# intercept/mutate a callee's own local from outside via Prefix/Postfix, so
# the "empty persona name -> 'Someone' + async follow-up" fix and the three
# (of four) branch announces are reproduced inline. Per the actual diff, only
# the ENTERED/LEFT/KICKED branches gained an announce — BANNED did not; that
# asymmetry is preserved exactly as shipped, not "fixed" to be consistent.
# No awaits in the original body (the follow-up is a separate coroutine,
# fired without await, same as vanilla fires other things).
func _on_lobby_chat_update(this_lobby_id: int, change_id: int, making_change_id: int, chat_state: int) -> void:
	var changer_name: String = Steam.getFriendPersonaName(change_id)

	# Steam returns "" for players whose persona isn't cached yet (strangers who
	# just joined) — that used to make the announce read garbage ("button joined
	# the lobby"). Fall back to "Someone", ask Steam for their info, and announce
	# the real name a moment later once it's known.
	if str(changer_name).strip_edges() == "":
		changer_name = "Someone"
		Steam.requestUserInformation(change_id, true)
		_a11y_name_followup(change_id)

	if chat_state == Steam.CHAT_MEMBER_STATE_CHANGE_ENTERED:
		print("%s has joined the lobby." % changer_name)
		_a11y(changer_name + " joined the lobby.")
	elif chat_state == Steam.CHAT_MEMBER_STATE_CHANGE_LEFT:
		GlobalVariables.steam_id_version_checked_array.erase(change_id)
		print("%s has left the lobby." % changer_name)
		_a11y(changer_name + " left the lobby.")
	elif chat_state == Steam.CHAT_MEMBER_STATE_CHANGE_KICKED:
		GlobalVariables.steam_id_version_checked_array.erase(change_id)
		print("%s has been kicked from the lobby." % changer_name)
		_a11y(changer_name + " was kicked from the lobby.")
	elif chat_state == Steam.CHAT_MEMBER_STATE_CHANGE_BANNED:
		GlobalVariables.steam_id_version_checked_array.erase(change_id)
		print("%s has been banned from the lobby." % changer_name)
	else:
		print("%s did... something." % changer_name)

	get_lobby_members()

# --- get_lobby_members(): full reimplementation (fixes a real vanilla ------
# crash bug bundled with the accessibility addition) ------------------------
# Vanilla itself has a typo bug: `GlobalVariables.
# steam_id_version_checked_ayeahrray.append(...)` (confirmed present
# byte-for-byte in vanilla_baseline — not something this repo introduced).
# That member doesn't exist, so this line throws whenever a host hasn't yet
# checked its own version. The already-shipped src/multiplayer/scripts copy
# fixes the typo to `steam_id_version_checked_array` in the same breath as
# adding the member-name publishing lines — since super() would still run
# the ORIGINAL buggy line, calling it here would silently reintroduce a
# crash the current mod doesn't have. Full reimplementation, no super call.
func get_lobby_members() -> void:
	var temp_hostname = ""
	var temp_hostid = 0

	if instance_handler != null:
		instance_handler.previous_member_steamid_array = GlobalSteam.LOBBY_MEMBERS.duplicate()

	GlobalSteam.LOBBY_MEMBERS.clear()

	var num_of_members: int = Steam.getNumLobbyMembers(GlobalSteam.LOBBY_ID)

	for this_member in range(0, num_of_members):
		var member_steam_id: int = Steam.getLobbyMemberByIndex(GlobalSteam.LOBBY_ID, this_member)
		var member_steam_name: String = Steam.getFriendPersonaName(member_steam_id)
		GlobalSteam.LOBBY_MEMBERS.append({"steam_id":member_steam_id, "steam_name":member_steam_name})
	if lobby_ui != null:
		lobby_ui.UpdatePlayerList()
	if instance_handler != null: instance_handler.current_member_steamid_array = GlobalSteam.LOBBY_MEMBERS.duplicate()
	GlobalSteam.HOST_ID = Steam.getLobbyOwner(GlobalSteam.LOBBY_ID)

	if GlobalSteam.STEAM_ID == GlobalSteam.HOST_ID:
		Steam.setLobbyData(GlobalSteam.LOBBY_ID, "member_count", str(GlobalSteam.LOBBY_MEMBERS.size()))
		# ACCESSIBILITY: publish WHO is in the lobby. Steam only reveals member
		# names to players already inside, so a searcher can't list them — unless
		# the (modded) host writes them into the lobby's public data. Ctrl+L on a
		# search result reads these back.
		var _a11y_names := []
		for _m in GlobalSteam.LOBBY_MEMBERS:
			_a11y_names.append(str(_m["steam_name"]))
		Steam.setLobbyData(GlobalSteam.LOBBY_ID, "member_names", ", ".join(_a11y_names))
		Steam.setLobbyData(GlobalSteam.LOBBY_ID, "host_name", str(Steam.getPersonaName()))
		if !(GlobalSteam.HOST_ID in GlobalVariables.steam_id_version_checked_array):
			GlobalVariables.steam_id_version_checked_array.append(GlobalSteam.HOST_ID)

	if (previous_host != GlobalSteam.HOST_ID) && (GlobalSteam.STEAM_ID == GlobalSteam.HOST_ID):
		if match_customization != null:
			GlobalSteam.lobby_player_limit = 4
			Steam.setLobbyMemberLimit(GlobalSteam.LOBBY_ID, GlobalSteam.lobby_player_limit)
			Steam.setLobbyData(GlobalSteam.LOBBY_ID, "player_limit", str(GlobalSteam.lobby_player_limit))
		if match_customization != null:
			match_customization.CheckMatchCustomizationDifferences()
	previous_host = GlobalSteam.HOST_ID
	var temp_string
	if (GlobalSteam.STEAM_ID == Steam.getLobbyOwner(GlobalSteam.LOBBY_ID)):
		temp_string = "you are the host."
	else:
		temp_string = "you are not the host."
	if instance_handler != null: instance_handler.CheckLobbyMemberArray()
	if lobby_ui != null:
		lobby_ui.UpdatePlayerList()

# === ACCESSIBILITY (all new) ================================================
func _a11y(text) -> void:
	var am = get_node_or_null("/root/AccessibilityManager")
	if am: am.announce(text)

# After Steam caches a just-joined stranger's persona (usually under a second),
# speak their actual name so "Someone joined the lobby" gets a proper follow-up.
func _a11y_name_followup(steam_id: int) -> void:
	await get_tree().create_timer(1.5, false).timeout
	var nm = str(Steam.getFriendPersonaName(steam_id)).strip_edges()
	if nm != "":
		_a11y("That was " + nm + ".")
