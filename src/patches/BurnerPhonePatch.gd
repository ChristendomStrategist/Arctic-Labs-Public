# BurnerPhonePatch.gd — patch for res://scripts/BurnerPhone.gd
#
# Doesn't fit the A-F framework cleanly. The original insertion needs
# `randindex` (which shell position is revealed) and `sequence` (=
# sh.sequenceArray), but `randindex` is a FUNCTION-LOCAL produced by a single
# `randi_range(1, len - 1)` call partway through SendDialogue(), never stored
# on any member. It can't be Prefixed (would consume RNG before the real draw
# and could legitimately pick a DIFFERENT index than the real dialogue shows)
# and can't be cleanly Postfixed either: the only way to "recover" it after
# `await super.SendDialogue()` returns would be text-parsing the translated
# dialogue string, and by then the whole 3-second display+hide has already
# elapsed, so the announcement would land ~3s late.
#
# No Pattern-F retarget helper exists either: the only call inside this
# function that receives related data as a parameter is
# `dia.ShowText_Forever(fulldia)`, and ShowText_Forever has ~30 call sites
# across the codebase (checked: `grep -rn "ShowText_Forever(" vanilla_baseline/`)
# for completely unrelated dialogue, so hooking it would fire this
# announcement in cases having nothing to do with the burner phone.
#
# Resolution: full-body override, NOT calling super. This is a verbatim copy
# of vanilla SendDialogue() (confirmed against vanilla_baseline) with the two
# accessibility calls inserted at their exact original points. Since super is
# never called, there is no double RNG draw — randi_range() still fires
# exactly once, same as vanilla. Trade-off: if the vanilla function ever
# changes, this copy has to be re-synced by hand (flagged here deliberately,
# since it's the one file in this batch that can't just delegate to super).
extends "res://scripts/BurnerPhone.gd"

func SendDialogue():
	var sequence  = sh.sequenceArray
	var len = sequence.size()
	var randindex
	var firstpart = ""
	var secondpart = ""
	var fulldia = ""
	if (len != 1):
		randindex = randi_range(1, len - 1)
		if(randindex == 8 or randindex == 7): randindex -= 1
		if (sequence[randindex] == "blank"): secondpart = tr("BLANKROUND") % ""
		else: secondpart = tr("LIVEROUND") % ""
		# ACCESSIBILITY: Announce burner phone reveal
		var am = get_node_or_null("/root/AccessibilityManager")
		if am:
			var is_live = sequence[randindex] == "live"
			am.announce_burner_phone(randindex + 1, is_live)
		match (randindex):
			1:
				firstpart = tr("SEQUENCE2")
			2:
				firstpart = tr("SEQUENCE3")
			3:
				firstpart = tr("SEQUENCE4")
			4:
				firstpart = tr("SEQUENCE5")
			5:
				firstpart = tr("SEQUENCE6")
			6:
				firstpart = tr("SEQUENCE7")
		fulldia = tr(firstpart) + "\n" + "... " + tr(secondpart)
	else:
		fulldia = tr("UNFORTUNATE")
		# ACCESSIBILITY: Announce no info available
		var am = get_node_or_null("/root/AccessibilityManager")
		if am: am.announce("Burner phone: Only one shell remaining. No new information.")
	dia.ShowText_Forever(fulldia)
	await get_tree().create_timer(3, false).timeout
	dia.HideText()
