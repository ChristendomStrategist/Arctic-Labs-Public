# InteractionManagerPatch.gd — patch for res://scripts/InteractionManager.gd
#
# Single insertion point in CheckInteractionBranch(): vanilla ends with
#   if (isFound): activeInteractionBranch = isFound
#   else: activeInteractionBranch = null
# and the accessibility insertions are the last statement of EACH branch
# (announce in the if-branch, reset the "last announced" cache in the else).
# `isFound` itself is function-local, but `activeInteractionBranch` — the
# thing it gets assigned to — is a MEMBER, and nothing runs after this
# if/else (it's the end of the function). So instead of needing Pattern E's
# branch-mirrored duplication of the `isFound` search logic, a plain Postfix
# works: call super first, then just check the MEMBER `activeInteractionBranch`
# it left behind to know which branch ran. No awaits in this file at all
# (confirmed: no `await` anywhere in vanilla InteractionManager.gd).
#
# All of _announce_hover() and its helpers are brand new (no vanilla
# equivalent), copied verbatim from the pre-existing accessibility code.
extends "res://scripts/InteractionManager.gd"

# ACCESSIBILITY: Track last announced item to avoid repeating
var _last_announced_item: String = ""
var _last_announced_target: String = ""

func CheckInteractionBranch():
	super.CheckInteractionBranch()
	if activeInteractionBranch != null:
		# ACCESSIBILITY: Announce hovered item or interaction
		_announce_hover()
	else:
		_last_announced_item = ""

# === ACCESSIBILITY HELPER FUNCTIONS ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_hover():
	if activeInteractionBranch == null:
		return
	if not activeInteractionBranch.interactionAllowed:
		return

	var am = _get_accessibility_manager()
	if am == null:
		return

	var alias = activeInteractionBranch.interactionAlias if activeInteractionBranch.has_method("get") else ""
	if activeInteractionBranch.get("interactionAlias"):
		alias = activeInteractionBranch.interactionAlias

	# Check for item hover
	var item_name = ""
	if activeInteractionBranch.get("itemName"):
		item_name = activeInteractionBranch.itemName

	# Determine what to announce
	var announce_text = ""

	if alias == "shotgun" and _last_announced_item != "shotgun":
		announce_text = "Shotgun"
		_last_announced_item = "shotgun"
	elif alias == "text dealer" and _last_announced_target != "dealer":
		announce_text = "Aim at dealer"
		_last_announced_target = "dealer"
		_last_announced_item = ""
	elif alias == "text you" and _last_announced_target != "self":
		announce_text = "Aim at yourself"
		_last_announced_target = "self"
		_last_announced_item = ""
	elif alias == "item" and item_name != "" and _last_announced_item != item_name:
		# Format item name nicely
		var nice_name = item_name.replace("_", " ").capitalize()
		# Add position info with slot number
		var position_text = _get_item_position_from_object()
		if position_text != "":
			announce_text = nice_name + ", " + position_text
		else:
			announce_text = nice_name
		_last_announced_item = item_name
		_last_announced_target = ""
	elif alias == "briefcase intake" and _last_announced_item != "briefcase":
		announce_text = "Briefcase. Click to draw an item."
		_last_announced_item = "briefcase"
	elif alias == "crt" and _last_announced_item != "crt":
		announce_text = "Terminal. View stats and leaderboards."
		_last_announced_item = "crt"
	elif alias == "bathroom door" and _last_announced_item != "bathroom_door":
		announce_text = "Door. Exit to hallway."
		_last_announced_item = "bathroom_door"
	elif alias == "backroom door" and _last_announced_item != "backroom_door":
		announce_text = "Door. Enter game room."
		_last_announced_item = "backroom_door"
	elif alias == "pill bottle" and _last_announced_item != "pill_bottle":
		announce_text = "Pill bottle. Endless mode."
		_last_announced_item = "pill_bottle"
	elif alias == "pill choice yes" and _last_announced_item != "pill_yes":
		announce_text = "Yes. Take the pill."
		_last_announced_item = "pill_yes"
	elif alias == "pill choice no" and _last_announced_item != "pill_no":
		announce_text = "No. Don't take the pill."
		_last_announced_item = "pill_no"
	elif alias == "release form on table" and _last_announced_item != "waiver":
		announce_text = "Waiver. Sign to begin."
		_last_announced_item = "waiver"
	elif alias == "signature machine button" and _last_announced_item != _get_signature_key_name():
		var key_name = _get_signature_key_name()
		announce_text = key_name
		_last_announced_item = key_name
	elif alias == "double yes" and _last_announced_item != "double_yes":
		announce_text = "Yes. Double or nothing."
		_last_announced_item = "double_yes"
	elif alias == "double no" and _last_announced_item != "double_no":
		announce_text = "No. Take winnings."
		_last_announced_item = "double_no"
	elif alias == "crt button":
		var crt_alias = activeInteractionBranch.crtButton_alias if activeInteractionBranch.get("crtButton_alias") else ""
		var crt_key = "crt_" + crt_alias
		if _last_announced_item != crt_key:
			match crt_alias:
				"left": announce_text = "Left arrow. Previous page."
				"right": announce_text = "Right arrow. Next page."
				"window": announce_text = "Window button. Cycle between screens."
				"exit": announce_text = "Exit button. Close terminal."
				_: announce_text = "Terminal button"
			_last_announced_item = crt_key
	elif alias == "heaven door" and _last_announced_item != "heaven_door":
		announce_text = "Exit door."
		_last_announced_item = "heaven_door"
	elif alias == "latch left" and _last_announced_item != "latch_left":
		announce_text = "Left latch. Open briefcase."
		_last_announced_item = "latch_left"
	elif alias == "latch right" and _last_announced_item != "latch_right":
		announce_text = "Right latch. Open briefcase."
		_last_announced_item = "latch_right"
	elif alias == "briefcase lid" and _last_announced_item != "briefcase_lid":
		announce_text = "Briefcase lid. Open to see money."
		_last_announced_item = "briefcase_lid"
	# Grid slots for placing items
	elif activeInteractionBranch.isGrid and _last_announced_item != ("grid_" + str(activeInteractionBranch.gridIndex)):
		var grid_idx = activeInteractionBranch.gridIndex
		var grid_pos = _get_grid_slot_name(grid_idx)

		# Get what item is being held (if any)
		var held_text = ""
		if itemManager and itemManager.heldItemName != "":
			var nice_held = itemManager.heldItemName.replace("_", " ").capitalize()
			held_text = "Holding " + nice_held + ". "

		# Check if slot is occupied
		if itemManager and grid_idx < itemManager.gridOccupiedArray.size() and itemManager.gridOccupiedArray[grid_idx]:
			# Slot is occupied - find what item is there
			var item_in_slot = _get_item_in_grid_slot(grid_idx)
			announce_text = held_text + grid_pos + ": " + item_in_slot
		else:
			# Slot is empty - can place item here
			announce_text = held_text + grid_pos + ": empty"
		_last_announced_item = "grid_" + str(grid_idx)

	if announce_text != "":
		am.announce(announce_text)

func _get_signature_key_name() -> String:
	if activeInteractionBranch == null:
		return ""
	var letter = activeInteractionBranch.signatureButton_letterAlias if activeInteractionBranch.get("signatureButton_letterAlias") else ""
	var special = activeInteractionBranch.signatureButton_specialAlias if activeInteractionBranch.get("signatureButton_specialAlias") else ""
	if letter != "":
		return "Key " + letter.to_upper()
	elif special == "enter":
		return "Enter key"
	elif special == "backspace":
		return "Backspace key"
	return ""

func _get_grid_position_name(grid_index: int) -> String:
	# Use actual GLOBAL world coordinates from the grid parent
	# z > 0 = right of shotgun, z < 0 = left of shotgun
	# x < 0 = front (closer to player), x > 0 = back (closer to dealer)

	# Try to get actual position from gridParentArray
	if itemManager and itemManager.gridParentArray.size() > grid_index:
		var pos = itemManager.gridParentArray[grid_index].global_transform.origin
		return _get_position_from_coords(pos.x, pos.z)

	# Fallback to index-based description
	return "slot " + str(grid_index + 1)

func _get_position_from_coords(x: float, z: float) -> String:
	# z > 0 = RIGHT side, z < 0 = LEFT side (flipped back)
	var side = "right" if z > 0 else "left"
	var row = "front" if x < 0 else "back"
	return side + ", " + row

func _get_item_position_from_object() -> String:
	# Get slot name for hovered item using grid lookup
	if activeParent != null and itemManager:
		var pos = activeParent.global_transform.origin
		# Find which grid slot this item is closest to
		var closest_idx = -1
		var closest_dist = 999.0
		for i in range(itemManager.gridParentArray.size()):
			var grid_pos = itemManager.gridParentArray[i].global_transform.origin
			var dist = pos.distance_to(grid_pos)
			if dist < closest_dist:
				closest_dist = dist
				closest_idx = i
		if closest_idx >= 0:
			return _get_grid_slot_name(closest_idx)
	return ""

func _get_grid_slot_name(grid_index: int) -> String:
	# Map grid indices 0-7 to "Right slot 1-4" or "Left slot 1-4"
	# Based on actual game layout: indices 0-3 one side, 4-7 other side
	if itemManager and grid_index < itemManager.gridParentArray.size():
		var pos = itemManager.gridParentArray[grid_index].global_transform.origin
		# z > 0 = RIGHT side, z < 0 = LEFT side
		var side = "Right" if pos.z > 0 else "Left"
		# Count how many slots on this side have lower indices to get slot number
		var slot_num = 1
		var same_side_count = 0
		for i in range(grid_index + 1):
			var other_pos = itemManager.gridParentArray[i].global_transform.origin
			var other_is_same_side = (pos.z > 0 and other_pos.z > 0) or (pos.z < 0 and other_pos.z < 0)
			if other_is_same_side:
				same_side_count += 1
		slot_num = same_side_count
		return side + " slot " + str(slot_num)
	return "Slot " + str(grid_index + 1)

func _get_item_in_grid_slot(grid_index: int) -> String:
	# Find what item is in a specific grid slot
	if itemManager:
		for i in range(itemManager.items_dynamicInteractionArray.size()):
			var interaction = itemManager.items_dynamicInteractionArray[i]
			if interaction and interaction.get("itemGridIndex") == grid_index:
				var item_name = interaction.itemName if interaction.get("itemName") else "item"
				return item_name.replace("_", " ").capitalize()
	return "occupied"
