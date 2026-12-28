# ShotgunShootingPatch.gd — patch for res://scripts/ShotgunShooting.gd
#
# Two independent insertion points, two different techniques:
#
# 1) Shoot(who): the original insertion reads
#    `shellSpawner.sequenceArray[0]` about 2.75s into the coroutine (after two
#    awaits), to log the ejected casing for F4 history. shellSpawner is an
#    @export member, and nothing between function entry and that point
#    mutates shellSpawner.sequenceArray (only camera/animation calls run
#    first) — so reading it in a Prefix, before any of those awaits, yields
#    the identical value. Pattern C (member unmutated before original
#    insertion point) -> safe to hoist to a Prefix. Trade-off: the F4 log
#    entry lands ~2.75s earlier than before; it's a silent bookkeeping call
#    with no announcement of its own, so this has no audible effect.
#
# 2) PlayShootingSound(): the original insertion is inside an if/else that
#    ends the function, reading `currentRoundInChamber` (a value freshly
#    re-derived from shellSpawner.sequenceArray[0] at the top of THIS same
#    function, and not mutated anywhere in it) and `whoshot` (a member set by
#    Shoot() earlier in the same call chain, before PlayShootingSound() is
#    invoked). Neither is touched by PlayShootingSound() itself, so this is a
#    genuine Postfix: call super first (100% original behavior, unmodified),
#    then re-derive the same branch condition to fire the right announcement.
extends "res://scripts/ShotgunShooting.gd"

func Shoot(who: String):
	var _eject = shellSpawner.sequenceArray[0]
	var _am_eject = _get_accessibility_manager()
	if _am_eject:
		_am_eject.record_ejected_shell("player", _eject)
	# Shoot() is a long coroutine (awaits throughout) — must await the super
	# call so callers awaiting us block for the full original duration.
	await super.Shoot(who)

func PlayShootingSound():
	super.PlayShootingSound()

	var currentRoundInChamber = shellSpawner.sequenceArray[0]
	if currentRoundInChamber == "live":
		_a11y_announce_shot(whoshot, true)
	else:
		_a11y_announce_shot(whoshot, false)

# === ACCESSIBILITY HELPER FUNCTIONS ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _a11y_announce_shot(target: String, was_live: bool):
	var am = _get_accessibility_manager()
	if am:
		var health = 0
		# Calculate health AFTER damage (since announcement happens before health update)
		if target == "player":
			if was_live:
				health = roundManager.health_player - roundManager.currentShotgunDamage
				if health < 0: health = 0
			else:
				health = roundManager.health_player
		else:
			if was_live:
				health = roundManager.health_opponent - roundManager.currentShotgunDamage
				if health < 0: health = 0
			else:
				health = roundManager.health_opponent
		am.announce_shot_result(target, was_live, health)
