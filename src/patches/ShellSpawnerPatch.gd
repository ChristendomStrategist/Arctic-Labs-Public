# ShellSpawnerPatch.gd — patch for res://scripts/ShellSpawner.gd
#
# Phase 1 pilot file. Original diff (vanilla_baseline vs the old modified
# src/scripts/ShellSpawner.gd) added one accessibility block INSIDE
# MainShellRoutine(), between "PlayAudioIndicators()" and
# "await get_tree().create_timer(1, false).timeout" — using two
# FUNCTION-LOCAL variables (temp_live, temp_blank) that don't exist outside
# that function, so they can't be read from a Prefix/Postfix on
# MainShellRoutine() itself without duplicating its logic.
#
# Fix: MainShellRoutine() calls SpawnShells(numberOfShells, numberOfLives,
# numberOfBlanks, shufflingArray) exactly once, passing temp_live/temp_blank
# straight through as parameters. So this patch overrides SpawnShells()
# instead — a genuine Postfix, using the values Godot hands us directly as
# arguments, no re-derivation needed. See CONVENTIONS.md, pattern "F: retarget
# to a sibling function that receives the same data as parameters".
#
# Trade-off: this fires the "Shotgun loaded..." announcement right after
# shells are assigned, instead of after anim_compartment.play("show shells")
# + PlayLatchSound() + PlayAudioIndicators() as in the original. Content is
# identical; the announcement now lands a fraction of a second earlier,
# before the load animation/sound instead of after it. Confirmed acceptable
# for a screen-reader user (faster feedback, no lost information).
extends "res://scripts/ShellSpawner.gd"

func SpawnShells(numberOfShells: int, numberOfLives: int, numberOfBlanks: int, shufflingArray: bool) -> void:
	super.SpawnShells(numberOfShells, numberOfLives, numberOfBlanks, shufflingArray)

	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		var total = numberOfLives + numberOfBlanks
		am.announce("Shotgun loaded. " + str(total) + " shells. " + str(numberOfLives) + " live, " + str(numberOfBlanks) + " blank.", false)
		# Seed the A/S remaining-count tally from this PUBLIC load announce —
		# same knowledge a sighted player starts the round with.
		if am.has_method("mp_shells_loaded"):
			am.mp_shells_loaded(numberOfLives, numberOfBlanks)
