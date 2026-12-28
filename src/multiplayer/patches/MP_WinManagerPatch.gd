# MP_WinManagerPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_WinManager.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# global scripts/MP_WinManager.gd (class_name MP_WinManager).
extends "res://multiplayer/scripts/global scripts/MP_WinManager.gd"

# --- WinRoutine(winning_socket_number): Pattern B (leading) -----------------
# Original insertion is the SECOND statement in the function (right after the
# print, before the cash-award loop even starts) and reads only
# `winning_socket_number` (the param) plus roundManager.game_state /
# instance_handler.instance_property_array — none of which are mutated before
# this point (the loop that mutates per-player cash hasn't run yet). Safe to
# fire as a genuine Prefix, before calling super at all.
# WinRoutine() awaits internally (several create_timer awaits) — must await
# the super call per CONVENTIONS.md §6, even though no caller in this repo
# currently awaits WinRoutine() itself (MP_RoundManager.gd:218 fires it
# fire-and-forget) — a future/other caller relying on the wait must not
# silently stop blocking.
func WinRoutine(winning_socket_number: int = -1):
	_a11y_announce_win(winning_socket_number)
	await super.WinRoutine(winning_socket_number)

# === ACCESSIBILITY: announce the multiplayer round / game winner (new) =====
func _a11y_announce_win(winning_socket_number: int) -> void:
	var am = get_node_or_null("/root/AccessibilityManager")
	if am == null: return
	var is_final = roundManager.game_state.MAIN_active_round_index == GlobalVariables.debug_round_index_to_end_game_at
	var you_won = false
	var winner_name = "Player " + str(winning_socket_number + 1)
	for i in instance_handler.instance_property_array:
		if i != null and i.socket_number == winning_socket_number:
			if i.is_active: you_won = true
			var n = str(i.user_name).strip_edges()
			if n != "": winner_name = n
			break
	var who = "You" if you_won else winner_name
	var prize = ""
	if you_won:
		var cash_txt = ""
		match roundManager.game_state.MAIN_active_round_index:
			0: cash_txt = "70,000"
			1: cash_txt = "75,000"
			2: cash_txt = "80,000"
		if cash_txt != "": prize = " You won " + cash_txt + " dollars."
	if is_final:
		am.announce(who + (" win the game!" if you_won else " wins the game.") + prize + " Game over.")
	else:
		am.announce(who + (" win the round." if you_won else " wins the round.") + prize)
