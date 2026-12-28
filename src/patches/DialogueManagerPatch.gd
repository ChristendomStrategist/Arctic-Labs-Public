# DialogueManagerPatch.gd — patch for res://scripts/DialogueManager.gd
#
# Two insertion points, both reading only `activeText` (an unmutated
# parameter — safe from either side):
#
# 1. ShowText_ForDuration(activeText, showDuration): original insertion sits
#    after TickText() but before the duration `await`. TickText() is called
#    WITHOUT await (fire-and-forget, per vanilla_baseline — confirmed no
#    `await TickText()` anywhere), so whether our announce runs immediately
#    before or after that bare call makes no observable difference. Treated
#    as Pattern B (Prefix): announce first, then `await super...` since this
#    function itself awaits internally (the duration timer).
#
# 2. ShowText_Forever(activeText): original insertion is the LAST statement
#    (after `scaling = false`). Pattern A (Postfix). No `await` anywhere in
#    this function's vanilla body, so no `await` needed on the super call.
extends "res://scripts/DialogueManager.gd"

func ShowText_ForDuration(activeText: String, showDuration: float):
	# ACCESSIBILITY: Announce dealer dialogue
	_announce_dialogue(activeText)
	await super.ShowText_ForDuration(activeText, showDuration)

func ShowText_Forever(activeText: String):
	super.ShowText_Forever(activeText)
	# ACCESSIBILITY: Announce dealer dialogue
	_announce_dialogue(activeText)

# === ACCESSIBILITY ===
func _announce_dialogue(text: String):
	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		# Clean up dialogue text for TTS
		var clean_text = text.replace("\n", " ").strip_edges()
		if clean_text != "":
			# Use interrupt=false so dealer speech doesn't get cut off by game events
			am.announce("Dealer: " + clean_text, false)
