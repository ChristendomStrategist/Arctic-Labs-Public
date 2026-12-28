# MP_Matchmaking_ResultPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_Matchmaking_Result.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# global scripts/MP_Matchmaking_Result.gd (class_name MP_Matchmaking_Result).
extends "res://multiplayer/scripts/global scripts/MP_Matchmaking_Result.gd"

# --- Set(lobby_number, player_count, player_limit): Pattern A (trailing) ----
# Original insertion is the last statement in the function. Give the search-
# result row a spoken label via a11y_label_override (NOT `alias` — `alias`
# drives the row's join action through Pipe(), so overwriting it would break
# joining). No awaits in the original body.
func Set(lobby_number: int, player_count: String, player_limit: String):
	super.Set(lobby_number, player_count, player_limit)
	if button_class != null:
		button_class.a11y_label_override = "Lobby %s, %s of %s players. Enter to join" % [str(lobby_number), str(player_count), str(player_limit)]
