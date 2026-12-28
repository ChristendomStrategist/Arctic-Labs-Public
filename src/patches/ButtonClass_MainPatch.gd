# ButtonClass_MainPatch.gd — patch for res://scripts/ButtonClass_Main.gd
#
# Pattern A (trailing addition). The insertion sits right after the
# `if (isDynamic): ...` block but is a SIBLING to it (one indent level out —
# confirmed against vanilla), so it's the last statement of the whole
# `if (isActive && mainActive):` guard, i.e. the end of OnHover(). No awaits
# in this file, so a plain Postfix.
extends "res://scripts/ButtonClass_Main.gd"

func OnHover():
	super.OnHover()
	# ACCESSIBILITY: Announce focused element
	_announce_focus()

# === ACCESSIBILITY ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_focus():
	var am = _get_accessibility_manager()
	if am == null:
		return

	var announce_text = ""

	# Signature keyboard keys
	if isSignature and alias_signature != "":
		if alias_signature == "backspace":
			announce_text = "Backspace"
		elif alias_signature == "enter":
			announce_text = "Enter"
		else:
			announce_text = alias_signature.to_upper()
	# Regular navigation buttons
	elif alias != "":
		match alias:
			"bathroom door": announce_text = "Door to hallway"
			"backroom door": announce_text = "Door to game room"
			"pill bottle": announce_text = "Pill bottle, endless mode"
			"pill choice yes": announce_text = "Yes, take the pill"
			"pill choice no": announce_text = "No, refuse the pill"
			"crt": announce_text = "Terminal"
			"shotgun": announce_text = "Shotgun"
			"text dealer": announce_text = "Shoot dealer"
			"text you": announce_text = "Shoot yourself"
			"briefcase intake": announce_text = "Draw item from briefcase"
			"double yes": announce_text = "Yes, double or nothing"
			"double no": announce_text = "No, take winnings"
			"release form on table": announce_text = "Waiver, sign to begin"
			_: announce_text = alias.replace("_", " ").capitalize()

	if announce_text != "":
		am.announce(announce_text)
