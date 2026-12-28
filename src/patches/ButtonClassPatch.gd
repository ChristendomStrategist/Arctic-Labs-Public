# ButtonClassPatch.gd — patch for res://scripts/ButtonClass.gd
#
# Pattern A (trailing addition). The insertion is the LAST statement of
# OnHover(), inside the `if (isActive && mainActive):` guard, after all of
# the original hover visuals/sound. No awaits anywhere in this file (not a
# coroutine), so a plain Postfix — no `await` needed.
extends "res://scripts/ButtonClass.gd"

func OnHover():
	super.OnHover()
	# ACCESSIBILITY: Announce button name
	_announce_button()

func _announce_button():
	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		var button_name = alias if alias != "" else (tr(orig) if adding_cursor and orig else "button")
		am.announce_menu_item(button_name)
