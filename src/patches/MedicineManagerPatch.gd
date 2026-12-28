# MedicineManagerPatch.gd — patch for res://scripts/MedicineManager.gd
#
# UseMedicine() doesn't fit the A-F framework: `dying` is a FUNCTION-LOCAL
# produced by a single `GetFlip()` RNG call at the very top of the function,
# with no persisted member equivalent for the player side (only
# `dealerDying` exists, and that's for UseMedicine_Dealer(), a different,
# unmodified function). Same shape as BurnerPhone.SendDialogue():
#   - Can't Prefix: re-deriving `dying` means calling GetFlip() again before
#     super does, consuming RNG twice and risking a DIFFERENT outcome than
#     the real one (so the announcement could contradict what actually
#     happens on screen).
#   - Can't cleanly Postfix either: `await super.UseMedicine()` wouldn't
#     return until the ENTIRE medicine sequence finishes (3.05s + 1.35s, then
#     either the ~multi-second MedicineDeath sequence or the heal fade-in) —
#     several seconds after the original insertion point (right as the
#     dying/healing branch is decided). Pattern D's "observe-and-diff" trick
#     (checking `counter.overriding_medicine_adding` after the fact, which
#     does differ per branch) would fix the WHICH-BRANCH-RAN problem but not
#     the multi-second timing regression — and unlike BurnerPhone (a few
#     seconds' delay on a side, read-only info dump), this is the "you took
#     damage" / "you healed" announcement, which should track the animation,
#     not lag several seconds behind it.
# Resolution: full-body override, NOT calling super — a verbatim copy of
# vanilla UseMedicine() (confirmed against vanilla_baseline) with the two
# accessibility calls inserted at their exact original points. GetFlip() and
# Perms() each still run exactly once. UseMedicine_Dealer() and the other
# functions in this file are untouched by the mod, so they're left to
# inherit from vanilla normally (not overridden here at all).
extends "res://scripts/MedicineManager.gd"

func UseMedicine():
	cam.moving = false
	var dying = GetFlip()
	if (dying):Perms(8.78)
	else: Perms(6.78)
	await get_tree().create_timer(3.05, false).timeout
	death.DisableSpeakers()
	await get_tree().create_timer(1.25 + .1, false).timeout
	if (dying):
		counter.skipping_careful = true
		rm.health_player -= 1
		# ACCESSIBILITY: Announce medicine failure
		var am = get_node_or_null("/root/AccessibilityManager")
		if am: am.announce_medicine_used(false, 1, rm.health_player)
		speaker_medicine.stream = death_player
		speaker_medicine.play()
		await(death.MedicineDeath())
		counter.overriding_medicine = true
		counter.overriding_medicine_adding = false
		counter.UpdateDisplayRoutineCigarette_Player()
	else:
		# ACCESSIBILITY: Announce medicine success
		var am = get_node_or_null("/root/AccessibilityManager")
		var new_health = min(rm.health_player + 2, rm.roundArray[0].startingHealth)
		if am: am.announce_medicine_used(true, 2, new_health)
		death.FadeInSpeakers()
		counter.overriding_medicine = true
		counter.overriding_medicine_adding = true
		counter.UpdateDisplayRoutineCigarette_Player()
