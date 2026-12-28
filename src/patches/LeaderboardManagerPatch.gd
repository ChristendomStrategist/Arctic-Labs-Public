# LeaderboardManagerPatch.gd — patch for res://scripts/LeaderboardManager.gd
#
# The original insertion builds `_a11y_lines` INSIDE the same per-row `for`
# loop UpdateDisplay() already runs (to reuse loop-local `active_rank`,
# `playername`, `active_score`), then announces once after the loop. Those
# specific locals don't survive past the function, but everything they're
# derived from does, and none of it is mutated by UpdateDisplay() itself:
#   - `active_result_array` (member) — only read here, reassigned elsewhere
#     (_on_leaderboard_scores_downloaded), so it's the exact same array
#     before and after `super.UpdateDisplay()` runs.
#   - `active_rank`/`steam_id` are fields ON each result object (unmutated).
#   - `active_score` is a pure, deterministic decode of `details` (also a
#     field on the result object) — `sc = details[0]; sc *= 2` per
#     `details[1]-1` — no RNG, safe to recompute.
#   - `Steam.getFriendPersonaName(id)` is a stateless lookup, safe to call
#     again after the fact.
#   - `display_instances_act` (member) is reassigned partway through
#     UpdateDisplay() itself (to `display_instances` or `display_instances_alt`
#     depending on `checking_overview`), but reading it AFTER `super.
#     UpdateDisplay()` returns gets the exact same final value super used for
#     its own loop bound, since nothing after touches it again.
# So this is a Postfix that re-derives the announcement purely from stable
# members — not a full duplicate, and not a fragile "observe-and-diff" either:
# every value it reads is either untouched or independently, deterministically
# recomputable. No `await` in UpdateDisplay()'s vanilla body, so no `await`
# needed on the super call.
extends "res://scripts/LeaderboardManager.gd"

func UpdateDisplay():
	super.UpdateDisplay()

	if (crt.has_exited): return

	# ACCESSIBILITY (#11): collect entries to read aloud
	var _a11y_lines = []
	for i in range(display_instances_act.size()):
		if i >= active_result_array.size() or active_result_array[i] == null: continue
		var details = active_result_array[i].details
		if (details.size() != 2):
			details = [0, 0]
		var init = details[0]
		var beaten = details[1]
		var sc = init
		for s in range(beaten - 1): sc *= 2
		var active_score = sc
		var active_id = active_result_array[i].steam_id
		var active_rank = active_result_array[i].global_rank
		var playername = Steam.getFriendPersonaName(active_id)
		_a11y_lines.append("Rank " + str(active_rank) + ", " + str(playername) + ", " + str(active_score))

	# ACCESSIBILITY (#11): read the visible leaderboard page aloud once it populates.
	var _am = get_node_or_null("/root/AccessibilityManager")
	if _am:
		var _hdr = ""
		if checking_overview and text_globalpos != null:
			_hdr = "Your position " + str(text_globalpos.text) + ". "
		if _a11y_lines.is_empty():
			_am.announce(_hdr + "No entries on this page.")
		else:
			_am.announce(_hdr + ", ".join(_a11y_lines))
