# MP_ButtonClassMainPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_ButtonClassMain.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# global scripts/MP_ButtonClassMain.gd (class_name MP_ButtonClassMain).
extends "res://multiplayer/scripts/global scripts/MP_ButtonClassMain.gd"

# ACCESSIBILITY: a spoken label that OVERRIDES what the screen reader announces for
# this button WITHOUT touching `alias` (which drives the button's action via Pipe).
# Set by dynamic rows like lobby-search results so they can read "Lobby 1, 2 of 4
# players" while still joining on Enter. Brand new member, no vanilla equivalent.
var a11y_label_override: String = ""

# --- SetupInMainScene(): Pattern B (leading guard clause) -------------------
# Original insertion is a literal first-line early return
# (`if intermediary == null: return`) guarding against focus landing on a
# button before its `intermediary` export is wired during match load. Nothing
# after it in the function is needed to evaluate the guard, and it doesn't
# change what runs when the guard doesn't trip — a clean Prefix.
func SetupInMainScene():
	if intermediary == null: return
	super.SetupInMainScene()

# --- OnMouseEnter(): full reimplementation (statements changed, not just ---
# inserted) -------------------------------------------------------------
# This one can't be a clean Prefix/Postfix around super(): TWO of vanilla's
# own statements are modified in place (both `active_cursor_manager....` and
# `active_speaker_hover.play()` get null-guards, fixing a real crash — focus
# landing on a slot before its helpers are wired mid-match-load, e.g. a key
# pressed during the load animation, used to hard-crash the mod), and the new
# `_a11y_announce()` / `_a11y_announce_after_raycast()` calls are gated on
# which of the two top-level branches vanilla took. Calling super() first
# would already have crashed on the null derefs vanilla doesn't guard, so the
# whole body is reproduced here instead, with only those two lines changed
# and the announce calls added at their original spots.
func OnMouseEnter():
	GlobalVariables.current_button_hovered_over = button
	if is_emulating_mouse_in_main:
		SetUI(true)
		if (overridingMouseRaycast):
			mouseRaycast.GetRaycastOverride(mouseRaycastVector)
		_a11y_announce_after_raycast()   # raycast sets the hovered item on the NEXT physics frame
		return
	_a11y_announce()
	# ACCESSIBILITY: null-guard so focus landing on a button before its helper
	# nodes are wired (during the match-load animation) can't crash the script
	# and take the mod down when a key is pressed mid-load.
	if active_cursor_manager != null: active_cursor_manager.SetCursorImage("hover")
	if ui_element_to_affect != null:
		ui_element_to_affect.modulate.a = ui_element_to_affect_hover_transparency
	if active_speaker_hover != null: active_speaker_hover.play()

# --- OnMouseExit(): full reimplementation (one statement null-guarded) -----
# Same reasoning as OnMouseEnter — the only change is wrapping
# active_cursor_manager.SetCursorImage("point") in a null check, which can't
# be layered around a super() call since it modifies vanilla's own statement
# rather than adding before/after it.
func OnMouseExit():
	GlobalVariables.current_button_hovered_over = null
	if is_emulating_mouse_in_main:
		SetUI(false)
	if ui_element_to_affect != null:
		ui_element_to_affect.modulate.a = 1
	if active_cursor_manager != null: active_cursor_manager.SetCursorImage("point")

# === ACCESSIBILITY: multiplayer button labeling (all new, no vanilla equivalents) ===

# Announce this multiplayer button when it gains focus. Reads the visible label
# (the Button's text or a Label child) so the screen reader says e.g.
# "Host Table", falling back to the internal alias.
func _a11y_announce():
	var am = get_node_or_null("/root/AccessibilityManager")
	if am == null: return
	am.announce_menu_item(_a11y_label())

# Combat item slots resolve their item from the mouse-raycast result, which the
# interaction manager only updates on the NEXT physics frame after the raycast
# override. Wait two physics frames so the hovered item reflects THIS slot before
# we read its name (otherwise it reads stale and falls back to "button").
func _a11y_announce_after_raycast():
	# Deterministic labels (our grid slots, action prompts, adrenaline grid) come
	# straight from game_state / the button name — they don't depend on the raycast
	# at all. Announce them INSTANTLY so rapid arrowing feels snappy; only the
	# raycast-resolved fallback needs to wait the two physics frames (the "spam
	# arrows and the speech lags behind" report).
	var quick := _a11y_grid_slot_label()
	if quick == "": quick = _a11y_action_label()
	if quick == "": quick = _a11y_adrenaline_label()
	if quick != "":
		var am = get_node_or_null("/root/AccessibilityManager")
		if am != null: am.announce_menu_item(quick)
		return
	await get_tree().physics_frame
	await get_tree().physics_frame
	if is_instance_valid(self):
		_a11y_announce()

func _a11y_matchmaking():
	# The lobby-search matchmaking node holds the current search_range; find it by class.
	var found = get_tree().get_root().find_children("*", "MP_Matchmaking", true, false)
	return found[0] if found.size() > 0 else null

func _a11y_label() -> String:
	# A dynamic caller (e.g. a lobby-search result row) can override the spoken
	# label without disturbing `alias`, which the button needs to fire its action.
	if a11y_label_override != "":
		return a11y_label_override
	var _al := str(alias).to_lower()
	var _nm := str(name).to_lower()
	# The friends-only TOGGLE shows its state as checkbox VISIBILITY, not text — read the
	# real flag so it speaks "on/off". EXCLUDE the "invite friends" button, which also
	# contains "friends": it was wrongly reading "Friends only, on/off" — the same label
	# as the toggle. Invite falls through to its own name below.
	if ("friends" in _al or "friends" in _nm) and "invite" not in _al and "invite" not in _nm:
		var gsteam = get_node_or_null("/root/GlobalSteam")
		if gsteam != null:
			var fo = gsteam.get("is_lobby_friends_only")
			if fo != null:
				return "Friends only, " + ("on" if bool(fo) else "off")
	# The search-range toggle's value lives on a separate label the button doesn't own, so
	# on focus it stopped announcing the current range. Read it straight from the
	# matchmaking node so the selection is always spoken.
	if "search range" in _al or "search range" in _nm:
		var mm = _a11y_matchmaking()
		if mm != null:
			var sr := str(mm.get("search_range"))
			var spoken := "worldwide"
			if sr == "near": spoken = "near you"
			elif sr == "far": spoken = "far, your wider region"
			return "Search range, " + spoken
	# ACCESSIBILITY (#1): customize-lobby buttons keep their setting NAME on a
	# MP_MatchCustomization_Branch child and show only the value as text; read both
	# as "<setting name>, <value>" so each option is identifiable.
	if is_related_to_customization:
		var ca = _a11y_child_alias(self)
		if ca != "":
			# The value lives in a SIBLING label ("var label visible per player" = "2")
			# under the same parent, NOT inside the button — so read the sibling first,
			# then fall back to any text under the button. Without this, options only
			# announced their name and never their current value.
			var val = _a11y_customization_value()
			if val == "":
				val = _a11y_find_text(button if button != null else self)
			# Drop the "+/-" direction word from the spoken NAME — a screen reader
			# saying "item per player PLUS, 8" made it sound like navigating had
			# already added something. It's just the setting's name + current value.
			var nm = ca.replace("_", " ").replace(" plus", "").replace(" minus", "").strip_edges()
			return (nm + ", " + val) if val != "" else nm
	if button != null:
		var bt = button.text
		if bt != null and str(bt).strip_edges() != "":
			return str(bt).strip_edges()
	var t = _a11y_find_text(button if button != null else self)
	if t != "": return t
	if alias != "": return alias.replace("_", " ")
	# ACCESSIBILITY (#3): combat prompt buttons have no text. Resolve them
	# DETERMINISTICALLY FIRST (from the button name / game_state), because the
	# raycast/active-branch path below lags focus by a physics frame or two and so
	# returns the PREVIOUS slot's item — that stale read was making a slot announce a
	# neighbour's item ("hovered handsaw, said adrenaline") and go silent mid-move.
	# OUR-grid slots -> game_state by grid index (includes empties):
	var by_index = _a11y_grid_slot_label()
	if by_index != "": return by_index
	# Shotgun-target / jammer-target prompt buttons -> name by their button name:
	var act = _a11y_action_label()
	if act != "": return act
	# Adrenaline steal-grid: the raycast only hovers the opponent's TABLE (not the
	# item), so resolve the item deterministically from game_state by grid index.
	var adr = _a11y_adrenaline_label()
	if adr != "": return adr
	# Any other interactable: the hovered branch's itemName (laggy).
	var mp_item = _a11y_mp_item_name()
	if mp_item != "": return mp_item.replace("_", " ").capitalize()
	return "button"

# Name an adrenaline steal-grid slot. The 24 buttons are 3 opponent seats x 8 slots:
# group = index / 8, slot = index % 8. The groups map to the OTHER sockets in ascending
# order (0..3 minus my own) — confirmed from a live dump (local socket 1, opponent
# socket 3 sat in group 2). We read THAT socket's inventory slot from game_state and
# label the seat with the game's own GetDirection. Says "<Item>, <seat>, slot N", an
# empty slot, or "No player <seat>" for an unused seat.
func _a11y_adrenaline_label() -> String:
	if button == null or intermediary == null: return ""
	var bn = str(button.name).to_lower()
	if not ("adrenaline grid" in bn): return ""
	var n = _a11y_trailing_int(bn)
	if n < 0: return ""
	var group = n / 8
	var slot = n % 8
	var props = intermediary.get("intermed_properties")
	if props == null: return ""
	var my_socket = props.get("socket_number")
	if my_socket == null: return ""
	# Grid group -> the Nth OTHER socket (ascending), e.g. socket 1 -> [0, 2, 3].
	var others = []
	for s in [0, 1, 2, 3]:
		if s != int(my_socket): others.append(s)
	if group < 0 or group >= others.size(): return ""
	var target = others[group]
	var seat = _a11y_seat_phrase(props.GetDirection(int(my_socket), target))
	# Is a real player actually in that seat this match?
	var handler = intermediary.get("instance_handler")
	var present = false
	if handler != null:
		var arr = handler.get("instance_property_array")
		if arr != null:
			for p in arr:
				if p != null and p.get("socket_number") == target:
					present = true
					break
	if not present:
		return "No one " + seat
	var gs = intermediary.get("game_state")
	if gs != null:
		var inv = gs.get("MAIN_inventory_by_socket")
		if inv != null and typeof(inv) == TYPE_ARRAY and int(target) < inv.size():
			var their = inv[int(target)]
			if typeof(their) == TYPE_ARRAY and slot < their.size():
				var s = their[slot]
				if s is Dictionary and s.has("item_name"):
					var nm = str(s.get("item_name")).strip_edges()
					if nm != "":
						# The game forbids stealing adrenaline with adrenaline —
						# flag it on the slot so the player doesn't waste the turn.
						var extra := ", can't steal" if int(s.get("item_id", -1)) == 8 else ""
						return nm.replace("_", " ").capitalize() + extra + ", opponent " + seat + ", slot " + str(slot + 1)
	return "Empty, opponent " + seat + ", slot " + str(slot + 1)

func _a11y_seat_phrase(dir: String) -> String:
	match dir:
		"left": return "on your left"
		"right": return "on your right"
		"forward": return "across from you"
		_: return "nearby"

# Spoken label for the combat action/target prompt buttons (shotgun target +
# jammer target), keyed off the button name. Direction is relative to the local
# player's seat, so it works for any opponent count.
func _a11y_action_label() -> String:
	if button == null: return ""
	var bn = str(button.name).to_lower()
	if "shotgun target" in bn:
		if "you" in bn: return "Shoot yourself"
		if "left" in bn: return "Aim at the opponent on your left"
		if "right" in bn: return "Aim at the opponent on your right"
		if "forward" in bn: return "Aim at the opponent across from you"
		return "Aim"
	if "jammer" in bn:
		if "left" in bn: return "Jam the opponent on your left"
		if "right" in bn: return "Jam the opponent on your right"
		if "forward" in bn: return "Jam the opponent across from you"
		if "confirm" in bn: return "Confirm jammer"
		return "Jammer"
	# The bare shotgun button (the one the game auto-focuses at turn start) has no text,
	# so it fell through to "button". Name it so the auto-focus reads as "Shotgun".
	if "shotgun" in bn: return "Shotgun"
	return ""

# Deterministic slot label from game_state, keyed by the grid index in the button
# name ("c button inventory grid 3" -> my inventory slot index 3). Covers the combat
# turn grid + item-distribution placement grid (both index into MY inventory). Says
# "<Item>, slot N" or "Empty, slot N". Returns "" for anything that isn't one of our
# own indexed grids (e.g. adrenaline grid = an opponent's inventory) so callers fall
# through to the raycast path / "button".
func _a11y_grid_slot_label() -> String:
	if button == null or intermediary == null: return ""
	var bn = str(button.name).to_lower()
	if not (("inventory grid" in bn) or ("local grid index" in bn)): return ""
	var idx = _a11y_trailing_int(bn)
	if idx < 0: return ""
	var props = intermediary.get("intermed_properties")
	var gs = intermediary.get("game_state")
	if props == null or gs == null: return ""
	var socket = props.get("socket_number")
	if socket == null: return ""
	var inv = gs.get("MAIN_inventory_by_socket")
	if inv == null or typeof(inv) != TYPE_ARRAY or int(socket) >= inv.size(): return ""
	var my = inv[int(socket)]
	if typeof(my) != TYPE_ARRAY or idx >= my.size(): return ""
	var slot = my[idx]
	var label = "Empty"
	if slot is Dictionary and slot.has("item_name"):
		var nm = str(slot.get("item_name")).strip_edges()
		if nm != "": label = nm.replace("_", " ").capitalize()
	return label + ", slot " + str(idx + 1)

# Last run of digits in a string ("...grid 3" -> 3); -1 if none.
func _a11y_trailing_int(s: String) -> int:
	var digits = ""
	for i in range(s.length() - 1, -1, -1):
		var ch = s[i]
		if ch >= "0" and ch <= "9": digits = ch + digits
		elif digits != "": break
	return int(digits) if digits != "" else -1

func _a11y_mp_item_name() -> String:
	# Primary: the interaction manager's currently-hovered branch carries itemName.
	if interaction_manager != null:
		var b = interaction_manager.get("activeInteractionBranch")
		if b != null and is_instance_valid(b):
			var nm = b.get("itemName")
			if nm != null and str(nm).strip_edges() != "": return str(nm)
	# Fallback: search the intermediary's hovered active parent for an MP_InteractionBranch.
	if intermediary == null: return ""
	var parent = intermediary.get("intermed_activeParent")
	if parent == null: return ""
	return _a11y_item_name_in(parent)

func _a11y_item_name_in(n) -> String:
	if n == null: return ""
	var nm = n.get("itemName")
	if nm != null and str(nm).strip_edges() != "": return str(nm)
	for c in n.get_children():
		var r = _a11y_item_name_in(c)
		if r != "": return r
	return ""

func _a11y_child_alias(n) -> String:
	for c in n.get_children():
		if "alias" in c and str(c.alias).strip_edges() != "":
			return str(c.alias)
		var deeper = _a11y_child_alias(c)
		if deeper != "": return deeper
	return ""

func _a11y_find_text(n) -> String:
	if n == null: return ""
	for c in n.get_children():
		if (c is Label or c is RichTextLabel) and str(c.text).strip_edges() != "":
			return str(c.text).strip_edges()
		var deeper = _a11y_find_text(c)
		if deeper != "": return deeper
	return ""

# Read a match-customization option's current value from its SIBLING value label
# (e.g. "var label visible per player" = "2") — the value isn't a child of the
# button, so we look at the button's parent's children. "" when there's none.
func _a11y_customization_value() -> String:
	if button == null: return ""
	var parent = button.get_parent()
	if parent == null: return ""
	for sib in parent.get_children():
		if (sib is Label or sib is RichTextLabel):
			var nm = str(sib.name).to_lower()
			if "label visible" in nm or "var label" in nm:
				var t = str(sib.text).strip_edges()
				if t != "": return t
	return ""
