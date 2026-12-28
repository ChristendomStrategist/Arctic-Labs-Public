# MP_ButtonClassPatch.gd — patch for
# res://multiplayer/scripts/global scripts/MP_ButtonClass.gd
#
# IMPORTANT: this short filename exists TWICE in the real PCK — once under
# "global scripts/" (class_name MP_ButtonClass2, the one modified in this
# repo's src/multiplayer/scripts/MP_ButtonClass.gd and patched here) and once
# under "user scripts/" (class_name MP_ButtonClass, a DIFFERENT file with a
# different _ready() body). Confirmed by diffing src/multiplayer/scripts/
# MP_ButtonClass.gd against both vanilla copies — it matches "global
# scripts/" byte-for-byte except for the accessibility insertion below.
extends "res://multiplayer/scripts/global scripts/MP_ButtonClass.gd"

# --- OnHover(): Pattern A/C hybrid (trailing, condition re-checked) --------
# The original insertion is the LAST statement in the function, but it's
# nested two levels inside `if properties.is_active: if (isActive &&
# mainActive):`. Vanilla also has a `print("on hover")` as the first
# statement inside that block, which this patch intentionally preserves
# (via super) rather than dropping — it's a harmless debug print, not worth
# losing 100%-vanilla-body fidelity over. Since none of properties.is_active /
# isActive / mainActive are mutated anywhere in OnHover(), it's safe to
# re-check the exact same gating condition AFTER calling super (Pattern C)
# instead of trying to inject the announce mid-branch.
func OnHover():
	super.OnHover()
	if properties.is_active and isActive and mainActive:
		_a11y_announce()

func _a11y_announce():
	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		var n = alias if alias != "" else "button"
		am.announce_menu_item(n)
