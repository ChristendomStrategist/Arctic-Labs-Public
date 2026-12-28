# ItemManagerPatch.gd — patch for res://scripts/ItemManager.gd
#
# The trickiest of the Phase 1 reference conversions. 4 insertion points
# across 4 functions, plus one brand-new _input() handler and a chunk of
# brand-new grid-navigation helpers with no vanilla equivalent at all.
extends "res://scripts/ItemManager.gd"

# ACCESSIBILITY: Track currently held item name (new member, no vanilla equivalent).
var heldItemName: String = ""

# --- SetIntakeFocus(state): Pattern A (trailing addition, per-branch) ------
# Original insertion sets _a11y_place_active at the END of each branch
# (false in the `state==true` branch, true + a focus call in the `else`
# branch) — after all of that branch's own original statements. Pure
# Postfix: run the untouched original body first, then set our new state.
# No awaits in the original body.
func SetIntakeFocus(state: bool):
	super.SetIntakeFocus(state)
	if state:
		_a11y_place_active = false
	else:
		# ACCESSIBILITY (#6): placement mode — arrows walk the grid slots
		# announcing empty / occupied; start focus on the first empty slot.
		_a11y_place_active = true
		_a11y_place_focus_first()

# --- ClearIntakeFocus(): Pattern A/B (order-independent) -------------------
# Original insertion is the first statement, but nothing else in the
# function reads _a11y_place_active, so Prefix/Postfix are equivalent.
func ClearIntakeFocus():
	super.ClearIntakeFocus()
	_a11y_place_active = false

# --- GrabItem(): Pattern D (Postfix + observe-and-diff) ---------------------
# The original insertion reads `selectedResource.itemName`, where
# selectedResource is a FUNCTION-LOCAL variable chosen by a random pick
# (randi_range) partway through this coroutine, entirely before the first
# `await` in the function. It can't be re-derived in a Prefix — re-running
# the random pick would consume RNG state a second time and could legitimately
# choose a DIFFERENT item than the real pick, corrupting the draw.
#
# Fix: `randindex` and `availableItemsToGrabArray_player` — the exact inputs
# the vanilla code uses to build selectedResource.itemName
# (`availableItemsToGrabArray_player[randindex] == instanceArray[i].itemName`)
# — are both class MEMBER variables, not locals, and neither is mutated after
# the pick. So after `await super.GrabItem()` returns, reading
# `availableItemsToGrabArray_player[randindex]` reconstructs the exact same
# item name, with the real (and only) RNG draw already having happened inside
# super.
#
# One more wrinkle: GrabItem() can return EARLY via the "spook" branch
# (`if (spook_counter == 1 && ...): GrabSpook(); ...; return`), before ever
# reaching the random pick — in which case randindex/availableItemsToGrabArray_player
# hold STALE values from a previous call and must NOT be re-announced. The
# spook branch is the only path that skips `numberOfItemsGrabbed += 1`, so
# snapshotting that counter before the call and comparing after tells us,
# without duplicating any of the random-pick logic, whether the normal path
# ran. This is an "observe-and-diff Postfix": snapshot a cheap counter,
# never anything stateful/random, purely to detect which path was taken.
func GrabItem():
	var _before_grabbed = numberOfItemsGrabbed
	# GrabItem() awaits internally — must await the super call.
	await super.GrabItem()

	if numberOfItemsGrabbed != _before_grabbed:
		var picked_name = ""
		if randindex >= 0 and randindex < availableItemsToGrabArray_player.size():
			picked_name = availableItemsToGrabArray_player[randindex]
		if picked_name != "":
			heldItemName = picked_name
			_announce_item_grabbed(picked_name)

# --- PlaceDownItem(gridIndex): Pattern C (member state, unmutated before) --
# Original insertion reads `temp_interaction.itemName` and `gridIndex`
# partway through this function (after the sound-effect block, before the
# collider-enabling loop). `temp_interaction` is a member set by the
# preceding GrabItem() call and NOT reassigned anywhere in PlaceDownItem()
# before the original insertion point (only some of its OTHER fields —
# isPlayerSide, itemGridIndex — are touched, never .itemName). Safe to read
# at function entry, before calling super at all.
func PlaceDownItem(gridIndex: int):
	var _item_name = temp_interaction.itemName if temp_interaction else ""
	if _item_name != "":
		_announce_item_placed(_item_name, gridIndex)
	heldItemName = ""

	# PlaceDownItem() awaits internally in its "grab next item" branch — must
	# await the super call.
	await super.PlaceDownItem(gridIndex)

# === ACCESSIBILITY: item-placement grid navigation (#6) ===
# After you draw an item, arrows walk the desk's grid slots so you can hear which
# are empty and which already hold an item, and place onto an empty one. Gated on
# _a11y_place_active (only while placing). Enter still drops the item as before.
# All of this is brand new — no vanilla equivalent, so nothing to override.
var _a11y_place_active := false

# The game gives each player at most 8 item slots (it gates on
# numberOfOccupiedGrids != 8 and stores dealer items at gridIndex + 8). btn_grids
# in the scene holds more focus buttons than there are real slots, which made the
# nav announce phantom slots like "Slot 12". Clamp every placement walk to the
# real slot count so arrows only ever touch slots that exist.
const A11Y_MAX_PLAYER_SLOTS := 8

func _a11y_place_count() -> int:
	var n = btn_grids.size()
	if gridOccupiedArray.size() < n: n = gridOccupiedArray.size()
	if n > A11Y_MAX_PLAYER_SLOTS: n = A11Y_MAX_PLAYER_SLOTS
	return n

# NOTE: vanilla ItemManager.gd has no _input() of its own — this is a brand
# new method, not an override, so there's nothing to call super into.
func _input(event):
	if not _a11y_place_active: return
	var dir = 0
	if event.is_action_pressed("ui_down") or event.is_action_pressed("ui_right"): dir = 1
	elif event.is_action_pressed("ui_up") or event.is_action_pressed("ui_left"): dir = -1
	if dir != 0:
		_a11y_place_move(dir)
		get_viewport().set_input_as_handled()

func _a11y_place_focus_first():
	var n = _a11y_place_count()
	for i in range(n):
		if i >= gridOccupiedArray.size() or not gridOccupiedArray[i]:
			var t = btn_grids[i]
			if t != null and is_instance_valid(t):
				if cursor.controller_active: t.grab_focus()
				controller.previousFocus = t
				_a11y_place_say(i)
				return
	# All real slots full — land on the first one anyway so the user isn't lost.
	if n > 0 and btn_grids[0] != null and is_instance_valid(btn_grids[0]):
		if cursor.controller_active: btn_grids[0].grab_focus()
		controller.previousFocus = btn_grids[0]
		_a11y_place_say(0)

func _a11y_place_move(dir):
	var n = _a11y_place_count()
	if n == 0: return
	var cur = get_viewport().gui_get_focus_owner()
	var idx = btn_grids.find(cur)
	if idx < 0 or idx >= n:
		idx = 0
	else:
		idx = clampi(idx + dir, 0, n - 1)  # no wrap, never past the real slots
	var target = btn_grids[idx]
	if target != null and is_instance_valid(target):
		target.grab_focus()
		controller.previousFocus = target
		_a11y_place_say(idx)

func _a11y_place_say(idx):
	var am = _get_accessibility_manager()
	if am == null: return
	var total = _a11y_place_count()
	var occupied = idx < gridOccupiedArray.size() and gridOccupiedArray[idx]
	if occupied:
		var it = _a11y_slot_item(idx)
		if it != "": am.announce("Slot %d of %d, has %s" % [idx + 1, total, it.replace("_", " ")], true, false)
		else: am.announce("Slot %d of %d, occupied" % [idx + 1, total], true, false)
	else:
		am.announce("Slot %d of %d, empty" % [idx + 1, total], true, false)

func _a11y_slot_item(grid_index: int) -> String:
	if items_dynamicInteractionArray == null: return ""
	for ib in items_dynamicInteractionArray:
		if ib != null and is_instance_valid(ib) and ib.isPlayerSide and ib.itemGridIndex == grid_index:
			return str(ib.itemName)
	return ""

func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_item_grabbed(item_name: String):
	var am = _get_accessibility_manager()
	if am:
		var nice_name = item_name.replace("_", " ").capitalize()
		am.announce("Got " + nice_name)
		# Queue follow-up announces briefly so the grid-focus announce that
		# fires ~1s after a grab can't cut the item name off mid-word.
		if am.has_method("note_item_grab"): am.note_item_grab()

func _announce_item_placed(item_name: String, grid_index: int):
	var am = _get_accessibility_manager()
	if am:
		var nice_name = item_name.replace("_", " ").capitalize()
		var position = _get_grid_position_name(grid_index)
		am.announce(nice_name + " placed " + position)

func _get_grid_position_name(grid_index: int) -> String:
	# z > 0 = RIGHT side, z < 0 = LEFT side
	# Slots numbered 1-4 within each side based on index order
	if grid_index >= 0 and grid_index < gridParentArray.size():
		var pos = gridParentArray[grid_index].global_transform.origin
		var side = "right side" if pos.z > 0 else "left side"
		# Count slots on same side with lower indices
		var slot_num = 1
		for i in range(grid_index):
			var other_pos = gridParentArray[i].global_transform.origin
			var same_side = (pos.z > 0 and other_pos.z > 0) or (pos.z < 0 and other_pos.z < 0)
			if same_side:
				slot_num += 1
		return side + " slot " + str(slot_num)
	return "slot " + str(grid_index + 1)
