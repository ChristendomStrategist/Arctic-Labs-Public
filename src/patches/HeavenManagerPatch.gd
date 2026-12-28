# HeavenManagerPatch.gd — patch for res://scripts/HeavenManager.gd
#
# Three insertion points, all straightforward:
#
# 1. _ready(): announce is the FIRST statement -> Pattern B (Prefix). _ready()
#    is a coroutine (awaits at its tail) -> `await super._ready()`. No
#    @onready vars in this file (checked), so the swap-before-_ready() timing
#    (CONVENTIONS.md #2) is safe.
# 2. BeginLoop(): announce is the LAST statement -> Pattern A (Postfix).
#    Coroutine -> `await super.BeginLoop()`.
# 3. Fly(): announce is the LAST statement (before a trailing `pass`, which
#    is a no-op) -> Pattern A (Postfix). Coroutine -> `await super.Fly()`.
extends "res://scripts/HeavenManager.gd"

func _ready():
	# ACCESSIBILITY (#7): announce the death / heaven screen on entry.
	_a11y("You died. You are in heaven.")
	await super._ready()

# Called by PatchLoader if this node was patched RETROACTIVELY (already in the
# tree at bootstrap, so the _ready() above never ran for it). In practice the
# heaven scene loads long after bootstrap and takes the normal pre-_ready() path,
# so this is belt-and-braces. Accessibility half only — never super._ready().
func _a11y_post_swap():
	_a11y("You died. You are in heaven.")

func BeginLoop():
	await super.BeginLoop()
	_a11y("Press Enter at the door to continue.")

func Fly():
	await super.Fly()
	_a11y("Retry, or Exit. Use arrow keys and Enter to choose.")

func _a11y(text):
	var am = get_node_or_null("/root/AccessibilityManager")
	if am: am.announce(text)
