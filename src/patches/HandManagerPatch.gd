# HandManagerPatch.gd — patch for res://scripts/HandManager.gd
#
# Single insertion point: the accessibility call was added as the very FIRST
# statement of PickupItemFromTable(itemName), before anything else in the
# function runs. Pure Type B (leading/Prefix) — call our announce, then
# call super for the untouched original body.
extends "res://scripts/HandManager.gd"

func PickupItemFromTable(itemName: String):
	_announce_dealer_uses(itemName)
	# NOTE: the original PickupItemFromTable() uses `await` internally, so this
	# call must be awaited too, or a caller that does
	# `await handManager.PickupItemFromTable(x)` would stop blocking as soon as
	# THIS wrapper returns, instead of waiting for the real coroutine to finish.
	await super.PickupItemFromTable(itemName)

# === ACCESSIBILITY ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_dealer_uses(item_name: String):
	var am = _get_accessibility_manager()
	if am:
		var nice_name = item_name.replace("_", " ").capitalize()
		am.announce("Dealer uses " + nice_name)
