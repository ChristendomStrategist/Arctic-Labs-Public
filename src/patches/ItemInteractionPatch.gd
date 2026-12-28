# ItemInteractionPatch.gd — patch for res://scripts/ItemInteraction.gd
#
# All the original accessibility calls were inserted as the FIRST statement
# of each branch inside InteractWith(itemName)'s `match (itemName):` block —
# i.e. before that branch's own animation/sound/state-mutating statements.
# Nothing before the match statement (the amountArray loop, the
# playerCurrentTurnItemArray dedup check) touches anything an announcement
# reads, and nothing an announcement reads is mutated earlier in its own
# branch before the original insertion point either. So the whole set of
# per-branch insertions can be hoisted into one Prefix block — a local
# `match` mirroring the original's branch structure, containing ONLY the
# accessibility calls — executed before `await super.InteractWith(itemName)`.
# See CONVENTIONS.md pattern "E: branch-mirrored Prefix".
#
# One exception needing care: "beer" reads
# roundManager.shellSpawner.sequenceArray[0] BEFORE any ejection happens in
# that branch (shellEject_player.FadeOutShell() is later, and doesn't run
# until after an await, so nothing has changed sequenceArray[0] yet by the
# time this Prefix runs) — safe to read here. Same shell-index field is read
# by "magnifying glass" and "inverter"; none of those branches' own code
# mutates it before the point where the original announced it either
# ("inverter" mutates it, but only AFTER the announcement in the original —
# reading it here, before super runs, gets the pre-invert value, matching
# original order).
extends "res://scripts/ItemInteraction.gd"

func InteractWith(itemName: String):
	var am = _get_accessibility_manager()
	if am:
		match itemName:
			"handcuffs":
				am.announce_item_use("Handcuffs", "Dealer is handcuffed. Dealer will skip next turn.")
			"beer":
				var ejected = roundManager.shellSpawner.sequenceArray[0]
				am.announce_item_use("Beer", "Ejected a " + ejected + " round.")
				am.record_ejected_shell("player", ejected)
			"magnifying glass":
				var current_shell = roundManager.shellSpawner.sequenceArray[0]
				var shell_type = "live" if current_shell == "live" else "blank"
				am.announce_item_use("Magnifying glass", "Current shell is " + shell_type + ".")
			"cigarettes":
				var new_health = min(roundManager.health_player + 1, roundManager.roundArray[0].startingHealth)
				am.announce_item_use("Cigarettes", "Healed 1. Now at " + str(new_health) + " health.")
			"handsaw":
				am.announce_item_use("Handsaw", "Shotgun will deal double damage this shot.")
			"expired medicine":
				am.announce_item_use("Expired medicine", "Taking medicine. 50/50 chance to heal or take damage.")
			"inverter":
				am.announce_item_use("Inverter", "Current shell type inverted.")
			"burner phone":
				am.announce_item_use("Burner phone", "Calling to reveal shell position.")
			"adrenaline":
				am.announce_item_use("Adrenaline", "Steal one of the dealer's items.")

	# InteractWith() uses `await` internally (per-item animation timers) — must
	# await the super call so any caller awaiting us still blocks correctly.
	await super.InteractWith(itemName)

# === ACCESSIBILITY HELPER FUNCTIONS ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")
