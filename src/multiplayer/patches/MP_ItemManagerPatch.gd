# MP_ItemManagerPatch.gd — patch for
# res://multiplayer/scripts/user scripts/MP_ItemManager.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# user scripts/MP_ItemManager.gd (class_name MP_ItemManager).
extends "res://multiplayer/scripts/user scripts/MP_ItemManager.gd"

# --- BeginItemGrabbing(): Pattern C (member unmutated, hoisted to Prefix) --
# Original insertion sits inside `if properties.is_active:`, after
# `properties.controller.previousFocus = btn_briefcase_intake` — properties.is_active
# is not mutated anywhere in this function, so the same gating condition is
# safe to check up front. BeginItemGrabbing() awaits internally
# (`await get_tree().create_timer(1.1, ...)` in the is_active branch) — must
# await the super call per CONVENTIONS.md §6.
func BeginItemGrabbing():
	if properties.is_active:
		_a11y_intake_prompt()
	await super.BeginItemGrabbing()

# --- EndItemGrabbing(): Pattern B (leading, unconditional) ------------------
# Original insertion is the literal first statement. EndItemGrabbing() awaits
# internally — must await the super call.
func EndItemGrabbing():
	_a11y_mp_place_active = false
	await super.EndItemGrabbing()

# --- GrabItem(item_id): Pattern A (trailing) --------------------------------
# Original insertion is the last statement, reading `active_id` — set as the
# very first line of GrabItem() and never reassigned again inside it, so
# reading it after super() returns is exactly the value the original insertion
# would have seen. GrabItem() awaits internally — must await the super call.
func GrabItem(item_id: int):
	await super.GrabItem(item_id)
	_a11y_on_grabbed()

# --- PlaceItem(on_local_index, is_last_item): TWO insertions in one function -
# 1) Pattern B (leading): `_a11y_on_placed(on_local_index)` is the literal
#    first statement, depending only on the `on_local_index` param and
#    `active_id` (set by the prior GrabItem() call, unmutated before this
#    point in PlaceItem itself).
# 2) Pattern A (trailing, per-branch): the intake-prompt announce is the last
#    statement of the `else` (not-last-item) branch. Since `is_last_item` is
#    an unmutated parameter, re-checking it after calling super (which runs
#    BOTH branches, including the internal `return` inside the is_last_item
#    branch) correctly gates the announce to only the not-last-item path.
# No awaits in PlaceItem()'s own body (it fire-and-forgets EndItemGrabbing()
# same as vanilla), so no await needed on the super call.
func PlaceItem(on_local_index: int, is_last_item: bool = false):
	_a11y_on_placed(on_local_index)
	super.PlaceItem(on_local_index, is_last_item)
	if not is_last_item:
		_a11y_intake_prompt()

# === ACCESSIBILITY: multiplayer item grab + keyboard placement (all new) ===
# In MP you press the briefcase to draw a random item, then choose a table slot to set
# it on. Sighted players click a slot; we let the blind player arrow through the slots
# (announcing empty / occupied, no wrap) and press Enter to place onto the chosen one —
# which just fires PlaceItemRequest(index), the same call the game's own slots make.
# Everything is gated on this being the LOCAL player and a placement actually being in
# progress, so opponents' item managers never react to local key presses.
const _A11Y_MP_ITEM_NAMES := {
	1:"handsaw", 2:"magnifying glass", 3:"jammer", 4:"cigarettes", 5:"beer",
	6:"burner phone", 7:"expired medicine", 8:"adrenaline", 9:"inverter", 10:"remote",
}
var _a11y_mp_place_active := false
var _a11y_mp_place_index := 0

func _a11y_am():
	return get_node_or_null("/root/AccessibilityManager")

func _a11y_intake_prompt() -> void:
	var am = _a11y_am()
	if am != null: am.announce("Briefcase. Press Enter to draw an item.", true, false)

func _a11y_item_name(id: int) -> String:
	return str(_A11Y_MP_ITEM_NAMES.get(id, "an item"))

func _a11y_slot_count() -> int:
	return intbranch_grid_colliders.size()

func _a11y_slot_occupied(idx: int) -> bool:
	if properties == null or properties.intermediary == null: return false
	var gs = properties.intermediary.game_state
	if gs == null: return false
	var arr = gs.MAIN_inventory_by_socket[properties.socket_number]
	if arr == null or idx < 0 or idx >= arr.size(): return false
	return arr[idx] != {} and arr[idx] != null

func _a11y_on_grabbed() -> void:
	var am = _a11y_am()
	if am != null:
		am.announce("Got " + _a11y_item_name(active_id) + ". Arrow to a slot, then press Enter to place it.")
		# Queue the slot announce that follows so it can't clobber the item name —
		# same interrupt-clobber fix as SP's ItemManagerPatch.note_item_grab().
		if am.has_method("note_item_grab"): am.note_item_grab()
	_a11y_mp_place_active = true
	_a11y_mp_place_focus_first()

func _a11y_mp_place_focus_first() -> void:
	var n = _a11y_slot_count()
	for i in range(n):
		if not _a11y_slot_occupied(i):
			_a11y_mp_place_index = i
			_a11y_mp_place_say()
			return
	_a11y_mp_place_index = 0
	_a11y_mp_place_say()

func _a11y_mp_place_say() -> void:
	var am = _a11y_am()
	if am == null: return
	var n = _a11y_slot_count()
	var occ = _a11y_slot_occupied(_a11y_mp_place_index)
	am.announce("Slot %d of %d, %s" % [_a11y_mp_place_index + 1, n, "occupied" if occ else "empty"], true, false)

func _a11y_on_placed(idx: int) -> void:
	_a11y_mp_place_active = false
	var am = _a11y_am()
	if am != null:
		am.announce(_a11y_item_name(active_id).capitalize() + " placed in slot " + str(idx + 1) + ".")

func _input(event):
	if not _a11y_mp_place_active or properties == null or not properties.is_active: return
	var n = _a11y_slot_count()
	if n == 0: return
	if event.is_action_pressed("ui_down") or event.is_action_pressed("ui_right"):
		_a11y_mp_place_index = clampi(_a11y_mp_place_index + 1, 0, n - 1)
		_a11y_mp_place_say()
		get_viewport().set_input_as_handled()
	elif event.is_action_pressed("ui_up") or event.is_action_pressed("ui_left"):
		_a11y_mp_place_index = clampi(_a11y_mp_place_index - 1, 0, n - 1)
		_a11y_mp_place_say()
		get_viewport().set_input_as_handled()
	elif event.is_action_pressed("ui_accept"):
		if _a11y_slot_occupied(_a11y_mp_place_index):
			var am = _a11y_am()
			if am != null: am.announce("That slot is taken. Pick an empty slot.")
		else:
			_a11y_mp_place_active = false
			PlaceItemRequest(_a11y_mp_place_index)
		get_viewport().set_input_as_handled()
