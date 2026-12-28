# MenuManagerPatch.gd — patch for res://scripts/MenuManager.gd
#
# Two insertion points:
#
# 1. _input(event): a new block added as the FIRST statement, but it's not a
#    simple announce-then-continue Prefix — when it handles a directional key
#    it calls `get_viewport().set_input_as_handled()` and `return`s, i.e. it
#    SUPPRESSES the rest of _input() for that event (needed because the
#    vanilla focus-neighbor wiring on the options sub-screens points back to
#    the hidden main menu, so letting Godot's built-in navigation continue
#    would walk focus out of the visible screen). This is the same
#    guard-prefix-that-may-skip-super shape as ControllerManagerPatch's mouse
#    handling: vanilla `_input()` only reacts to ui_cancel / "exit game"
#    actions, never to plain directional presses, so skipping super for a
#    handled directional key changes nothing vanilla would have done anyway;
#    every other event still reaches `super._input(event)` unchanged.
#
# 2. Show(what): the ORIGINAL insertion doesn't just add an announcement — it
#    REPLACES vanilla's trailing focus-assignment block entirely:
#      vanilla:  if (assigningFocus): if (cursor.controller_active):
#                    focus.grab_focus()
#                controller.previousFocus = focus
#      patched:  _a11y_setup_screen_focus(_a11y_screen_parent(what), focus)
#                _announce_screen(what)
#    `_a11y_setup_screen_focus` grabs focus on the FIRST item of a freshly
#    collected, closed-loop button list for the current screen — a different
#    target than vanilla's raw `focus` whenever that list is non-empty. This
#    is the whole point of the fix (vanilla's focus neighbors escape Options
#    back to the main menu), so it can't be layered on top of super: calling
#    `super.Show(what)` first would let vanilla grab focus on the wrong
#    control, which (via ButtonClass's own hover-announce patch) would fire a
#    spurious/misleading announcement for that wrong control half a frame
#    before we override it. Resolution: full-body override, NOT calling
#    super — a verbatim copy of vanilla Show() (confirmed against
#    vanilla_baseline) with the trailing block swapped for the accessibility
#    version, exactly as the pre-existing modified copy does. No `await`
#    anywhere in vanilla Show(), so nothing async to preserve.
#
# All of the _a11y_* helpers below are brand new (no vanilla equivalent),
# copied verbatim from the pre-existing accessibility code.
extends "res://scripts/MenuManager.gd"

func _input(event):
	# ACCESSIBILITY: drive menu navigation manually through the current screen's
	# button list and consume the event. The vanilla focus neighbours on the
	# sub-screens point back at the (hidden) main menu, so Godot's built-in UI
	# navigation walks focus out of Options and reads the main-menu items. By
	# intercepting the arrows here and snapping focus within _a11y_nav_list, the
	# arrow keys cycle ONLY within the visible screen.
	if not viewing_intro and not _a11y_nav_list.is_empty():
		var dir = 0
		if event.is_action_pressed("ui_down") or event.is_action_pressed("ui_right"):
			dir = 1
		elif event.is_action_pressed("ui_up") or event.is_action_pressed("ui_left"):
			dir = -1
		if dir != 0:
			_a11y_move(dir)
			get_viewport().set_input_as_handled()
			return
	super._input(event)

# --- Show(what): full-body override, no super. See header comment. ---------
func Show(what: String):
	lastScreen = currentScreen
	currentScreen = what
	var focus
	title.visible = false
	for screen in screens: screen.visible = false
	if (what == "main" or what == "sub options"): title.visible = true
	match(what):
		"main":
			parent_main.visible = true
			focus = firstFocus_main
		"sub options":
			parent_suboptions.visible = true
			focus = firstFocus_subOptions
		"credits":
			parent_creds.visible = true
			focus = firstFocus_credits
			anim_creds.play("RESET")
			anim_creds.play("show credits")
			call_deferred("_a11y_read_credits")
		"audio video":
			parent_audiovideo.visible = true
			focus = firstFocus_audioVideo
		"language":
			parent_language.visible = true
			focus = firstFocus_language
		"controller":
			parent_controller.visible = true
			focus = firstFocus_controller
		"rebind controls":
			parent_rebinding.visible = true
			focus = firstFocus_rebinding
	# ACCESSIBILITY: the vanilla focus neighbors on the sub-screens point back to
	# the (hidden) main menu, so arrowing escaped Options into the main menu.
	# Re-wire the current screen's buttons into a closed loop, then focus the first.
	_a11y_setup_screen_focus(_a11y_screen_parent(what), focus)
	# ACCESSIBILITY: Announce screen change
	_announce_screen(what)

func _a11y_regrab(ctrl):
	# Re-assert focus one frame after a screen opens (in case the game's own focus
	# logic stole it on entry) but SILENTLY: _a11y_focus_say already spoke the label,
	# and a second identical announce a frame later sounds like a stutter/echo.
	if ctrl != null and is_instance_valid(ctrl) and ctrl is Control:
		var am = get_node_or_null("/root/AccessibilityManager")
		if am: am.suppress_menu_announce = true
		ctrl.grab_focus()
		if am: am.suppress_menu_announce = false

# Grab focus on a menu button and speak its CORRECT name. The button's own
# ButtonClass auto-announce (driven off the vanilla `alias`) is mismapped on the
# Options sub-screen, so we mute it across the grab and announce a label derived
# from the descriptive "button class_*" child node instead.
func _a11y_focus_say(btn):
	if btn == null or not is_instance_valid(btn) or not (btn is Control): return
	var am = get_node_or_null("/root/AccessibilityManager")
	if am: am.suppress_menu_announce = true
	btn.grab_focus()
	controller.previousFocus = btn
	if am:
		am.suppress_menu_announce = false
		am.announce(_a11y_button_label(btn))

func _a11y_button_label(btn) -> String:
	var bc = _a11y_find_buttonclass_name(btn)
	if bc != "": return bc
	var n = str(btn.name).strip_edges()
	if n.begins_with("button class_"): n = n.substr(13)
	elif n.begins_with("button_"): n = n.substr(7)
	elif n.begins_with("button "): n = n.substr(7)
	return n if n != "" else "button"

func _a11y_find_buttonclass_name(node) -> String:
	for c in node.get_children():
		var cn = str(c.name)
		if cn.begins_with("button class_"):
			return cn.substr(13).strip_edges()
		var deeper = _a11y_find_buttonclass_name(c)
		if deeper != "": return deeper
	return ""

func _a11y_screen_parent(what):
	match what:
		"main": return parent_main
		"sub options": return parent_suboptions
		"credits": return parent_creds
		"audio video": return parent_audiovideo
		"language": return parent_language
		"controller": return parent_controller
		"rebind controls": return parent_rebinding
	return null

# Collect the focusable buttons under a screen, wire them into a closed loop
# (overriding the vanilla neighbors that escape to the main menu), and focus the
# first so arrow keys cycle ONLY within this screen.
var _a11y_nav_list = []

func _a11y_setup_screen_focus(parent_node, fallback):
	_a11y_nav_list = []
	if parent_node != null:
		_a11y_collect_focusable(parent_node, _a11y_nav_list)
	if _a11y_nav_list.is_empty():
		if fallback != null and fallback is Control:
			_a11y_focus_say(fallback)
			call_deferred("_a11y_regrab", fallback)
		return
	_a11y_focus_say(_a11y_nav_list[0])
	call_deferred("_a11y_regrab", _a11y_nav_list[0])

# Move focus through the current screen's button list. Called from _input, which
# consumes the arrow event so nothing else (the vanilla focus neighbors / the
# ControllerManager) can move focus out of this screen.
func _a11y_move(dir):
	var n = _a11y_nav_list.size()
	if n == 0: return
	var cur = get_viewport().gui_get_focus_owner()
	var idx = _a11y_nav_list.find(cur)
	if idx == -1:
		idx = 0
	else:
		# No wrap-around: stop at the first / last item. Re-grabbing the same edge
		# button re-announces it, which signals "top" / "bottom" of the screen.
		idx = clampi(idx + dir, 0, n - 1)
	var target = _a11y_nav_list[idx]
	_a11y_focus_say(target)

func _a11y_collect_focusable(node, out):
	for c in node.get_children():
		if c is Control and c.visible and c.focus_mode != Control.FOCUS_NONE:
			out.append(c)
		_a11y_collect_focusable(c, out)

func _announce_screen(screen_name: String):
	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		var readable_name = ""
		match screen_name:
			"main":
				readable_name = "Main Menu"
			"sub options":
				readable_name = "Options. Audio Video, Language, Credits, Exit."
			"audio video":
				readable_name = "Audio and Video Settings. Volume, Fullscreen, Windowed, Colorblind mode, Music toggle."
			"language":
				readable_name = "Language Selection"
			"controller":
				readable_name = "Controller Settings"
			"credits":
				readable_name = "Credits"
			"rebind controls":
				readable_name = "Rebind Controls"
			_:
				readable_name = screen_name.replace("_", " ").capitalize()
		am.announce(readable_name)

# ACCESSIBILITY: read the credits text aloud (queued after the "Credits"
# announcement) so the screen is not just a silent scroll.
func _a11y_read_credits():
	var am = get_node_or_null("/root/AccessibilityManager")
	if am == null or parent_creds == null: return
	var t = _a11y_collect_text(parent_creds).strip_edges()
	if t != "":
		am.announce_queued(t)

func _a11y_collect_text(n) -> String:
	if n == null: return ""
	var s = ""
	for c in n.get_children():
		if c is Label or c is RichTextLabel:
			var ct = str(c.text).strip_edges()
			if ct != "": s += ct + ". "
		s += _a11y_collect_text(c)
	return s
