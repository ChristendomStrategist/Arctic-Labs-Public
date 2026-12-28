# OptionsManagerPatch.gd — patch for res://scripts/OptionsManager.gd
#
# Two shapes of insertion:
#
# 1. Adjust(alias): a `match(alias):` block where every branch gets an
#    announce as its LAST statement. Two of the branches ("increase"/
#    "decrease") need the POST-update `setting_volume` (a member the branch
#    itself just mutated with a clamped +/-0.05) — the other four branches'
#    text depends only on `alias` itself, already known. Rather than treating
#    this as Pattern E (branch-mirrored Prefix, which would need to predict
#    the clamped volume value before super runs), it's simpler and equally
#    correct as a single Postfix: call `super.Adjust(alias)` first (the ONE
#    real mutation), then re-run a small `match(alias)` that reads the
#    now-updated `setting_volume` member for the volume cases and just uses
#    `alias` directly for the rest. No `await` in this function.
#
# 2. Four independent single-statement functions (ToggleColorblind,
#    ToggleGreyscaleDeath, AdjustLanguage, AdjustSettings_music): each
#    insertion is the LAST statement -> Pattern A (Postfix). No awaits.
extends "res://scripts/OptionsManager.gd"

func Adjust(alias: String):
	super.Adjust(alias)
	match(alias):
		"increase":
			_announce_setting("Volume " + str(int(setting_volume * 100)) + " percent")
		"decrease":
			_announce_setting("Volume " + str(int(setting_volume * 100)) + " percent")
		"controller enable":
			_announce_setting("Controller enabled")
		"controller disable":
			_announce_setting("Controller disabled")
		"windowed":
			_announce_setting("Windowed mode")
		"fullscreen":
			_announce_setting("Fullscreen mode")

func ToggleColorblind():
	super.ToggleColorblind()
	_announce_setting("Colorblind mode " + ("on" if setting_colorblind else "off"))

func ToggleGreyscaleDeath():
	super.ToggleGreyscaleDeath()
	_announce_setting("Greyscale death " + ("on" if setting_greyscale_death else "off"))

func AdjustLanguage(alias: String):
	super.AdjustLanguage(alias)
	_announce_setting("Language set to " + alias)

func AdjustSettings_music():
	super.AdjustSettings_music()
	_announce_setting("Music " + ("on" if setting_music_enabled else "off"))

# === ACCESSIBILITY ===
func _announce_setting(text: String):
	var am = get_node_or_null("/root/AccessibilityManager")
	if am:
		am.announce(text)
