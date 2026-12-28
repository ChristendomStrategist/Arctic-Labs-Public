# MP_LobbyUIPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_LobbyUI.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# global scripts/MP_LobbyUI.gd (class_name MP_LobbyUI).
#
# Second-most heavily modified MP file. Almost every touched function
# replaces the pattern
#   if GlobalVariables.controllerEnabled or cursor.controller_active:
#       X.grab_focus()
#   cursor.controller.previousFocus = X
# with a single `_a11y_focus(X)` call that grabs UNCONDITIONALLY (a screen
# reader user is never in "controller mode", so the vanilla gate left blind
# players with no focused control at all). That's a genuine behavior
# replacement, not an addition, so every affected function is reproduced in
# full rather than wrapped with Prefix/Postfix around super().
extends "res://multiplayer/scripts/global scripts/MP_LobbyUI.gd"

# --- _process(delta): Pattern A (trailing) ----------------------------------
func _process(delta):
	super._process(delta)
	_a11y_focus_watchdog()

# --- FailsafeFocusUI(): full reimplementation (grab logic replaced) --------
func FailsafeFocusUI():
	if !fs_focus_ui:
		if cursor.controller.previousFocus == button_class_start and button_class_start.get_parent().visible == false:
			_a11y_focus(GetFirstUIFocus())
			fs_focus_ui = true

# --- EnterMatchCustomization(): full reimplementation ----------------------
func EnterMatchCustomization():
	ui_parent_lobby_home.visible = false
	ui_parent_match_customization.visible = true
	match_customization.OnMatchCustomizationEnter()
	_a11y_focus(ui_match_customization_first_focus)
	_a11y("Match settings. Up and down move between settings, left and right change the value. Page up and down jump between groups. R randomizes a setting. Enter activates save, cancel, or revert.")

# --- EnterLobbySearch(): full reimplementation -----------------------------
func EnterLobbySearch():
	ui_parent_lobby_home.visible = false
	parent_lobby_search.visible = true
	_a11y_focus(first_focus_lobby_search)
	matchmaking.OnLobbySearchEnter()
	_a11y("Lobby search. Searching for public lobbies.")

# --- ExitLobbySearch(): full reimplementation ------------------------------
func ExitLobbySearch():
	parent_lobby_search.visible = false
	ui_parent_lobby_home.visible = true
	_a11y_focus(GetFirstUIFocus())

# --- ExitMatchCustomization(): full reimplementation -----------------------
func ExitMatchCustomization():
	ui_parent_match_customization.visible = false
	ui_parent_lobby_home.visible = true
	_a11y_focus(GetFirstUIFocus())

# --- ShortIntro(): full reimplementation (awaits internally) --------------
func ShortIntro():
	await get_tree().create_timer(.1, false).timeout
	animator_intro.play("short intro")
	speaker_music.play()
	await get_tree().create_timer(2.5, false).timeout
	GlobalVariables.cursor_state_after_toggle = true
	cursor.SetCursor(true, true)
	if !lobby.viewing_popup:
		_a11y_focus(GetFirstUIFocus())
	await get_tree().create_timer(.3, false).timeout
	if GlobalVariables.lobby_id_found_in_command_line != 0:
		lobby.join_lobby(GlobalVariables.lobby_id_found_in_command_line)

# --- LongIntro(): full reimplementation (awaits internally) ---------------
func LongIntro():
	await get_tree().create_timer(.1, false).timeout
	animator_intro.play("intro1")
	speaker_music.play()
	speaker_intro.play()
	await get_tree().create_timer(7, false).timeout
	GlobalVariables.cursor_state_after_toggle = true
	cursor.SetCursor(true, true)
	_a11y_focus(GetFirstUIFocus())
	_a11y("Multiplayer lobby.")

# --- ShowPopupWindow(with_message): full reimplementation (awaits) --------
# Also reads the popup's actual message — vanilla only ever focused the
# Close button, so whatever error text triggered the popup was completely
# silent.
func ShowPopupWindow(with_message: String):
	await get_tree().create_timer(.1, false).timeout
	lobby.viewing_popup = true
	animator_popup.play("show")
	ui_label_popup.text = with_message
	ui_parent_popup_window.visible = true
	_a11y_focus(button_class_popup_close)
	_a11y(with_message + ". Press Enter to close.")

# --- ClosePopupWindow(): full reimplementation (awaits) --------------------
func ClosePopupWindow():
	if GlobalVariables.returning_to_main_menu_on_popup_close:
		ExitAfterClosingPopupWindow()
		GlobalVariables.returning_to_main_menu_on_popup_close = false
	lobby.viewing_popup = false
	animator_popup.play("hide")
	await get_tree().create_timer(.26, false).timeout
	ui_parent_popup_window.visible = false
	_a11y_focus(GetFirstUIFocus())

# === ACCESSIBILITY (all new) ================================================

# ── Focus watchdog ───────────────────────────────────────────────────────
# The one-shot grabs above fire at the right moments, but focus still ends up
# null (e.g. the Host button that had focus hides the instant you create a
# lobby, and nothing re-grabs). A blind player then has NO focused control and
# the menu goes dead. This keeps a focused control alive whenever a lobby screen
# is visible: if focus is null, restore it — preferring the LAST focused control
# (so the player keeps their place) and falling back to the screen's first
# control. It only acts when focus is already null, so it never yanks focus off
# a button the player navigated to (no announce spam — grabbing an already-
# focused control re-fires nothing).
func _a11y_focus_watchdog() -> void:
	if get_viewport().gui_get_focus_owner() != null:
		return
	var want: Control = null
	# Prefer the control the player was last on, if it's still usable.
	if cursor != null and cursor.controller != null:
		var pf = cursor.controller.previousFocus
		if pf != null and is_instance_valid(pf) and pf is Control \
				and pf.is_visible_in_tree() and pf.focus_mode != Control.FOCUS_NONE:
			want = pf
	# Otherwise, the first control of whichever lobby screen is open.
	if want == null:
		if ui_parent_popup_window != null and ui_parent_popup_window.visible:
			want = button_class_popup_close
		elif parent_lobby_search != null and parent_lobby_search.visible:
			want = first_focus_lobby_search
		elif ui_parent_match_customization != null and ui_parent_match_customization.visible:
			want = ui_match_customization_first_focus
		elif ui_parent_lobby_home != null and ui_parent_lobby_home.visible:
			want = GetFirstUIFocus()
	if want != null and is_instance_valid(want) and want.is_visible_in_tree():
		want.grab_focus()

# ── Focus helper ─────────────────────────────────────────────────────────
# A screen-reader user is never in "controller mode", so the vanilla lobby only
# grabbed keyboard focus `if controllerEnabled or controller_active` — which left
# blind players with NO focused button (they had to mouse/OCR-click the first
# option before anything worked). We grab unconditionally and mirror it into the
# controller's previousFocus so the game's own keyboard nav stays in sync.
func _a11y_focus(ctrl: Control) -> void:
	if ctrl == null: return
	ctrl.grab_focus()
	if cursor != null and cursor.controller != null:
		cursor.controller.previousFocus = ctrl

func _a11y(text: String) -> void:
	var am = get_node_or_null("/root/AccessibilityManager")
	if am != null: am.announce(text)

# === ACCESSIBILITY: universal Escape = go back one level ===================
# The multiplayer lobby has on-screen back buttons that are easy to lose with a screen
# reader, and some screens (lobby search, match settings) effectively had none reachable.
# Escape now always backs out one layer — closing the open popup / search / settings, then
# leaving the lobby, then exiting to the main menu — announcing each step. It only consumes
# Escape when it actually acts, so it never swallows the key during intros etc.
# Brand new — vanilla MP_LobbyUI.gd has no _input() of its own.
func _input(event):
	if not event.is_action_pressed("ui_cancel"): return
	if ui_parent_popup_window != null and ui_parent_popup_window.visible:
		_a11y("Closed.")
		ClosePopupWindow()
	elif parent_lobby_search != null and parent_lobby_search.visible:
		_a11y("Closed lobby search.")
		ExitLobbySearch()
	elif ui_parent_match_customization != null and ui_parent_match_customization.visible:
		_a11y("Closed match settings.")
		ExitMatchCustomization()
	elif ui_parent_lobby_home != null and ui_parent_lobby_home.visible:
		if GlobalSteam.LOBBY_ID != 0:
			_a11y("Leaving the lobby.")
			lobby.leave_lobby()
		else:
			_a11y("Returning to the main menu.")
			ExitToMainMenu()
	else:
		return  # nothing to back out of — let the key through
	get_viewport().set_input_as_handled()
