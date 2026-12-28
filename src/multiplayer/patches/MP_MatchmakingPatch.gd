# MP_MatchmakingPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_Matchmaking.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# global scripts/MP_Matchmaking.gd (class_name MP_Matchmaking).
extends "res://multiplayer/scripts/global scripts/MP_Matchmaking.gd"

# --- ToggleSearchRange(): Pattern D narrow exception (predict a simple, -----
# deterministic member mutation instead of falling back to Postfix) ---------
# Original insertion sits between `search_range = range_array[range_index]`
# and the trailing `RefreshList()` call, so it's neither a pure Prefix (the
# NEW range_index/search_range aren't known yet at function entry) nor a
# trivial trailing Postfix (RefreshList() would then run before the
# announcement instead of after, and RefreshList() itself has no awaits so
# that reordering is avoidable). The only thing mutated between entry and the
# insertion point is a simple, side-effect-free toggle
# (`range_index = range_index != 2 ? range_index+1 : 0`) with nothing able to
# touch it concurrently — CONVENTIONS.md §7 Pattern D's named exception for
# exactly this shape. Predicting it here (without touching the real
# range_index/search_range members) keeps the announcement in its original
# relative position, before RefreshList().
func ToggleSearchRange():
	var _predicted_index = (range_index + 1) if range_index != 2 else 0
	var _predicted_range = range_array[_predicted_index]
	var spoken := "worldwide"
	if _predicted_range == "near": spoken = "near you"
	elif _predicted_range == "far": spoken = "far, your wider region"
	_a11y("Search range: " + spoken + ". Searching again.")
	super.ToggleSearchRange()

# --- OnLobbyList(list): Postfix + pure re-derivation from the parameter -----
# The original insertion needs `index` and `invalid_list_array.size()` —
# locals computed inside the vanilla loop over `list`, not readable after the
# function returns. Unlike a member/RNG value, re-deriving them here is safe:
# it only re-runs the SAME read-only Steam.getLobbyData() queries against the
# same `list` parameter, with no side effects and nothing stateful/random, so
# duplicating it doesn't risk double-firing anything. Runs after super() so
# the result rows already exist on screen when the count is announced.
func OnLobbyList(list):
	super.OnLobbyList(list)
	var index = 0
	var invalid_list_array = []
	for lobby in list:
		if Steam.getLobbyData(lobby, "member_count") == "" or Steam.getLobbyData(lobby, "player_limit") == "":
			invalid_list_array.append(0)
			continue
		index += 1
	if list == [] or invalid_list_array.size() == list.size():
		_a11y("No lobbies found. Press Refresh to search again, or change the range.")
	else:
		_a11y("%d %s found. Arrow down to a lobby, then Enter to join." % [index, ("lobby" if index == 1 else "lobbies")])

# ACCESSIBILITY: route a line to the player's screen reader via the autoload.
func _a11y(text: String) -> void:
	var am = get_node_or_null("/root/AccessibilityManager")
	if am != null: am.announce(text)
