# MP_ControllerManagerPatch.gd — patch for
# res://multiplayer/scripts/MP_ControllerManager.gd
#
# Real vanilla location confirmed FLAT, directly under
# vanilla_baseline/multiplayer/scripts/MP_ControllerManager.gd (no "global
# scripts"/"user scripts" subfolder — class_name MP_ControllerManager).
extends "res://multiplayer/scripts/MP_ControllerManager.gd"

# ACCESSIBILITY: same fix as the single-player ControllerManager — pin the game
# into keyboard-focus mode and never let the mouse turn it off, so blind players
# can navigate the multiplayer lobby and matches by keyboard.
var _a11y_force := true

# --- _ready(): Pattern A (trailing) -----------------------------------------
func _ready():
	super._ready()
	if _a11y_force and cursor != null:
		cursor.controller_active = true

# Called by PatchLoader when this node was patched RETROACTIVELY (already in the
# tree at bootstrap, so the _ready() above never ran for it). Accessibility half
# only — never super._ready(), which vanilla already ran.
func _a11y_post_swap():
	if _a11y_force and cursor != null:
		cursor.controller_active = true

# --- _process(delta): Pattern A (trailing) ----------------------------------
# Hold focus mode on every frame. If anything flipped it off (a stray mouse
# event, a screen transition), restore it so keyboard navigation never dies.
func _process(delta):
	super._process(delta)
	if _a11y_force and cursor != null and not cursor.controller_active:
		cursor.controller_active = true

# --- _on_focus_changed(control): Pattern B, AND'd guard reproduced as a ----
# leading early-return ------------------------------------------------------
# Vanilla changed `if (control != null):` to
# `if control != null and is_instance_valid(control):` — an extra condition
# ANDed onto the existing single-statement gate, not a genuine insertion.
# Reproduced here as an early return for the negated condition before calling
# super, which is exactly equivalent (super's own `control != null` check is
# then trivially true whenever it's reached).
func _on_focus_changed(control: Control):
	if control == null or not is_instance_valid(control):
		return
	super._on_focus_changed(control)

# --- SetMainControllerState(controllerActive): Pattern B (leading param ----
# transform) ------------------------------------------------------------
# Original insertion is the literal first line, mutating the PARAMETER before
# the vanilla match statement reads it — safe to do the same transform here
# and pass the transformed value into super.
func SetMainControllerState(controllerActive: bool):
	if _a11y_force: controllerActive = true
	super.SetMainControllerState(controllerActive)

# --- _input(event): guarded early-return reproducing two per-branch --------
# early-returns -----------------------------------------------------------
# Vanilla's insertion adds `if _a11y_force: return` as the first statement of
# BOTH the InputEventMouseMotion and InputEventMouseButton elif branches
# (both nested inside `if (dynamicallySwappingDevice && checkingForInput):`).
# Since those are the only two branches touched, and neither branch's
# original code needs to run when force-mode is on, this is reproduced as a
# single guarded early-return before super() covering both event types —
# equivalent to mirroring both branches individually, without duplicating any
# of vanilla's actual mouse-handling logic.
func _input(event):
	if _a11y_force and (event is InputEventMouseMotion or event is InputEventMouseButton):
		if dynamicallySwappingDevice and checkingForInput:
			return
	super._input(event)

# --- SetRebindFocus(settingToPrevious): Pattern B (leading guard clause) ---
# Guards against a freed `previousFocus` (a scene-change during spammed
# arrows could already have freed the node) — grab/release_focus on a freed
# node hard-crashes the engine. A clean early return before super; nothing
# else in the function is needed to evaluate it.
func SetRebindFocus(settingToPrevious: bool):
	if not is_instance_valid(previousFocus):
		return
	super.SetRebindFocus(settingToPrevious)

# --- SetPrevFocus(grabbing): full reimplementation (statement changed, -----
# not just inserted) ---------------------------------------------------
# Both branches wrap their previousFocus.grab_focus()/release_focus() call in
# an added is_instance_valid() check (same freed-node crash guard as
# SetRebindFocus above), sandwiched between other statements
# (ExitButtons(), the SetFilter loop, fs1/fs2 flips) that must still run
# either way — there's no single point to Prefix/Postfix around, so the
# whole function is reproduced with just those two calls guarded.
func SetPrevFocus(grabbing: bool):
	if (grabbing && !fs1):
		ExitButtons()
		if (settingFilter): for b in buttons:  b.SetFilter("ignore")
		if previousFocus != null and is_instance_valid(previousFocus):
			previousFocus.grab_focus()
		fs2 = false
		fs1 = true
	elif (!grabbing && !fs2):
		ExitButtons()
		if previousFocus != null and is_instance_valid(previousFocus): previousFocus.release_focus()
		if (stoppingOverride): mouseRaycast.StopRaycastOverride()
		if (settingFilter): for b in buttons:  b.SetFilter("stop")
		fs1 = false
		fs2 = true
