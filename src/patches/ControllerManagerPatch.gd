# ControllerManagerPatch.gd — patch for res://scripts/ControllerManager.gd
#
# The core "pin the game into keyboard/controller focus mode forever" fix —
# arguably the single most load-bearing accessibility change in the whole
# mod, since the vanilla game drops keyboard focus (and with it, the screen
# reader) the moment it thinks the mouse is active. Four insertion points:
#
# 1. _ready(): trailing addition (Pattern A) — forces cursor.controller_active
#    true after the vanilla setup runs. No awaits in this file at all, so
#    plain Postfix throughout.
# 2. _process(delta): trailing addition (Pattern A) — re-forces
#    cursor.controller_active every frame in case anything flipped it off.
# 3. SetMainControllerState(controllerActive): the original insertion
#    OVERWRITES the incoming parameter (forcing it to true) before the
#    vanilla `match` runs. That's Pattern B (leading), except the "leading
#    code" mutates the value being handed to super rather than running
#    independently — so the override transforms the argument, then passes
#    the transformed value to super instead of the caller's raw one.
# 4. _input(event): the original insertion adds `if _a11y_force: return` as
#    the FIRST statement inside the InputEventMouseMotion and
#    InputEventMouseButton branches specifically — i.e. it doesn't just
#    ANNOUNCE something, it SUPPRESSES the vanilla mouse-disables-controller
#    behavior for those two event types. That can't be expressed as calling
#    super and then doing more work (super would already have flipped
#    cursor.controller_active off by the time control returns). Instead this
#    is a guard-prefix that conditionally skips calling super entirely: for a
#    mouse motion/button event while forced, swallow it (return without
#    calling super) — for every other event type (joypad, key, or anything
#    else), defer to super unchanged. Since vanilla's own _input() never did
#    anything with mouse events other than the code we're suppressing, and
#    non-mouse events always still reach super, this is behaviorally
#    equivalent to the original insertion, just expressed as an early return
#    instead of two inline `if` guards nested inside super's own body (which
#    isn't reachable from outside).
extends "res://scripts/ControllerManager.gd"

# ACCESSIBILITY: blind players navigate by keyboard only. The vanilla game keeps
# flipping between "mouse mode" and "controller (focus) mode", and mouse mode
# releases keyboard focus — which kills navigation AND the screen reader on every
# screen past the main menu (intro, signature, combat). So we pin the game into
# controller/focus mode permanently and never let the mouse turn it off. This is
# what makes the whole game keyboard-navigable through its own focus system.
var _a11y_force := true

func _ready():
	super._ready()
	if _a11y_force and cursor != null:
		cursor.controller_active = true

# Called by PatchLoader when this node was patched RETROACTIVELY (it was already
# in the tree at bootstrap, so the _ready() above never ran for it). Contains
# only the accessibility half — never super._ready(), which vanilla already ran.
# The _process() override below would restore this within a frame anyway; doing
# it here too means focus mode is correct immediately rather than one frame late.
func _a11y_post_swap():
	if _a11y_force and cursor != null:
		cursor.controller_active = true

func _process(delta):
	super._process(delta)
	# Hold focus mode on every frame. If anything flipped it off (a stray mouse
	# event, a screen transition), restore it so keyboard navigation never dies.
	if _a11y_force and cursor != null and not cursor.controller_active:
		cursor.controller_active = true

func SetMainControllerState(controllerActive: bool):
	# ACCESSIBILITY: never actually disable focus mode — treat every transition
	# as "controller on" so the incoming screen grabs focus on its first button.
	var forced_active = controllerActive
	if _a11y_force: forced_active = true
	super.SetMainControllerState(forced_active)

func _input(event):
	if _a11y_force and (event is InputEventMouseMotion or event is InputEventMouseButton):
		return   # ACCESSIBILITY: keyboard-only; ignore the mouse
	super._input(event)
