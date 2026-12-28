# CrtManagerPatch.gd — patch for res://scripts/CrtManager.gd
#
# Three independent insertion points, all Pattern A (trailing addition):
# 1. _unhandled_input(event): a new F4-to-read-stats branch appended after
#    the vanilla ui_left/ui_right handling — doesn't touch/depend on any of
#    the earlier branches, and non of them return early, so it's a pure
#    trailing addition. No awaits in this function.
# 2. CycleWindow(): the announce is the LAST statement, after the vanilla
#    window-switch bookkeeping — reads `window_index`, a member the function
#    itself just finished updating, so reading it in a Postfix (after super)
#    gets the correct final value. No awaits in this function.
# 3. Bootup(): the announce is the LAST statement, after `viewing = true`.
#    This function IS a coroutine (many `await get_tree().create_timer(...)`
#    calls throughout) — must `await super.Bootup()`.
extends "res://scripts/CrtManager.gd"

func _unhandled_input(event):
	super._unhandled_input(event)
	# ACCESSIBILITY: F4 to read stats
	if event is InputEventKey and event.pressed and event.keycode == KEY_F4 and viewing:
		_announce_stats()

func CycleWindow():
	super.CycleWindow()
	# ACCESSIBILITY: Announce current window
	_announce_crt_window()

func Bootup():
	await super.Bootup()
	# ACCESSIBILITY: Announce CRT is ready
	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		am.announce("Terminal ready. Your Stats. Use left and right to navigate, enter to cycle windows, escape to exit. Press F4 to hear stats.")

func _announce_crt_window():
	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		var window_names = ["Top Scores", "Overview", "Friends", "Your Stats"]
		am.announce(window_names[window_index])

func _announce_stats():
	var am = get_node_or_null("/root/AccessibilityManager")
	if am == null:
		return
	# Read stats from the board labels
	var stats_text = "Your stats. "
	if board.stat_shotsFired:
		stats_text += "Shots fired: " + board.stat_shotsFired.text + ". "
	if board.stat_shellsEjected:
		stats_text += "Shells ejected: " + board.stat_shellsEjected.text + ". "
	if board.stat_doorsKicked:
		stats_text += "Doors kicked: " + board.stat_doorsKicked.text + ". "
	if board.stat_cigSmoked:
		stats_text += "Cigarettes smoked: " + board.stat_cigSmoked.text + ". "
	if board.stat_roundsBeat:
		stats_text += "Rounds beat: " + board.stat_roundsBeat.text + ". "
	if board.stat_mlDrank:
		stats_text += "Milliliters drank: " + board.stat_mlDrank.text + ". "
	if board.stat_totalCash:
		stats_text += "Total cash: " + board.stat_totalCash.text + "."
	am.announce(stats_text)
