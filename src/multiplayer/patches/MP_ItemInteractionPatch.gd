# MP_ItemInteractionPatch.gd — patch for
# res://multiplayer/scripts/user scripts/MP_ItemInteraction.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# user scripts/MP_ItemInteraction.gd (class_name MP_ItemInteraction).
extends "res://multiplayer/scripts/user scripts/MP_ItemInteraction.gd"

# --- ReceivePacket_InteractWithItem(packet): Pattern B (leading, deliberate) -
# The insertion textually sits mid-function (after the game_state copy of
# phone_verbal_shell/index, before `is_interacting_with_item = true`), but the
# helper's OWN doc comment says it must run "BEFORE the vanilla code copies
# the packet into game_state" — it prefers the fresh packet field and only
# falls back to game_state (the PREVIOUS phone's stale reveal) when the
# packet is blank. Running this as a genuine Prefix (before super/game_state
# update at all) is what makes that documented fallback correct; running it
# textually where the diff shows would already see the NEW game_state values
# and never exercise the intended fallback. `packet` (the param) and
# `properties` (is_active/user_name/socket_number/intermediary) are not
# mutated by anything before this point either way.
func ReceivePacket_InteractWithItem(packet: Dictionary):
	if packet.socket_number == properties.socket_number:
		_a11y_announce_item_use(packet)
	super.ReceivePacket_InteractWithItem(packet)

# --- ReceivePacket_InteractWithItem_Secondary(packet): Pattern C (member ---
# state unmutated before insertion, hoisted to Prefix) ----------------------
# Reads only `packet` and `properties` fields untouched by
# `properties.has_turn = false` (the one statement before the insertion).
func ReceivePacket_InteractWithItem_Secondary(packet: Dictionary):
	if packet.socket_number == properties.socket_number:
		_a11y_announce_item_secondary(packet)
	super.ReceivePacket_InteractWithItem_Secondary(packet)

# === ACCESSIBILITY: multiplayer item-use narration (all new) ===============
# This runs only on the instance whose socket matches the player who used the item, so
# it speaks exactly once per use on each client. It says who used what; for beer it
# names the ejected shell (and logs it to the F4 history). The magnifying glass and
# burner phone reveal their shell ONLY to the player who used them (it's private info).
const _A11Y_ITEM_NAMES := {
	1: "the handsaw", 2: "the magnifying glass", 3: "the jammer", 4: "cigarettes",
	5: "beer", 6: "the burner phone", 8: "adrenaline", 9: "the inverter",
	10: "the turn order remote",
}

func _a11y_am():
	return get_node_or_null("/root/AccessibilityManager")

func _a11y_user_name() -> String:
	if properties.is_active: return "You"
	var n = str(properties.user_name).strip_edges()
	return n if n != "" else ("Player " + str(properties.socket_number + 1))

var _a11y_last_use_line := ""
var _a11y_last_use_at := 0.0

func _a11y_announce_item_use(packet: Dictionary) -> void:
	var am = _a11y_am()
	if am == null: return
	# Duplicate-delivery guard: the same use announced twice within a second
	# ("yael_g uses cigarettes" x2 in the 07-04 log) reads as a different event.
	var _use_key = str(packet.get("item_id", 0)) + "|" + str(packet.get("socket_number", -1)) + "|" + str(packet.get("local_grid_index", -1))
	var _now = Time.get_ticks_msec() / 1000.0
	if _use_key == _a11y_last_use_line and (_now - _a11y_last_use_at) < 1.0:
		return
	_a11y_last_use_line = _use_key
	_a11y_last_use_at = _now
	var who = _a11y_user_name()
	var verb = "use" if properties.is_active else "uses"
	var id = int(packet.get("item_id", 0))
	var item = _A11Y_ITEM_NAMES.get(id, "an item")
	var shell = str(packet.get("current_shell_in_chamber", "")).strip_edges().to_lower()
	match id:
		5:	# beer — everyone learns which shell got racked out
			var msg = who + " " + verb + " beer."
			if shell == "live" or shell == "blank":
				msg += " Ejected a " + shell + " round."
				am.record_ejected_shell("player" if properties.is_active else "dealer", shell)
			am.announce(msg, false)
		2:	# magnifying glass — only the user learns the shell
			if properties.is_active and (shell == "live" or shell == "blank"):
				am.announce("You use the magnifying glass. The chambered shell is " + shell + ".", false)
			else:
				am.announce(who + " " + verb + " the magnifying glass.", false)
		6:	# burner phone — read the reveal from the PACKET FIRST. This hook runs at the
			# TOP of ReceivePacket_InteractWithItem, BEFORE the vanilla code copies the
			# packet into game_state — so game_state still holds the PREVIOUS phone's
			# reveal here. Preferring game_state meant the first phone of a match was
			# right and every later one spoke the OLD shell (the "phones don't work
			# consistently" bug). The packet always carries THIS use's fresh data
			# (verified in the host log: phone_verbal_shell/index are stamped).
			if properties.is_active:
				var ps = str(packet.get("phone_verbal_shell", "")).strip_edges().to_lower()
				var pi = int(packet.get("phone_verbal_index", -1))
				if ps != "live" and ps != "blank":
					# packet blank (shouldn't happen for the actor) — try game_state
					var bgs = properties.intermediary.game_state
					ps = str(bgs.MAIN_phone_verbal_shell).strip_edges().to_lower()
					pi = int(bgs.MAIN_phone_verbal_index)
				if (ps == "live" or ps == "blank") and pi >= 1:
					# MAIN_phone_verbal_index is ALREADY 1-based (the game does
					# randindex += 1 when it picks it), so DON'T add another 1 —
					# that was reporting "shell 5" in a 4-shell shotgun.
					am.announce("You use the burner phone. Shell number " + str(pi) + " is " + ps + ".", false)
				else:
					# GetBurnerPhone_VerbalIndex returns -1 when 2 or fewer shells
					# remain — the game shows "How unfortunate" and tells you nothing.
					am.announce("You use the burner phone. How unfortunate. With two or fewer shells left, the phone has nothing to tell you.", false)
			else:
				am.announce(who + " " + verb + " the burner phone.", false)
		1:	am.announce(who + " " + verb + " the handsaw. The next shot deals double damage.", false)
		9:	# inverter flips the chambered shell.
			if shell == "live" or shell == "blank":
				# Keep the remaining live/blank tally right for EVERY player, not just
				# the one who used it — the packet broadcasts the pre-flip chamber, so
				# every client can adjust. (Only tracking the local player's inverters
				# left the A/S counts wrong after an OPPONENT inverted.)
				if am.has_method("mp_shell_inverted"): am.mp_shell_inverted(shell == "blank")
			if properties.is_active:
				# FAIRNESS: never name the resulting shell — that revealed the chambered
				# type, which a sighted player cannot see. Only confirm the flip happened.
				am.announce("You use the inverter. The chambered shell is flipped.", false)
			else:
				am.announce(who + " " + verb + " the inverter. The chambered shell was flipped.", false)
		10:	am.announce(who + " " + verb + " the turn order remote. Turn order flipped.", false)
		_:	am.announce(who + " " + verb + " " + item + ".", false)

func _a11y_announce_item_secondary(packet: Dictionary) -> void:
	var am = _a11y_am()
	if am == null: return
	if int(packet.get("item_id", 0)) != 3: return   # only the jammer names a target here
	var who = _a11y_user_name()
	var verb = "jam" if properties.is_active else "jams"
	var tname = _a11y_socket_name(int(packet.get("item_selected_socket_number", -1)))
	# Say who actually SKIPS — "yael_g jams you. They skip their next turn" read as
	# if the jammer skipped. The TARGET skips: phrase it from the listener's side.
	var skip_part = "You will skip your next turn." if tname == "you" else (tname.capitalize() + " will skip their next turn.")
	am.announce(who + " " + verb + " " + tname + ". " + skip_part, false)

func _a11y_socket_name(socket: int) -> String:
	if socket < 0: return "an opponent"
	if properties.is_active and socket == properties.socket_number: return "you"
	if properties.intermediary != null and properties.intermediary.instance_handler != null:
		for p in properties.intermediary.instance_handler.instance_property_array:
			if p != null and p.socket_number == socket:
				if p.is_active: return "you"
				var n = str(p.user_name).strip_edges()
				return n if n != "" else ("Player " + str(socket + 1))
	return "Player " + str(socket + 1)
