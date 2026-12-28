# SignatureManagerPatch.gd — patch for res://scripts/SignatureManager.gd
#
# Five insertion points across five functions:
#
# 1. PickUpWaiver(): announce is the LAST statement -> Pattern A (Postfix).
#    Coroutine (awaits internally) -> `await super.PickUpWaiver()`.
#
# 2. GetInput(letterAlias, specialAlias): announce sits right after `input`
#    is computed (`input = letterAlias if letterAlias != "" else specialAlias`)
#    and before the if/else that dispatches to Input_Letter/Input_Enter/
#    Input_Backspace. `input` is derived from the two UNMUTATED parameters via
#    a trivial, deterministic, side-effect-free transform — Pattern D's
#    "narrower exception" (CONVENTIONS.md #7) applies: safe to recompute in a
#    Prefix instead of needing a Postfix. No `await` in this function.
#
# 3. Input_Letter(alias): announce is the LAST statement (before a trailing
#    `pass`) -> Pattern A (Postfix), reading `letterArray`/`markerIndex`
#    AFTER super has updated them. No `await`.
#
# 4. Input_Enter(): the trickiest one. Three early-return guards
#    (empty / "dealer" / "god") each gain an announce-then-return, plus a
#    4th "Signed as X" announce right before the original's (always-true at
#    that point) `if (fullstring != ""):` block. `fullstring` is technically
#    a MEMBER (`var fullstring = ""` at the top of the class) but is fully
#    rebuilt from `letterArray` (also unmutated up to this point) as the
#    FIRST thing this function does, via a small read-only loop — Pattern C,
#    safe to replicate in a Prefix. Once the message is chosen, we call
#    `await super.Input_Enter()` UNCONDITIONALLY (not just for the "success"
#    case): vanilla's own early-return branches (including the "god" one,
#    which also unlocks an achievement) are read-only wrt our announcement
#    and produce no conflicting side effects, so there's no need to skip
#    super in any branch — simpler than the guard-skip pattern used
#    elsewhere in this batch. Coroutine -> `await`.
#
# 5. Input_Backspace(): announce is the LAST statement (before a trailing
#    `pass`) -> Pattern A (Postfix). No `await`.
extends "res://scripts/SignatureManager.gd"

func PickUpWaiver():
	await super.PickUpWaiver()
	# ACCESSIBILITY: Announce signature keyboard instructions
	_announce_keyboard_ready()

func GetInput(letterAlias: String, specialAlias: String):
	var _input_val = letterAlias if letterAlias != "" else specialAlias
	# ACCESSIBILITY: Announce key pressed
	_announce_key(_input_val)
	super.GetInput(letterAlias, specialAlias)

func Input_Letter(alias: String):
	super.Input_Letter(alias)
	# ACCESSIBILITY: Announce current text
	_announce_current_typed_text()

func Input_Enter():
	# ACCESSIBILITY: mirror vanilla's read-only fullstring-from-letterArray
	# build (Pattern C) purely to choose which message to announce; vanilla's
	# own copy of this same computation still runs, harmlessly, inside super.
	var _chararray = []
	for letter in letterArray:
		if (letter.text != ""):
			_chararray.append(letter.text)
	var _fullstring = ""
	for l in _chararray: _fullstring += l

	if (_fullstring == ""):
		_announce_text("Name is empty. Type your name first.")
	elif (_fullstring == "dealer"):
		_announce_text("Cannot use that name.")
	elif (_fullstring == "god"):
		_announce_text("Cannot use that name.")
	else:
		# ACCESSIBILITY: Announce name confirmed
		_announce_text("Signed as " + _fullstring)

	# Input_Enter() awaits internally (the punch-in animation) — must await
	# the super call. Vanilla's own early-return branches (including the
	# "god" achievement unlock) run exactly as before; nothing here skips them.
	await super.Input_Enter()

func Input_Backspace():
	super.Input_Backspace()
	# ACCESSIBILITY: Announce remaining text
	_announce_current_typed_text()

# === ACCESSIBILITY ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_text(text: String):
	var am = _get_accessibility_manager()
	if am:
		am.announce(text)

func _announce_keyboard_ready():
	var am = _get_accessibility_manager()
	if am:
		am.announce("Signature keyboard. Use arrow keys to navigate letters. Press Enter or click to type. Maximum 6 characters. Press Enter on the Enter key when done.")

func _announce_key(key: String):
	var am = _get_accessibility_manager()
	if am:
		var announcement = ""
		if key == "enter":
			announcement = "Enter"
		elif key == "backspace":
			announcement = "Backspace"
		else:
			announcement = key.to_upper()
		am.announce(announcement)

func _get_current_text() -> String:
	var text = ""
	for letter in letterArray:
		if letter.text != "":
			text += letter.text
	return text

func _announce_current_typed_text():
	var am = _get_accessibility_manager()
	if am:
		var current = _get_current_text()
		if current == "":
			am.announce("Empty", false)
		else:
			# Spell out the name letter by letter
			var spelled = ""
			for i in range(current.length()):
				spelled += current[i].to_upper()
				if i < current.length() - 1:
					spelled += " "
			am.announce(spelled, false)
