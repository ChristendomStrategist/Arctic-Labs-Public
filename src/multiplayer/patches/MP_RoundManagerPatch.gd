# MP_RoundManagerPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_RoundManager.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# global scripts/MP_RoundManager.gd (class_name MP_RoundManager).
extends "res://multiplayer/scripts/global scripts/MP_RoundManager.gd"

# --- PacketSort(dict): Pattern E (branch-mirrored Prefix) -------------------
# The original insertion reads game_state.MAIN_active_round_index right after
# PacketSort itself sets it, inside the "first round routine" match arm — but
# that assignment is literally `game_state.MAIN_active_round_index =
# dict.active_round_index`, i.e. just copying an unmutated field straight off
# this function's own `dict` parameter. So instead of needing to wait for the
# assignment to happen, the value is read directly off `dict`, gated on the
# same match-arm condition PacketSort itself branches on
# (`dict.values()[1] == "first round routine"`), before the giant original
# coroutine runs at all. PacketSort() awaits internally in nearly every arm —
# must await the super call.
func PacketSort(dict: Dictionary):
	if dict.values()[1] == "first round routine":
		var _am = get_node_or_null("/root/AccessibilityManager")
		if _am: _am.announce("Round " + str(dict.active_round_index + 1) + ".", false, false)
	await super.PacketSort(dict)

# --- LoadShotgun(): full reimplementation (state mutated between entry and --
# the insertion point by a call this file doesn't own) ----------------------
# The announcement needs game_state.MAIN_active_sequence_dict, which
# shell_loader.SpawnShells() (defined in MP_ShellLoader.gd — NOT one of this
# phase's 13 files, out of scope to patch) fills in as a SIDE EFFECT of the
# very call the insertion sits right after. Pattern F (retarget to the
# helper) isn't available since the helper lives in an unconverted file, and
# a genuine Postfix (await the whole function, then read the state) would
# fire the announcement ~4+ seconds late — after the shell reveal has already
# played AND hidden again, and after PassTurn() has already run. So the
# function body is reproduced verbatim instead, with only the accessibility
# block added exactly where the diff places it (right after SpawnShells(),
# before the reveal animation). LoadShotgun() awaits internally throughout —
# reproduced here as a coroutine the same way, so callers that `await` it
# still block correctly.
func LoadShotgun():
	print("loading shotgun ...")
	game_state.FreeLookCameraForAllUsers_Disable()
	animator_shell_sequence_machine.play("RESET")
	centerpiece.MoveToLoadingDock()
	intermed.intermed_properties.cam.BeginLerp("sequence socket_" + str(intermed.intermed_properties.socket_number), true)
	await get_tree().create_timer(.7, false).timeout
	shell_loader.SpawnShells()
	# ACCESSIBILITY: auto-announce the shell count on reload, like SP / double-or-nothing.
	var _am = get_node_or_null("/root/AccessibilityManager")
	if _am and game_state.MAIN_active_sequence_dict is Dictionary:
		# CLIENTS only get "sequence"/"sequence_visible" (the host hides the real
		# order under "sequence_in_shotgun"); count from whichever is present.
		var _seq = null
		for _k in ["sequence_in_shotgun", "sequence", "sequence_visible"]:
			if game_state.MAIN_active_sequence_dict.has(_k) and game_state.MAIN_active_sequence_dict[_k] is Array:
				_seq = game_state.MAIN_active_sequence_dict[_k]
				break
		if _seq != null:
			var _live = 0
			var _blank = 0
			for s in _seq:
				if str(s) == "live": _live += 1
				elif str(s) == "blank": _blank += 1
			var _tot = _live + _blank
			if _tot > 0:
				_am.announce("Shotgun loaded. %d shell%s. %d live, %d blank." % [_tot, ("" if _tot == 1 else "s"), _live, _blank], false)
				# Seed the mod's remaining-shell tally so A/S decrement as shells fire
				# (the visible sequence we just counted never shrinks on clients).
				if _am.has_method("mp_shells_loaded"): _am.mp_shells_loaded(_live, _blank)
	animator_shell_sequence_machine.play("move up")
	speaker_sequence_machine.stream = sound_show
	speaker_sequence_machine.play()
	await get_tree().create_timer(game_state.MAIN_sequence_visible_duration, false).timeout
	speaker_sequence_machine.stream = sound_hide
	speaker_sequence_machine.play()
	animator_shell_sequence_machine.play_backwards("move up")
	await get_tree().create_timer(1.3, false).timeout
	await get_tree().create_timer(.4, false).timeout
	passing_turn_from_dock = true
	PassTurn(game_state.MAIN_active_first_turn_socket)
	game_state.MAIN_shotgun_loading_in_progress = false
	if !fs:
		if game_state.MAIN_active_environmental_event == "ice machine":
			intermed.environmental_event.StartIceMachine()

# --- PassTurn(to_socket): read-only re-derivation of a function-local -------
# from an unmutated parameter, hoisted to Prefix ------------------------
# `active_properties` is a local found by scanning
# `intermed.instance_handler.instance_property_array` for the socket
# matching `to_socket` (the param) — a pure, side-effect-free search with no
# RNG/counters, so it's safe to re-run before calling super. Mirrors the
# vanilla early-return (`if active_properties == null: ... return`) so the
# announcement only fires on the path that would have reached it.
# PassTurn() awaits internally — must await the super call.
func PassTurn(to_socket: int):
	var _active_properties: MP_UserInstanceProperties = null
	for i in intermed.instance_handler.instance_property_array:
		if i.socket_number == to_socket:
			_active_properties = i
			break
	if _active_properties != null:
		_announce_mp_turn(_active_properties)
	await super.PassTurn(to_socket)

# === ACCESSIBILITY (all new) ================================================
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_mp_turn(properties: MP_UserInstanceProperties):
	var am = _get_accessibility_manager()
	if am:
		var player_name = properties.user_name if properties.user_name != "" else "Player " + str(properties.socket_number + 1)
		if properties.is_active:
			am.announce("Your turn.", false)
		else:
			am.announce(player_name + "'s turn.", false)
