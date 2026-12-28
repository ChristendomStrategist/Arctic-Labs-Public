# MP_OutroManagerPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_OutroManager.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# global scripts/MP_OutroManager.gd (class_name MP_OutroManager).
extends "res://multiplayer/scripts/global scripts/MP_OutroManager.gd"

# === ACCESSIBILITY: read the end-of-match results + offer a way out ========
# The match-results screen and the "EXITING IN N" countdown are all visual, so a screen
# reader hears nothing and the auto-return feels like a dead end. Read the six award rows
# (category + winner, dots stripped) and say it will return on its own — and let Escape
# leave immediately instead of waiting out the countdown.
var _a11y_results_shown := false

# --- ShowMatchResults(): Pattern F-ish (call the same first-statement -------
# helper ourselves, then let super run it again) -----------------------------
# The original insertion needs the label text SetupStatistics() writes, and
# sits right after ShowMatchResults()'s own call to SetupStatistics() (its
# first statement) but BEFORE several seconds of animation awaits. A genuine
# Postfix (await super, then read labels) would be correct in content but
# would fire the announcement only after the whole multi-second reveal
# sequence — a real timing regression, and it would also delay
# `_a11y_results_shown = true`, so pressing Escape during that sequence
# wouldn't yet be recognized. SetupStatistics() is pure state-readout (writes
# label.text from intermed.game_state, no RNG/counters/side effects), so
# calling it a second time (once here, once again inside super's own first
# line) is harmless — it just rewrites the same text. This keeps the
# announcement at its original relative position.
func ShowMatchResults():
	SetupStatistics()
	_a11y_results_shown = true
	_a11y_match_results()
	# ShowMatchResults() awaits internally (the multi-second reveal sequence) —
	# must await the super call.
	await super.ShowMatchResults()

func _a11y_award(lbl) -> String:
	if lbl == null: return ""
	var cat = str(lbl.text).split(".", false)[0].strip_edges()
	var nm = ""
	if lbl.get_child_count() > 2 and lbl.get_child(2) != null:
		nm = str(lbl.get_child(2).text).strip_edges()
	if cat == "" or nm == "": return ""
	return cat + ", " + nm

func _a11y_match_results() -> void:
	var am = get_node_or_null("/root/AccessibilityManager")
	if am == null: return
	var parts = []
	for lbl in [label_most_damage, label_most_deaths, label_the_chimney, label_least_careful, label_most_resourceful, label_the_wealthiest]:
		var s = _a11y_award(lbl)
		if s != "": parts.append(s)
	var body = "Match results. "
	if parts.size() > 0: body += ". ".join(parts) + ". "
	am.announce(body + "It will return to the lobby on its own. Press Escape to leave now.")

# Brand new — vanilla MP_OutroManager.gd has no _input() of its own.
func _input(event):
	if not event.is_action_pressed("ui_cancel"): return
	if _a11y_results_shown and not fs:
		fs = true
		counting = false
		finished = true
		var am = get_node_or_null("/root/AccessibilityManager")
		if am != null: am.announce("Leaving the match.")
		MatchResultsFinished()
		get_viewport().set_input_as_handled()
