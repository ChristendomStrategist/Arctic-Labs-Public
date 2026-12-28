# AccessibilityManager.gd - NVDA/TTS Screen Reader Support for Buckshot Roulette
# Add this as an AutoLoad singleton named "AccessibilityManager"
extends Node

# Mod version, spoken once at startup by _announce_startup() so a player (or the
# person helping them troubleshoot) can confirm which build is running just by
# listening. Bump alongside the top CHANGELOG.md entry.
const MOD_VERSION := "1.4.0"

# Configuration
var enabled: bool = true
var speech_rate: float = 1.0  # Speed multiplier for TTS

# TTS voice ID - will use default voice
var voice_id: String = ""

# Prism screen-reader bridge (GDExtension, loaded at runtime from next to the
# game exe). When present, announcements go to the player's REAL screen reader
# (NVDA / JAWS / ...) instead of the engine's SAPI voice. Null => not loaded,
# and everything transparently falls back to DisplayServer TTS.
var _prism = null

# Track game state for context-aware announcements
var last_player_health: int = 0
var last_dealer_health: int = 0
var current_turn: String = "player"  # "player" or "dealer"
var shells_announced: bool = false

# Log file for debugging
var log_file_path: String = "user://accessibility_log.txt"

func _ready() -> void:
	# Write to log file to confirm we loaded
	_write_log("=== AccessibilityManager Starting ===")

	# Get available voices
	var voices = DisplayServer.tts_get_voices()
	_write_log("Found %d TTS voices" % voices.size())

	# List voices and find English one
	for v in voices:
		_write_log("Voice: %s" % str(v))
		if voice_id == "" and "en" in str(v.get("language", "")).to_lower():
			voice_id = v.get("id", "")
			_write_log("Selected voice: %s" % voice_id)

	# If no English voice found, use first available
	if voice_id == "" and voices.size() > 0:
		voice_id = voices[0].get("id", "")
		_write_log("Fallback to first voice: %s" % voice_id)

	print("AccessibilityManager: Initialized with %d voices, using: %s" % [voices.size(), voice_id])
	_write_log("Initialization complete")

	# Bring up the Prism screen-reader bridge (silent no-op + TTS fallback if
	# the extension isn't installed next to the exe).
	_try_load_prism()

	# Announce on startup
	call_deferred("_announce_startup")
	# Claim input priority so our hotkeys are never swallowed by a gameplay node.
	call_deferred("_a11y_raise_input_priority")

func _write_log(text: String) -> void:
	var file = FileAccess.open(log_file_path, FileAccess.READ_WRITE)
	if file == null:
		file = FileAccess.open(log_file_path, FileAccess.WRITE)
	if file:
		file.seek_end()
		file.store_line("[%s] %s" % [Time.get_datetime_string_from_system(), text])
		file.close()

func _announce_startup() -> void:
	await get_tree().create_timer(1.0).timeout
	announce("Accessibility enabled. Buckshot Access version %s." % MOD_VERSION)

# Track when dealer is speaking to avoid interruption
var _dealer_speaking_until: float = 0.0

# Set by note_item_grab() right after "Got <item>" is spoken. For a short window
# every announce QUEUES instead of interrupting: the grab flow moves focus to the
# grid ~1s later and that slot announce was cutting the item name off mid-word
# (round 1 only survived because the first-time tutorial added delay).
var _last_grab_ms: int = 0

func note_item_grab() -> void:
	_last_grab_ms = Time.get_ticks_msec()

# Core announcement function
func announce(text: String, interrupt: bool = true, buffer: bool = true) -> void:
	if not enabled:
		return
	if interrupt and Time.get_ticks_msec() - _last_grab_ms < 2000:
		interrupt = false

	print("[A11Y] " + text)
	_write_log("ANNOUNCE: " + text)
	last_message = text
	# Log into the reviewable history buffer (skip menu navigation noise).
	if buffer:
		_buffer_add(text)

	# Route through Prism (real screen reader) when available; otherwise fall
	# back to the engine's built-in TTS.
	_speak_raw(text, interrupt)

# Delayed announcement to avoid cutting off dealer dialogue
func announce_delayed(text: String, delay: float = 0.5) -> void:
	if not enabled:
		return
	await get_tree().create_timer(delay).timeout
	announce(text, false)

# Announce without interrupting - for game events that should queue
func announce_queued(text: String) -> void:
	announce(text, false)

# Stop current speech
func stop() -> void:
	if _prism != null:
		_prism.stop()
	else:
		DisplayServer.tts_stop()

# Route a single utterance to Prism if loaded, else the engine's TTS.
func _speak_raw(text: String, interrupt: bool) -> void:
	if _prism != null:
		_prism.speak(text, interrupt)
		return
	if interrupt:
		DisplayServer.tts_stop()
	DisplayServer.tts_speak(text, voice_id)

# Load the Prism GDExtension that ships next to the game executable and create
# its Prism instance. Uses string-based APIs only (ClassDB.instantiate, not
# Prism.new()) so this script still parses fine where the extension is absent.
# Any failure is logged and leaves _prism null -> engine TTS keeps working.
func _try_load_prism() -> void:
	var exe_dir := OS.get_executable_path().get_base_dir()
	var gdext := exe_dir.path_join("prism.gdextension")
	if not FileAccess.file_exists(gdext):
		_write_log("Prism: %s not found; using engine TTS" % gdext)
		return
	if not ClassDB.class_exists("Prism"):
		var mgr = Engine.get_singleton("GDExtensionManager")
		if mgr == null:
			_write_log("Prism: GDExtensionManager singleton unavailable; using engine TTS")
			return
		var status = mgr.load_extension(gdext)
		_write_log("Prism: load_extension(%s) -> %s" % [gdext, str(status)])
	if ClassDB.class_exists("Prism"):
		_prism = ClassDB.instantiate("Prism")
	if _prism != null and _prism.has_method("initialize"):
		var ok = _prism.initialize()
		_write_log("Prism: initialize=%s backend=%s" % [str(ok), str(_prism.backend_name())])
		if not ok:
			_prism = null
	else:
		_prism = null
	_write_log("Prism: %s" % ("ACTIVE" if _prism != null else "fallback to engine TTS"))

# === GAME STATE ANNOUNCEMENTS ===

# Called when shells are loaded into the shotgun
func announce_shells_loaded(live_count: int, blank_count: int) -> void:
	var total = live_count + blank_count
	var msg = "Shotgun loaded. %d shells total. %d live, %d blank." % [total, live_count, blank_count]
	# Use queued to avoid cutting off dealer dialogue
	announce(msg, false)
	shells_announced = true

# Called at the start of a new round
func announce_round_start(round_number: int, player_hp: int, dealer_hp: int) -> void:
	last_player_health = player_hp
	last_dealer_health = dealer_hp
	var msg = "Round %d. You have %d health. Dealer has %d health." % [round_number + 1, player_hp, dealer_hp]
	# Queue so it doesn't cut off dealer dialogue
	announce(msg, false)

# Called when it becomes the player's turn
func announce_player_turn() -> void:
	current_turn = "player"
	# Use queued to avoid cutting off dealer dialogue
	announce("Your turn.", false)

# Called when it becomes the dealer's turn
func announce_dealer_turn() -> void:
	current_turn = "dealer"
	# Use queued to avoid cutting off dealer dialogue
	announce("Dealer's turn.", false)

# Called after a shot is fired
func announce_shot_result(target: String, was_live: bool, target_health: int) -> void:
	var shell_type = "Live" if was_live else "Blank"
	var result = ""

	if was_live:
		if target == "player":
			result = "Bang! You took damage. %d health remaining." % target_health
		else:
			result = "Bang! Dealer hit. Dealer has %d health." % target_health

		if target_health <= 0:
			if target == "player":
				result += " You are down!"
			else:
				result += " Dealer is down!"
	else:
		result = "Click. Blank round."
		if target == "player":
			result += " You get another turn."

	# Shot results are important - use interrupt to ensure they're heard
	announce(result, true)

# Called when health changes
func announce_health_change(who: String, new_health: int, old_health: int) -> void:
	if new_health == old_health:
		return

	var damage = old_health - new_health
	if damage > 0:
		if who == "player":
			announce("You took %d damage. %d health remaining." % [damage, new_health])
		else:
			announce("Dealer took %d damage. %d health remaining." % [damage, new_health])
	elif damage < 0:
		# Healing (cigarettes, medicine)
		var healed = -damage
		if who == "player":
			announce("You healed %d. %d health now." % [healed, new_health])
		else:
			announce("Dealer healed %d. %d health now." % [healed, new_health])

# Called when an item is picked up
func announce_item_pickup(item_name: String) -> void:
	announce("Picked up %s." % item_name)

# Called when an item is used
func announce_item_use(item_name: String, result: String = "") -> void:
	var msg = "Used %s." % item_name
	if result != "":
		msg += " " + result
	announce(msg)

# Called when magnifying glass reveals shell type
func announce_shell_peek(is_live: bool) -> void:
	if is_live:
		announce("Magnifying glass shows: Live round in chamber.")
	else:
		announce("Magnifying glass shows: Blank round in chamber.")

# Called when burner phone reveals a shell in sequence
func announce_burner_phone(position: int, is_live: bool) -> void:
	var shell_type = "live" if is_live else "blank"
	announce("Burner phone: Shell %d is %s." % [position, shell_type])

# Called when handsaw is used
func announce_handsaw_used() -> void:
	announce("Handsaw used. Shotgun will deal double damage.")

# Called when handcuffs are used
func announce_handcuffs_used(target: String) -> void:
	if target == "dealer":
		announce("Handcuffs used on dealer. Dealer skips next turn.")
	else:
		announce("You are handcuffed. You will skip your next turn.")

# Called when handcuffs break
func announce_handcuffs_break(who: String) -> void:
	if who == "player":
		announce("Your handcuffs break. You can act again.")
	else:
		announce("Dealer's handcuffs break.")

# Called when cigarettes are used
func announce_cigarettes_used(who: String, healed: int, new_health: int) -> void:
	if who == "player":
		announce("Smoked cigarette. Healed %d. %d health now." % [healed, new_health])
	else:
		announce("Dealer smoked. Dealer at %d health." % new_health)

# Called when beer is used to eject a shell
func announce_beer_used(ejected_shell: String) -> void:
	announce("Beer used. Ejected %s round." % ejected_shell)

# Called when inverter is used
func announce_inverter_used() -> void:
	announce("Inverter used. Current shell type swapped.")

# Called when medicine is used (expired medicine in some versions)
func announce_medicine_used(healed: bool, amount: int, new_health: int) -> void:
	if healed:
		announce("Medicine worked. Healed %d. %d health now." % [amount, new_health])
	else:
		announce("Medicine backfired! Lost %d health. %d remaining." % [amount, new_health])

# Called when adrenaline is used to steal an item
func announce_adrenaline_used(stolen_item: String) -> void:
	announce("Adrenaline used. Stole dealer's %s." % stolen_item)

# Called when game ends
func announce_game_over(player_won: bool) -> void:
	if player_won:
		announce("Victory! You defeated the dealer.")
	else:
		announce("Game over. The dealer wins.")

# Called when entering a new stage/batch
func announce_new_stage(stage_number: int) -> void:
	announce("Stage %d begins." % stage_number)

# Announce remaining shells
func announce_shells_remaining(count: int) -> void:
	if count == 1:
		announce("1 shell remaining.")
	else:
		announce("%d shells remaining." % count)

# Announce current health status on demand
func announce_current_status(player_hp: int, dealer_hp: int, shells_left: int) -> void:
	var msg = "Status: You have %d health. Dealer has %d health. %d shells in chamber." % [player_hp, dealer_hp, shells_left]
	announce(msg, true, false)

# === MENU NAVIGATION ===

# === EJECTED-SHELL HISTORY (F4) ===
# Sighted players read the spent shell casings on the table (red = live, blue =
# blank) to track what has been fired. We mirror that: record every ejected shell
# per side and let the player hear the last two of each on demand with F4.
var _player_ejected: Array = []
var _dealer_ejected: Array = []

# Remaining-shell tally (SP + MP). FAIRNESS RULE: a sighted player only sees the
# composition at LOAD time and must count public removals (fired shells, beer
# ejections) in their head. A/S give exactly that and nothing more: seeded at the
# load announce, decremented only by publicly visible ejections via
# record_ejected_shell, NEVER read from the game's live sequence array.
var _mp_live_left := -1
var _mp_blank_left := -1
var _inverter_since_load := false

# Called from MP_RoundManager.LoadShotgun / ShellSpawner for each freshly loaded shotgun.
func mp_shells_loaded(live: int, blank: int) -> void:
	_mp_live_left = live
	_mp_blank_left = blank
	_inverter_since_load = false

# The inverter's result is hidden from EVERYONE at the table, so it must not
# update the split (reading it through A/S was the "mod cheats" report). We only
# remember one was used so A/S can flag the uncertainty a sighted player has.
func mp_shell_inverted(_new_is_live: bool) -> void:
	_inverter_since_load = true

func record_ejected_shell(who: String, shell_type: String) -> void:
	if shell_type != "live" and shell_type != "blank": return
	var arr = _dealer_ejected if who == "dealer" else _player_ejected
	arr.append(shell_type)
	while arr.size() > 2: arr.pop_front()
	# SINGLEPLAYER ONLY: mirror the sighted player counting spent casings in real time,
	# decrementing on every publicly-visible ejection (shot or beer). In MULTIPLAYER the
	# tally is FROZEN to the last reload and refreshes only when the gun is reloaded
	# (mp_shells_loaded) — live per-shot tracking desynced across clients, so A/S there
	# report the load-time split until the next reload.
	if not _is_mp():
		if shell_type == "live" and _mp_live_left > 0: _mp_live_left -= 1
		elif shell_type == "blank" and _mp_blank_left > 0: _mp_blank_left -= 1

func reset_shell_history() -> void:
	_player_ejected.clear()
	_dealer_ejected.clear()

func announce_shell_history() -> void:
	announce("You ejected: %s. Dealer ejected: %s." % [_format_eject(_player_ejected), _format_eject(_dealer_ejected)], true, false)

func _format_eject(arr: Array) -> String:
	if arr.is_empty(): return "nothing yet"
	var disp = arr.duplicate()
	disp.reverse()  # most recent first
	return ", ".join(disp)

# === ITEM DESCRIPTIONS (Space) + DEALER ITEMS (F5) ===
# Space reads what the item you're holding (or the focused desk element) does and
# how to use it — parity with the tooltip a sighted player can read. F5 lists the
# items currently on the dealer's side of the table.
# Item descriptions, verified against the game's CODE (not old tooltips — the
# wiki/localization can lag patches; expired medicine was 40/60 before game
# update 1.2.1 and is a straight coin flip since: MedicineManager.GetFlip()
# is randf < 0.5). Keyed by every item-name spelling the game uses (SP + MP).
var _item_descriptions := {
	"handcuffs": "Handcuffs. Dealer skips the next turn.",
	"beer": "Beer. Racks the shotgun. Ejects current shell.",
	"magnifying glass": "Magnifying glass. Check the current round in the chamber.",
	"magnifier": "Magnifying glass. Check the current round in the chamber.",
	"cigarettes": "Cigarette pack. Takes the edge off. Regain one charge.",
	"cigarette pack": "Cigarette pack. Takes the edge off. Regain one charge.",
	"handsaw": "Hand saw. Shotgun deals two damage.",
	"hand saw": "Hand saw. Shotgun deals two damage.",
	"expired medicine": "Expired medicine. Fifty fifty: regain two charges, or lose one.",
	"inverter": "Inverter. Swaps the polarity of the current shell in the chamber.",
	"burner phone": "Burner phone. A mysterious voice gives you insight from the future.",
	"adrenaline": "Adrenaline. Steal an item and use it immediately.",
	"jammer": "Jammer. Skips the next turn of a chosen opponent.",
	"remote": "Turn order remote. Reverses the order of turns.",
	"turn order remote": "Turn order remote. Reverses the order of turns.",
}

func describe_item(item_name: String) -> String:
	var key = item_name.strip_edges().to_lower().replace("_", " ")
	if _item_descriptions.has(key):
		return _item_descriptions[key]
	return item_name.replace("_", " ").capitalize()

# Space handler. Returns true if it spoke something (so the key gets consumed).
func _handle_describe_key() -> bool:
	# Multiplayer (deterministic): if focus is on one of OUR inventory slots, describe
	# the item there straight from game_state — no raycast lag, never the wrong slot.
	# An empty slot says so. This is the reliable Space path for the combat grid.
	var foc := get_viewport().gui_get_focus_owner()
	if foc != null:
		var fbn := str(foc.name).to_lower()
		if ("inventory grid" in fbn) or ("local grid index" in fbn):
			var fn := _mp_focused_item_name()
			announce(describe_item(fn) if fn != "" else "Empty slot.", true, false)
			return true
	# Multiplayer (hover): the SP paths below (ItemManager / RoundManager.deskUI_grids)
	# don't exist, so describe the hovered combat item via the interaction
	# intermediary instead. This is why Space said nothing in MP.
	var mp_nm := _mp_hovered_item_name()
	if mp_nm != "":
		announce(describe_item(mp_nm), true, false)
		return true
	# Prefer the game's OWN description text for the focused / held item.
	var gd = _focused_item_game_desc()
	if gd != "":
		announce(gd, true, false)
		return true
	var im = _find_item_manager()
	# Holding an item just drawn from the briefcase — describe it (fallback text).
	if im and im.heldItemName != "":
		announce(describe_item(im.heldItemName), true, false)
		return true
	var focused = get_viewport().gui_get_focus_owner()
	if focused == null: return false
	var n = str(focused.name).to_lower()
	if "shotgun" in n:
		# Prefer the game's own shotgun description; fall back to our own text.
		var sg = _shotgun_game_desc()
		if sg != "":
			announce(sg, true, false)
		else:
			announce("Shotgun. Shooting yourself with a blank skips the dealer's turn.", true, false)
		return true
	if "briefcase" in n or "intake" in n:
		announce("Briefcase. Draw your items for this round.", true, false)
		return true
	# In combat, the focused desk slot may hold one of your items — describe it.
	var rm = _find_round_manager()
	if rm and im and rm.deskUI_grids != null:
		var gi = rm.deskUI_grids.find(focused)
		if gi != -1:
			var it = _item_in_grid(im, gi)
			if it != "":
				announce(describe_item(it), true, false)
			else:
				announce("Empty slot.", true, false)
			return true
	return false

func _item_in_grid(im, grid_index: int) -> String:
	if im.items_dynamicInteractionArray == null: return ""
	for ib in im.items_dynamicInteractionArray:
		if ib != null and is_instance_valid(ib) and ib.isPlayerSide and ib.itemGridIndex == grid_index:
			return str(ib.itemName)
	return ""

# === MULTIPLAYER ITEM RESOLUTION ===
# MP combat items aren't UI text; the focused one is an MP_InteractionBranch
# (carrying `itemName`) hanging off the interaction intermediary's currently
# hovered `intermed_activeParent`. Read it so Space can describe MP items.
func _mp_hovered_item_name() -> String:
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	if inter == null: return ""
	var parent = inter.get("intermed_activeParent")
	if parent == null: return ""
	return _mp_item_name_in(parent)

func _mp_item_name_in(n) -> String:
	if n == null: return ""
	var nm = n.get("itemName")
	if nm != null and str(nm).strip_edges() != "": return str(nm)
	for c in n.get_children():
		var r = _mp_item_name_in(c)
		if r != "": return r
	return ""

# The item name in the FOCUSED inventory slot, read from game_state by the slot
# index in the button name ("c button inventory grid 3" -> my inventory[3]).
# Deterministic — used by Space so descriptions don't depend on the laggy raycast.
# Returns "" for an empty slot or anything that isn't one of our grid buttons.
func _mp_focused_item_name() -> String:
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return ""
	var bn = str(foc.name).to_lower()
	if not (("inventory grid" in bn) or ("local grid index" in bn)): return ""
	var idx = _mp_trailing_int(bn)
	if idx < 0: return ""
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	if inter == null: return ""
	var props = inter.get("intermed_properties")
	var gs = inter.get("game_state")
	if props == null or gs == null: return ""
	var socket = props.get("socket_number")
	if socket == null: return ""
	var inv = gs.get("MAIN_inventory_by_socket")
	if inv == null or typeof(inv) != TYPE_ARRAY or int(socket) >= inv.size(): return ""
	var my = inv[int(socket)]
	if typeof(my) != TYPE_ARRAY or idx >= my.size(): return ""
	var slot = my[idx]
	if slot is Dictionary and slot.has("item_name"):
		return str(slot.get("item_name")).strip_edges()
	return ""

func _mp_trailing_int(s : String) -> int:
	var digits = ""
	for i in range(s.length() - 1, -1, -1):
		var ch = s[i]
		if ch >= "0" and ch <= "9": digits = ch + digits
		elif digits != "": break
	return int(digits) if digits != "" else -1

func _find_item_manager():
	return _find_node_by_class(get_tree().root, "ItemManager")

# F5 steps through the dealer's items one at a time (name + description) so you can
# observe each, wrapping around; the first item also says the total count.
var _dealer_item_cursor: int = -1
var _dealer_item_last: Array = []

func _announce_dealer_items() -> void:
	var im = _find_item_manager()
	var arr = im.itemArray_dealer if im else null
	if arr == null or arr.is_empty():
		_dealer_item_cursor = -1
		announce("Dealer has no items right now.", true, false)
		return
	# Restart at the first item whenever the dealer's item list changes.
	if arr != _dealer_item_last:
		_dealer_item_last = arr.duplicate()
		_dealer_item_cursor = -1
	var n = arr.size()
	_dealer_item_cursor = (_dealer_item_cursor + 1) % n
	var idx = _dealer_item_cursor
	var nm = str(arr[idx]).replace("_", " ")
	# Prefer the game's own description (from the dealer's item instance), else mod text.
	var desc = ""
	if im.itemArray_instances_dealer != null and idx < im.itemArray_instances_dealer.size():
		desc = _pickup_description_only(im.itemArray_instances_dealer[idx])
	if desc == "":
		var full = describe_item(str(arr[idx]))
		var dot = full.find(". ")
		desc = full.substr(dot + 2) if dot != -1 else full
	var prefix = ("Dealer has %d items. " % n) if idx == 0 else ""
	announce(prefix + "Item %d of %d, %s. %s" % [idx + 1, n, nm, desc], true, false)

func _pickup_description_only(item_node) -> String:
	if item_node == null or not is_instance_valid(item_node): return ""
	for c in item_node.get_children():
		if "itemDescription" in c:
			var ds = tr(str(c.itemDescription)).strip_edges()
			if ds != "": return ds
	return ""

# When the menu's own keyboard-nav code drives a grab_focus, the focused button
# auto-announces itself through here — but the vanilla ButtonClass.alias is
# mismapped on the Options sub-screen. MenuManager raises this flag across its
# grab so the wrong auto-label is muted and it can speak the correct one itself.
var suppress_menu_announce: bool = false
var _last_menu_item: String = ""
var _last_menu_time: float = 0.0
func announce_menu_item(item_name: String) -> void:
	if suppress_menu_announce: return
	# De-dup: a button whose focus/hover re-fires every frame (seen on the
	# customize-lobby screen) would otherwise spam the same label. Skip an
	# identical announce within 1 second.
	var now := Time.get_ticks_msec() / 1000.0
	if item_name == _last_menu_item and (now - _last_menu_time) < 1.0:
		return
	_last_menu_item = item_name
	_last_menu_time = now
	announce(item_name, true, false)  # menu navigation isn't worth keeping in history

func announce_menu_selection(item_name: String) -> void:
	announce("Selected: " + item_name)

# === UTILITY ===

# Toggle accessibility on/off
func toggle_enabled() -> void:
	enabled = not enabled
	if enabled:
		announce("Accessibility enabled.")
	else:
		_speak_raw("Accessibility disabled.", true)

# Repeat last announcement
var last_message: String = ""
func repeat_last() -> void:
	if last_message != "":
		announce(last_message, true, false)

# === KEYBOARD SHORTCUTS ===
# Make the autoload receive _input BEFORE the game's own nodes. Godot delivers _input
# in reverse tree order, and as an autoload we are normally FIRST in the tree (so we'd
# be served LAST and a gameplay node could consume H / R / T / A / S before us). Moving
# ourselves to the end of root's children flips that so our hotkeys always land first.
func _a11y_raise_input_priority() -> void:
	var r = get_tree().root
	if get_parent() == r:
		r.move_child(self, r.get_child_count() - 1)

# === MP COMBAT NAVIGATOR (arrows only — focus is the GAME's job) ===
# IMPORTANT: the vanilla game already grabs focus on the right button whenever a
# controller-prompt group opens AND controller mode is on (which the mod forces):
#   turn -> btn_shotgun,  shotgun target -> ..._you,  jammer -> ..._left,
#   adrenaline -> ..._first,  item grab -> btn_briefcase_intake.
# So we do NOT auto-focus ourselves (a previous _process version fought the game and
# broke jammer/adrenaline/remote by yanking focus back to the shotgun). We only add
# arrow-key movement, SCOPED to the focused button's own group, so arrows never leak
# from one prompt group into another. Enter falls through to the game (ui_accept).

# F12 diagnostic still wants the whole-scene list.
func _mp_combat_buttons() -> Array:
	var root = get_node_or_null("/root/mp_main")
	if root == null: return []
	var out = []
	_collect_mp_combat_buttons(root, out)
	return out

func _collect_mp_combat_buttons(node, out) -> void:
	if node is MP_ButtonClassMain and node.is_emulating_mouse_in_main:
		var btn = node.get_parent()
		if btn != null and btn is Control and btn.is_visible_in_tree() and btn.focus_mode != Control.FOCUS_NONE:
			if not out.has(btn): out.append(btn)
	for c in node.get_children():
		_collect_mp_combat_buttons(c, out)

# The buttons of ONE prompt group = the focused button's siblings that are also
# emulating-combat buttons (every group lives directly under .../controller prompts/
# <group>/, with each option a Button child of that group node).
func _mp_combat_group_buttons(focused) -> Array:
	var out = []
	if focused == null: return out
	var group = focused.get_parent()
	if group == null: return out
	# Keep the SHOTGUN separate from the inventory grid: when arrowing your items the
	# shotgun is skipped (use B to jump to it), and when on the shotgun the grid is
	# skipped. Other groups (adrenaline / jammer / target) are unaffected.
	var fname = str(focused.name).to_lower()
	var on_grid = "inventory grid" in fname
	var on_shotgun = ("shotgun" in fname) and not ("target" in fname)
	for child in group.get_children():
		if child is Control and child.is_visible_in_tree() and child.focus_mode != Control.FOCUS_NONE:
			var cname = str(child.name).to_lower()
			var child_is_shotgun = ("shotgun" in cname) and not ("target" in cname)
			var child_is_grid = "inventory grid" in cname
			if on_grid and child_is_shotgun: continue
			if on_shotgun and child_is_grid: continue
			for gc in child.get_children():
				if gc is MP_ButtonClassMain and gc.is_emulating_mouse_in_main:
					out.append(child)
					break
	return out

func _mp_combat_arrow(kc) -> bool:
	# Combat navigation is for the MATCH (mp_main) ONLY. In the lobby the customize
	# buttons are also "emulating-mouse" buttons, so without this guard Up/Down/Left/
	# Right got hijacked here and yanked focus around the settings menu.
	if get_node_or_null("/root/mp_lobby") != null: return false
	var cur = get_viewport().gui_get_focus_owner()
	if cur == null: return false
	var list = _mp_combat_group_buttons(cur)
	var idx = list.find(cur)
	if idx == -1: return false   # focus isn't on a combat-group button -> let the game handle it
	var dir = 1 if (kc == KEY_RIGHT or kc == KEY_DOWN) else -1
	var ni = clampi(idx + dir, 0, list.size() - 1)   # no wrap: stop at the ends
	if ni != idx and list[ni] != null and is_instance_valid(list[ni]):
		list[ni].grab_focus()   # fires the button's own (item-resolved) announce
	return true   # consume the arrow (we own in-group combat nav)

# Single-player combat arrows: own the desk grid so arrows cycle ONLY your item slots.
# The shotgun (deskUI_shotgun) is NOT in deskUI_grids, so it's reached with B, never by
# arrowing the grid — mirroring the MP grid/shotgun split. No wrap; stop at the ends.
func _sp_combat_arrow(kc) -> bool:
	# Multiplayer has its own combat handler and no SP RoundManager. Skipping here avoids
	# walking the whole tree (via _find_round_manager) on every arrow — which, during the
	# lobby->game scene change with arrows spammed, could touch nodes mid-free and crash.
	if get_node_or_null("/root/mp_main") != null or get_node_or_null("/root/mp_lobby") != null:
		return false
	var rm = _find_round_manager()
	if rm == null or rm.get("deskUI_grids") == null: return false
	var grids = rm.deskUI_grids
	if grids == null or grids.size() == 0: return false
	var cur = get_viewport().gui_get_focus_owner()
	if cur == null: return false
	var idx = grids.find(cur)
	if idx == -1: return false   # not on a grid slot (shotgun/briefcase) -> let the game handle it
	var dir = 1 if (kc == KEY_RIGHT or kc == KEY_DOWN) else -1
	var ni = clampi(idx + dir, 0, grids.size() - 1)
	if ni != idx and grids[ni] != null and is_instance_valid(grids[ni]):
		grids[ni].grab_focus()
	return true   # consume the arrow (the grid is ours; the shotgun is reached with B)

# F12: dump the live MP combat layout to the log so we can refine the navigator.
func _mp_combat_dump() -> void:
	var lines = ["=== MP COMBAT DUMP ==="]
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	lines.append("intermediary: " + ("yes" if inter != null else "NO"))
	if inter != null:
		var props = inter.get("intermed_properties")
		if props != null:
			lines.append("local socket: " + str(props.get("socket_number")) + "  can_interact: " + str(props.get("major_permission_enabled")))
		var gs = inter.get("game_state")
		if gs != null and props != null:
			var socket = props.get("socket_number")
			var inv = gs.get("MAIN_inventory_by_socket")
			if socket != null and inv != null and typeof(inv) == TYPE_ARRAY and int(socket) < inv.size():
				var names = []
				for slot in inv[int(socket)]:
					if slot is Dictionary and slot.has("item_name"): names.append(str(slot.get("item_name")))
				lines.append("my inventory: " + str(names))
		var ap = inter.get("intermed_activeParent")
		lines.append("hover active parent: " + (str(ap.name) if ap != null else "null"))
	var foc = get_viewport().gui_get_focus_owner()
	lines.append("focus owner: " + (str(foc.get_path()) if foc != null else "null"))
	# UNFILTERED introspection: my prior filter matched 0, so dump the real tree.
	# Every MP_ButtonClassMain (no filter) + every node whose name hints "interactable".
	var root = get_node_or_null("/root/mp_main")
	var all_bcm = []
	var named = []
	if root != null:
		_dump_walk(root, all_bcm, named)
	lines.append("--- MP_ButtonClassMain nodes (%d) ---" % all_bcm.size())
	for n in all_bcm:
		var p = n.get_parent()
		var pinfo = "no-parent"
		if p != null:
			var isctrl = p is Control
			var vis = (str(p.is_visible_in_tree()) if isctrl else "n/a")
			var fm = (str(p.focus_mode) if isctrl else "n/a")
			pinfo = p.get_class() + " '" + str(p.name) + "' ctrl=" + str(isctrl) + " vis=" + vis + " focus_mode=" + fm
		lines.append("  " + str(n.get_path()) + " emu=" + str(n.get("is_emulating_mouse_in_main")) + " | parent: " + pinfo)
	lines.append("--- name-matched shotgun/slot/grid/desk/button/item (%d, cap 60) ---" % named.size())
	for n in named:
		lines.append("  [" + n.get_class() + "] " + str(n.get_path()))
	var dump = "\n".join(lines)
	print(dump)
	_write_log(dump)
	announce("Combat dump: %d button-class, %d named nodes. Saved to log." % [all_bcm.size(), named.size()], true, false)

# Unfiltered tree walk for the F12 diagnostic.
func _dump_walk(node, all_bcm, named) -> void:
	if node is MP_ButtonClassMain:
		all_bcm.append(node)
	if named.size() < 60:
		var nm = str(node.name).to_lower()
		if "shotgun" in nm or "slot" in nm or "grid" in nm or "desk" in nm or "button" in nm or "item" in nm:
			named.append(node)
	for c in node.get_children():
		_dump_walk(c, all_bcm, named)

# === F7: FULL GAME-TREE DUMP ===
# Walks the WHOLE live scene tree from /root and writes it to its own file
# (user://game_tree_dump.txt, same folder as accessibility_log.txt). For every node it
# records class, name, path, visibility, whether it's focusable, and any on-screen text
# — plus a distilled list of every focusable / text-bearing element and a class
# histogram. Press F7 on each screen (main menu, settings, shop, game over, ...) and
# send the file so the rest of the game can be made accessible. Overwrites each press,
# so it always holds the latest screen.
var _dump_count := 0
var _dump_interactive := []

func _full_game_dump() -> void:
	var lines = ["=== FULL GAME TREE DUMP ==="]
	lines.append("time: " + Time.get_datetime_string_from_system())
	var cur_scene = get_tree().current_scene
	lines.append("current scene: " + ((str(cur_scene.name) + " [" + cur_scene.get_class() + "]") if cur_scene != null else "null"))
	var foc = get_viewport().gui_get_focus_owner()
	lines.append("focus owner: " + (str(foc.get_path()) if foc != null else "null"))
	lines.append("")
	_dump_count = 0
	_dump_interactive = []
	var classes = {}
	lines.append("--- TREE ---")
	_tree_dump_walk(get_tree().root, 0, lines, classes)
	lines.append("")
	lines.append("--- INTERACTIVE / TEXT (%d) ---" % _dump_interactive.size())
	for s in _dump_interactive:
		lines.append("  " + s)
	lines.append("")
	lines.append("--- CLASS COUNTS ---")
	var keys = classes.keys()
	keys.sort()
	for k in keys:
		lines.append("  %s: %d" % [k, int(classes[k])])
	lines.append("")
	lines.append("=== END (%d nodes total) ===" % _dump_count)
	var dump = "\n".join(lines)
	_write_dump_file(dump)
	print(dump)
	announce("Game tree dumped: %d nodes, %d interactive. Saved to game_tree_dump dot txt." % [_dump_count, _dump_interactive.size()], true, false)

func _tree_dump_walk(node, depth, lines, classes) -> void:
	if node == null: return
	_dump_count += 1
	var cls = node.get_class()
	classes[cls] = int(classes.get(cls, 0)) + 1
	var indent = ""
	for i in range(depth): indent += "  "
	var line = indent + cls + " '" + str(node.name) + "'"
	var vis_ok = true
	if node is CanvasItem:
		vis_ok = node.is_visible_in_tree()
		line += " vis=" + ("1" if vis_ok else "0")
	var focusable = false
	if node is Control and node.focus_mode != Control.FOCUS_NONE:
		focusable = true
		line += " FOCUSABLE(fm=" + str(node.focus_mode) + ")"
	var txt = ""
	var tv = node.get("text")
	if tv != null and str(tv).strip_edges() != "":
		txt = str(tv).strip_edges()
		line += " text=\"" + txt + "\""
	var scr = node.get_script()
	if scr != null and scr.resource_path != "":
		line += " script=" + scr.resource_path.get_file()
	if _dump_count <= 6000:
		lines.append(line)
	elif _dump_count == 6001:
		lines.append("  ... (tree truncated at 6000 nodes) ...")
	# Distilled list: anything a player can land on or read.
	if (focusable or (txt != "" and vis_ok)) and _dump_interactive.size() < 1000:
		var tag = ("[FOCUS]" if focusable else "") + ("[TEXT]" if txt != "" else "")
		var extra = (" \"" + txt + "\"") if txt != "" else ""
		_dump_interactive.append(tag + " " + cls + extra + "  @ " + str(node.get_path()))
	for c in node.get_children():
		_tree_dump_walk(c, depth + 1, lines, classes)

func _write_dump_file(text: String) -> void:
	var path = log_file_path.get_base_dir() + "/game_tree_dump.txt"
	var f = FileAccess.open(path, FileAccess.WRITE)
	if f:
		f.store_string(text)
		f.close()
		_write_log("Full game tree dump written to " + path)
	else:
		_write_log(text)   # fall back to the main log if the dedicated file won't open

# === END-OF-RUN RECAP (single-player) ===
# The win / end-of-run recap is a 2D overlay (Camera/dialogue UI/ending ui) with stat
# rows and a "PRESS ANY KEY" prompt and NO focusable buttons, so a screen-reader user is
# left at a silent dead-end. A narrow, throttled watcher reads the stats + prompt ONCE
# when the recap appears (after a short settle so the values finish animating in) and
# re-arms when it disappears. It no-ops outside SP (the path is null in MP / menus) and
# is the only per-frame work the mod does — it only reads visibility + label text.
const _END_UI_PATH := "/root/main/Camera/dialogue UI/ending ui"
var _end_recap_announced := false
var _end_recap_visible_since := -1.0
var _end_watch_accum := 0.0

func _process(delta: float) -> void:
	if not enabled:
		return
	_end_watch_accum += delta
	if _end_watch_accum < 0.25:
		return
	_end_watch_accum = 0.0
	_watch_end_recap()

func _watch_end_recap() -> void:
	var ui = get_node_or_null(_END_UI_PATH)
	if ui == null or not ui.is_visible_in_tree():
		_end_recap_announced = false       # re-arm for the next run
		_end_recap_visible_since = -1.0
		return
	if _end_recap_announced:
		return
	var now = Time.get_ticks_msec() / 1000.0
	if _end_recap_visible_since < 0.0:
		_end_recap_visible_since = now     # just appeared; let the stats animate in
		return
	if now - _end_recap_visible_since < 1.5:
		return
	var recap = _read_end_recap(ui)
	if recap == "":
		return                              # up, but no stat values yet -> retry next tick
	_end_recap_announced = true
	announce(recap + ". Press any key to continue.", true, false)

# Read the recap row by row: each direct-child Label is a category whose value lives in
# a descendant Label named "stat". The heading (e.g. "congratulations") has no value.
# Only returns text once at least one value is present, so it won't fire mid-game on an
# empty overlay.
func _read_end_recap(ui) -> String:
	var parts = []
	var has_value = false
	for row in ui.get_children():
		if not (row is Label):
			continue
		var cat = str(row.text).strip_edges()
		if cat == "":
			cat = str(row.name).strip_edges().capitalize()
		var sv = row.get_node_or_null("stat")
		var val = (str(sv.text).strip_edges() if (sv != null and sv is Label) else "")
		if val != "":
			parts.append(cat + ": " + val)
			has_value = true
		else:
			parts.append(cat)
	if not has_value:
		return ""
	return ".  ".join(parts)

# === MP LOBBY: KICK PLAYER MENU (host only) ===
# The game has one generic "Kick" button per non-host slot, so by ear you can't tell who
# each kicks — pressing it just removes whoever. Ctrl+Alt+K (host, in lobby) opens a modal
# picker: Up/Down choose a player by name, Home/End jump to the ends, Enter kicks them,
# F2 repeats the current entry, Backspace or Escape cancels. It drives the lobby manager's
# own KickPlayerInLobby(steam_id), so the kick goes through normally.
#
# Keys behave exactly as they do in the invite picker below — the two are the mod's only
# modal lists, and having them disagree about what a keypress does is its own accessibility
# problem. Entries are read as "<name>, <N> of <M>": kicking is irreversible and hits a real
# person, so knowing where you are in the list before pressing Enter matters here most.
var _kick_active := false
var _kick_members := []   # [{name, id}] of everyone except the host (slot 0)
var _kick_index := 0

func _kick_lobby_manager():
	return get_node_or_null("/root/mp_lobby/standalone managers/lobby manager")

func _kick_entry_text(i: int) -> String:
	if i < 0 or i >= _kick_members.size(): return ""
	return "%s, %d of %d" % [str(_kick_members[i]["name"]), i + 1, _kick_members.size()]

func _kick_say_current() -> void:
	announce(_kick_entry_text(_kick_index), true, false)

# No wrap, matching every other list in the mod; the spoken "N of M" is what tells you
# you've reached an end.
func _kick_move_to(idx: int) -> void:
	if _kick_members.is_empty(): return
	_kick_index = clampi(idx, 0, _kick_members.size() - 1)
	_kick_say_current()

func _kick_open() -> void:
	var gs = get_node_or_null("/root/GlobalSteam")
	var lm = _kick_lobby_manager()
	if gs == null or lm == null:
		announce("Kick is only available in a multiplayer lobby.", true, false)
		return
	if int(gs.get("STEAM_ID")) != int(gs.get("HOST_ID")):
		announce("Only the host can kick players.", true, false)
		return
	var members = gs.get("LOBBY_MEMBERS")
	_kick_members = []
	if members != null:
		for i in range(members.size()):
			if i == 0: continue   # slot 0 is the host (you)
			var m = members[i]
			_kick_members.append({"name": str(m["steam_name"]), "id": int(m["steam_id"])})
	if _kick_members.is_empty():
		announce("No other players to kick.", true, false)
		return
	_kick_active = true
	_kick_index = 0
	announce("Kick which player? %s. Up and down to choose, Enter to kick, F2 to repeat, Backspace to cancel." % _kick_entry_text(0), true, false)

# Modal handler while the kick menu is open. Returns true if it handled the key.
func _kick_nav(kc) -> bool:
	if not _kick_active:
		return false
	if kc == KEY_DOWN:
		_kick_move_to(_kick_index + 1)
		return true
	if kc == KEY_UP:
		_kick_move_to(_kick_index - 1)
		return true
	if kc == KEY_HOME:
		_kick_move_to(0)
		return true
	if kc == KEY_END:
		_kick_move_to(_kick_members.size() - 1)
		return true
	if kc == KEY_F2:
		# Repeat the current entry. This used to fall into "anything else cancels", so
		# the one key you'd reach for after mishearing a name closed the menu instead.
		_kick_say_current()
		return true
	if kc == KEY_F3:
		# Speech toggle has to keep working inside a modal, or you can't silence the mod
		# without first destroying whatever you had open.
		toggle_enabled()
		return true
	if kc == KEY_ENTER or kc == KEY_KP_ENTER:
		var t = _kick_members[clampi(_kick_index, 0, _kick_members.size() - 1)]
		var lm = _kick_lobby_manager()
		_kick_active = false
		if lm != null and lm.has_method("KickPlayerInLobby"):
			lm.KickPlayerInLobby(int(t["id"]))
			announce("Kicking " + str(t["name"]) + ".", true, false)
		else:
			announce("Could not kick.", true, false)
		return true
	if kc == KEY_BACKSPACE or kc == KEY_ESCAPE:
		_kick_active = false
		announce("Kick cancelled.", true, false)
		return true
	# Anything else is swallowed and IGNORED — deliberately not treated as cancel, same
	# as the invite picker. The menu is modal, so eating the key also keeps the lobby
	# underneath from reacting to it.
	return true

# === ACCESSIBLE INVITE PICKER ===
# Steam's own invite overlay can't be read by a screen reader, so "Invite friends" opens
# this speech-driven picker instead: it lists your ONLINE Steam friends, Up/Down choose,
# Home/End jump to the ends, Enter sends the lobby invite, F2 repeats the current entry,
# Backspace or Escape cancels.
#
# Every entry is spoken as "<name>, <what they're doing>, <N> of <M>" so you always know
# where you are in the list and who is actually reachable — a bare name told you neither.
# Friends already in Buckshot Roulette sort first, since they're the ones who can accept
# straight away.
var _invite_active := false
var _invite_friends := []   # [{name, id, status, in_game, in_this_game}]
var _invite_index := 0

# Steam persona states -> plain words. 0 (offline) is filtered out before this is used.
const _INVITE_PERSONA := {
	1: "online", 2: "busy", 3: "away", 4: "snoozing",
	5: "looking to trade", 6: "looking to play",
}

# Lower sorts earlier: friends in this game, then friends in some other game, then the rest.
func _invite_rank(f) -> int:
	if f.get("in_this_game", false): return 0
	if f.get("in_game", false): return 1
	return 2

func _invite_sort(a, b) -> bool:
	var ra := _invite_rank(a)
	var rb := _invite_rank(b)
	if ra != rb: return ra < rb
	# Tie-break by name so the order is stable between opens — the list shouldn't
	# reshuffle under someone who's learned its shape.
	return str(a["name"]).nocasecmp_to(str(b["name"])) < 0

# "Kai, in Buckshot Roulette, 2 of 7" — name, then the single most useful fact about
# whether they can actually join, then position.
func _invite_entry_text(i: int) -> String:
	if i < 0 or i >= _invite_friends.size(): return ""
	var f = _invite_friends[i]
	var parts := [str(f["name"])]
	if f.get("in_this_game", false): parts.append("in Buckshot Roulette")
	elif f.get("in_game", false): parts.append("in another game")
	elif str(f.get("status", "")) != "": parts.append(str(f["status"]))
	parts.append("%d of %d" % [i + 1, _invite_friends.size()])
	return ", ".join(parts)

func _invite_say_current() -> void:
	announce(_invite_entry_text(_invite_index), true, false)

# Move the selection without wrapping (the mod's list convention everywhere else).
# The spoken "N of M" is what tells you you've hit an end, so there's no separate beep.
func _invite_move_to(idx: int) -> void:
	var n := _invite_friends.size()
	if n == 0: return
	_invite_index = clampi(idx, 0, n - 1)
	_invite_say_current()

func _invite_open() -> void:
	var gs = get_node_or_null("/root/GlobalSteam")
	if gs == null or int(gs.get("LOBBY_ID")) == 0:
		announce("Invites are only available inside a multiplayer lobby.", true, false)
		return
	_invite_friends = []
	var flag := 0x04   # FRIEND_FLAG_IMMEDIATE
	var count : int = Steam.getFriendCount(flag)
	# Our own app id, to tell "already in Buckshot Roulette" from "in some other game".
	# Guarded because every Steam call here is best-effort: if any of it is unavailable
	# the picker must still list names rather than fail.
	var my_app := 0
	if Steam.has_method("getAppID"):
		my_app = int(Steam.getAppID())
	for i in range(count):
		var fid : int = Steam.getFriendByIndex(i, flag)
		var state := int(Steam.getFriendPersonaState(fid))
		if state == 0: continue   # 0 = offline, skip
		var in_game := false
		var in_this_game := false
		if Steam.has_method("getFriendGamePlayed"):
			var played = Steam.getFriendGamePlayed(fid)
			if played is Dictionary and not played.is_empty():
				var gid := int(played.get("id", 0))
				if gid != 0:
					in_game = true
					in_this_game = (my_app != 0 and gid == my_app)
		_invite_friends.append({
			"name": str(Steam.getFriendPersonaName(fid)),
			"id": int(fid),
			"status": str(_INVITE_PERSONA.get(state, "online")),
			"in_game": in_game,
			"in_this_game": in_this_game,
		})
	if _invite_friends.is_empty():
		announce("No online friends to invite. To invite anyone, choose Copy lobby ID and send them the code to join with.", true, false)
		return
	_invite_friends.sort_custom(_invite_sort)
	_invite_active = true
	_invite_index = 0
	# Lead with how many are already in the game, since those are the ones likely to accept.
	var ready_now := 0
	for f in _invite_friends:
		if f["in_this_game"]: ready_now += 1
	var header := "Invite which friend? %d online" % _invite_friends.size()
	if ready_now > 0:
		header += ", %d already in Buckshot Roulette" % ready_now
	announce("%s. %s. Up and down to choose, Enter to invite, F2 to repeat, Backspace to cancel." % [header, _invite_entry_text(0)], true, false)

# Modal handler while the invite picker is open. Returns true if it handled the key.
func _invite_nav(kc) -> bool:
	if not _invite_active:
		return false
	if kc == KEY_DOWN:
		_invite_move_to(_invite_index + 1)
		return true
	if kc == KEY_UP:
		_invite_move_to(_invite_index - 1)
		return true
	if kc == KEY_HOME:
		_invite_move_to(0)
		return true
	if kc == KEY_END:
		_invite_move_to(_invite_friends.size() - 1)
		return true
	if kc == KEY_F2:
		# Repeat the current entry. This used to fall into "anything else cancels",
		# so the one key you'd reach for after mishearing a name threw the whole
		# invite away instead of re-reading it.
		_invite_say_current()
		return true
	if kc == KEY_F3:
		# Speech toggle has to keep working inside a modal, or you can't silence the
		# mod without first destroying whatever you had open.
		toggle_enabled()
		return true
	if kc == KEY_ENTER or kc == KEY_KP_ENTER:
		var t = _invite_friends[clampi(_invite_index, 0, _invite_friends.size() - 1)]
		_invite_active = false
		var gs = get_node_or_null("/root/GlobalSteam")
		if gs != null and int(gs.get("LOBBY_ID")) != 0:
			Steam.inviteUserToLobby(int(gs.get("LOBBY_ID")), int(t["id"]))
			# Say what happens next — a Steam invite is a request, not a join, and
			# silence here reads as "did that work?".
			announce("Invited " + str(t["name"]) + ". They'll get a Steam invite to join.", true, false)
		else:
			announce("Could not invite; you are not in a lobby.", true, false)
		return true
	if kc == KEY_BACKSPACE or kc == KEY_ESCAPE:
		_invite_active = false
		announce("Invite cancelled.", true, false)
		return true
	# Anything else is swallowed and IGNORED — deliberately not treated as cancel.
	# Cancel-on-any-key meant a stray keypress (or F1/F2/F3 reflex) silently binned
	# the invite with no way to tell what happened. The picker is modal, so eating
	# the key keeps the lobby underneath from reacting to it either.
	return true

# === MP LOBBY: CUSTOMIZE MATCH SETTINGS (v2 — state-driven slider) ===
# Why v2 — the old system failed four ways (confirmed against the live F7 dump):
#  (1) Key-repeat ECHO events returned unhandled, so the ENGINE's native focus nav
#      wandered the ~60-button grid during held keys, announcing whatever it hit —
#      the "up arrow moves the slider on its own" / "1, 2, 1" bug.
#  (2) Left/Right's last-resort path piped a button's bare alias, so on the save /
#      cancel / REVERT stops an arrow key ACTIVATED the action (revert wiped all
#      settings). Arrows must never fire buttons.
#  (3) Up/Down walked raw tree order: 27 nameless item stops first ("item per
#      player, 2" — which item?), shell sequences dead last. Practically unreachable.
#  (4) Values were read from on-screen labels, which lie: starting health draws its
#      value as charge SPRITES (text never holds a number) and -1 means "random".
# v2 reads mc.active_customization_dictionary / mc.editing_current_round directly
# (the exact state the game's own Pipe() mutates), walks a CURATED list, and only
# ever adjusts via the game's own Pipe aliases.

const _CZ_ROOT := "/root/mp_lobby/ui/ui parent main/ui parent_match customization"

# The game's item ids, from MP_MatchCustomization.default_customization_dictionary.
const _CZ_ITEM_NAMES := {1: "Handsaw", 2: "Magnifying glass", 3: "Jammer",
	4: "Cigarettes", 5: "Beer", 6: "Burner phone", 8: "Adrenaline", 9: "Inverter",
	10: "Remote"}
const _CZ_ITEM_ORDER := [1, 2, 3, 4, 5, 6, 8, 9, 10]

# Left/Right may ONLY adjust these setting bases. Anything else (save / cancel /
# revert) is a button: arrows announce it, Enter fires it.
const _CZ_ADJUSTABLE := ["skip intro", "number of rounds", "editing round",
	"starting health", "item per player", "item max on table", "is ingame",
	"number of blanks", "number of lives", "number of items"]

const _CZ_GROUPS := ["General", "Items", "Shell sequences", "Buttons"]

func _mp_customize_open() -> bool:
	var cust = get_node_or_null(_CZ_ROOT)
	return cust != null and cust is Control and cust.is_visible_in_tree()

# Branch alias -> setting base ("number of blanks plus" -> "number of blanks").
func _cz_base(alias) -> String:
	var b := str(alias).to_lower().replace(" plus", "").replace(" minus", "").replace(" random", "").strip_edges()
	# The sequences' bare "?" button pipes "shell sequence random"; treat it as part
	# of that sequence's blanks/lives stop.
	if b == "shell sequence": b = "number of blanks"
	return b

# The MP_MatchCustomization_Branch under a customize button (via its button class).
func _cz_branch_of(btn):
	var bc = _mp_button_class(btn)
	if bc == null: return null
	for c in bc.get_children():
		if c is MP_MatchCustomization_Branch: return c
	return null

# The button's own MP_MatchCustomization (single instance in the lobby scene).
func _cz_mc(btn):
	var bc = _mp_button_class(btn)
	var mc = bc.get("match_customization") if bc != null else null
	if mc == null: mc = _find_node_by_class(get_tree().root, "MP_MatchCustomization")
	return mc

# Every visible (button, branch) pair on the customize screen.
func _cz_pairs() -> Array:
	var root = get_node_or_null(_CZ_ROOT)
	var out := []
	if root != null: _cz_collect(root, out)
	return out

func _cz_collect(node, out) -> void:
	if node is Button and node.is_visible_in_tree() and node.focus_mode != Control.FOCUS_NONE:
		var br = _cz_branch_of(node)
		if br != null: out.append({"btn": node, "branch": br})
	for c in node.get_children():
		_cz_collect(c, out)

# CURATED stop list, ordered the way you'd read the screen aloud: general settings,
# then each item BY NAME, then shell sequences 1-4, then the action buttons. One
# stop per SETTING — a +/- pair (and its "random" twin) collapses into one stop.
# Stop = {btn, branch, base, item, seq, group}.
func _cz_stops() -> Array:
	var by_key := {}
	for p in _cz_pairs():
		var alias := str(p.branch.get("alias")).to_lower().strip_edges()
		var base := _cz_base(alias)
		if base == "": continue
		var key := base + "|" + str(p.branch.get("assigned_item_id")) + "|" + str(p.branch.get("assigned_sequence_index"))
		# Prefer the "plus" half of a pair so Enter-as-increase presses the right one.
		if not by_key.has(key) or alias.ends_with(" plus"):
			by_key[key] = p
	var stops := []
	var used := {}
	for base in ["skip intro", "number of rounds", "editing round", "starting health"]:
		_cz_push(stops, by_key, used, base, -1, -1, 0)
	for id in _CZ_ITEM_ORDER:
		for base in ["item per player", "item max on table", "is ingame"]:
			_cz_push(stops, by_key, used, base, id, -1, 1)
	for seq in [0, 1, 2, 3]:
		for base in ["number of blanks", "number of lives", "number of items"]:
			_cz_push(stops, by_key, used, base, -1, seq, 2)
	# Anything adjustable we didn't anticipate (future game update): keep it reachable.
	for key in by_key:
		if not used.has(key):
			var b = str(key).split("|")[0]
			if b in _CZ_ADJUSTABLE:
				_cz_push(stops, by_key, used, b, -1, -1, 1)
	for base in ["revert to default", "cancel changes", "save changes and return"]:
		_cz_push(stops, by_key, used, base, -1, -1, 3)
	return stops

func _cz_push(stops, by_key, used, base, item, seq, group) -> void:
	for key in by_key:
		if used.has(key): continue
		var parts = str(key).split("|")
		if parts[0] != base: continue
		if item != -1 and int(parts[1]) != item: continue
		if seq != -1 and int(parts[2]) != seq: continue
		used[key] = true
		var p = by_key[key]
		stops.append({"btn": p.btn, "branch": p.branch, "base": base,
			"item": int(parts[1]), "seq": int(parts[2]), "group": group})
		return

# The stop the FOCUSED button belongs to (matching by setting, not exact button, so
# focus sitting on a pair's minus half or a "?" twin still counts as that setting).
func _cz_find_focused(stops) -> int:
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return -1
	var br = _cz_branch_of(foc)
	if br == null: return -1
	var base := _cz_base(br.get("alias"))
	for i in range(stops.size()):
		var s = stops[i]
		if s.base == base and s.item == int(br.get("assigned_item_id")) \
				and s.seq == int(br.get("assigned_sequence_index")):
			return i
	return -1

# A stop record built straight from whatever button is focused (for announcements).
func _cz_stop_of(btn):
	var br = _cz_branch_of(btn)
	if br == null: return null
	return {"btn": btn, "branch": br, "base": _cz_base(br.get("alias")),
		"item": int(br.get("assigned_item_id")), "seq": int(br.get("assigned_sequence_index")),
		"group": 0}

# ── The one true value reader: the game's own customization dictionary. ─────────
# -1 anywhere in the dict means "random", which no on-screen label can express.
func _cz_value_text(stop) -> String:
	var mc = _cz_mc(stop.btn)
	if mc == null: return ""
	var d = mc.get("active_customization_dictionary")
	if not (d is Dictionary) or d.is_empty(): return ""
	var er := int(mc.get("editing_current_round"))
	var base: String = stop.base
	if base == "skip intro":
		return "Skip intro, " + ("on" if bool(d.get("skipping_intro", false)) else "off") + ". Space or left and right to toggle"
	if base == "number of rounds":
		return "Number of rounds, " + str(int(d.get("number_of_rounds", 3)))
	if base == "editing round":
		return "Editing round, " + str(er + 1) + " of 3"
	if base == "starting health":
		var r = _cz_round_dict(d, er)
		if r == null: return "Starting health, unknown"
		var sh := int(r.get("starting_health", -1))
		return "Starting health, " + ("random" if sh == -1 else str(sh))
	if base == "item per player" or base == "item max on table" or base == "is ingame":
		var r2 = _cz_round_dict(d, er)
		if r2 == null: return ""
		for ip in r2.get("item_properties", []):
			if int(ip.get("item_id", -1)) == stop.item:
				var nm: String = _CZ_ITEM_NAMES.get(stop.item, "Item " + str(stop.item))
				if base == "item per player":
					return nm + ", max per player, " + str(int(ip.get("max_per_player", 0)))
				if base == "item max on table":
					return nm + ", max on table, " + str(int(ip.get("max_on_table", 0)))
				return nm + ", " + ("in the game" if bool(ip.get("is_ingame", true)) else "removed") + ". Left and right to toggle"
		return ""
	if base == "number of blanks" or base == "number of lives" or base == "number of items":
		var r3 = _cz_round_dict(d, er)
		if r3 == null: return ""
		for sl in r3.get("shell_load_properties", []):
			if int(sl.get("sequence_index", -1)) == stop.seq:
				var sq := "Sequence " + str(stop.seq + 1) + ", "
				if base == "number of items":
					var ni := int(sl.get("number_of_items", -1))
					return sq + "items, " + ("random" if ni == -1 else str(ni))
				# Blanks and lives share a 10-shell cap and reset together: read both.
				var nb := int(sl.get("number_of_blanks", -1))
				var nl := int(sl.get("number_of_lives", -1))
				var bs := "random" if nb == -1 else str(nb)
				var ls := "random" if nl == -1 else str(nl)
				if base == "number of blanks":
					return sq + "blanks, " + bs + ". Lives, " + ls
				return sq + "lives, " + ls + ". Blanks, " + bs
		return ""
	if base == "revert to default": return "Revert to default button. Press Enter"
	if base == "cancel changes": return "Cancel changes button. Press Enter"
	if base == "save changes and return": return "Save changes and return button. Press Enter"
	return ""

func _cz_round_dict(d, er):
	for r in d.get("round_property_array", []):
		if r is Dictionary and int(r.get("round_index", -99)) == er: return r
	return null

# ── Navigation: Up/Down one setting, PageUp/Down one group, Home/End the ends. ──
func _mp_customize_nav(kc) -> bool:
	if not _mp_customize_open(): return false
	if kc != KEY_UP and kc != KEY_DOWN and kc != KEY_HOME and kc != KEY_END \
			and kc != KEY_PAGEUP and kc != KEY_PAGEDOWN:
		return false
	var stops = _cz_stops()
	if stops.is_empty(): return false
	var idx = _cz_find_focused(stops)
	var ni := 0
	if idx == -1:
		ni = 0
	elif kc == KEY_HOME:
		ni = 0
	elif kc == KEY_END:
		ni = stops.size() - 1
	elif kc == KEY_PAGEUP or kc == KEY_PAGEDOWN:
		ni = _cz_group_jump(stops, idx, 1 if kc == KEY_PAGEDOWN else -1)
	else:
		ni = clampi(idx + (1 if kc == KEY_DOWN else -1), 0, stops.size() - 1)
	var say_group: bool = (idx == -1) or (stops[ni].group != stops[idx].group)
	_cz_focus(stops[ni], say_group)
	return true

# PageDown -> first stop of the next group; PageUp -> first stop of this group, or
# of the previous group when already at a group's first stop.
func _cz_group_jump(stops, idx, dir) -> int:
	var g = stops[idx].group
	if dir > 0:
		for i in range(idx + 1, stops.size()):
			if stops[i].group != g: return i
		return stops.size() - 1
	var first: int = idx
	while first > 0 and stops[first - 1].group == g:
		first -= 1
	if first < idx: return first
	if first == 0: return 0
	var pg = stops[first - 1].group
	var j: int = first - 1
	while j > 0 and stops[j - 1].group == pg:
		j -= 1
	return j

# Focus a stop and speak its name + value ONCE (the button's own hover announce is
# suppressed for the frame so nothing is said twice).
func _cz_focus(stop, say_group: bool) -> void:
	if stop == null or not is_instance_valid(stop.btn): return
	suppress_menu_announce = true
	stop.btn.grab_focus()
	var txt := _cz_value_text(stop)
	if txt == "": txt = str(stop.btn.name).replace("button_", "").replace("_", " ")
	if say_group: txt = str(_CZ_GROUPS[stop.group]) + ". " + txt
	announce(txt, true, false)
	_reset_suppress_next_frame()

func _reset_suppress_next_frame() -> void:
	await get_tree().process_frame
	suppress_menu_announce = false

# Speak the focused setting's value one frame after a change (after Pipe mutates
# the dict) — read back from the DICT, so what you hear is what the game will use.
func _cz_announce_after(btn) -> void:
	await get_tree().process_frame
	var foc = get_viewport().gui_get_focus_owner()
	var s = _cz_stop_of(foc if foc != null else btn)
	if s != null:
		var txt := _cz_value_text(s)
		if txt != "": announce(txt, true, false)

# ── Left/Right: the slider. Only ever adjusts whitelisted settings, and only via
# the game's own Pipe aliases (plus/minus branches, right-click alias, or toggle).
func _mp_customize_slider(increase: bool) -> bool:
	if not _mp_customize_open(): return false
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var br = _cz_branch_of(foc)
	if br == null: return false
	var base := _cz_base(br.get("alias"))
	var mc = _cz_mc(foc)
	if mc == null or not mc.has_method("Pipe"): return false
	# Buttons are NOT sliders: never fire save/cancel/revert from an arrow key.
	if not (base in _CZ_ADJUSTABLE):
		announce("Button. Press Enter to activate.", true, false)
		return true
	# Toggles: either arrow flips them.
	if base == "skip intro" or base == "is ingame":
		mc.Pipe(str(br.get("alias")), br)
		_cz_announce_after(foc)
		return true
	var alias := str(br.get("alias")).to_lower().strip_edges()
	# Single value buttons (the item settings): alias IS the plus, right-click the minus.
	if increase and alias.ends_with(" plus"):
		mc.Pipe(str(br.get("alias")), br)
		_cz_announce_after(foc)
		return true
	if not increase:
		if alias.ends_with(" minus"):
			mc.Pipe(str(br.get("alias")), br)
			_cz_announce_after(foc)
			return true
		var rc := str(br.get("alias_right_click")).to_lower().strip_edges()
		if rc.ends_with(" minus"):
			mc.Pipe(str(br.get("alias_right_click")), br)
			_cz_announce_after(foc)
			return true
	# +/- pair settings: drive the correct-direction SIBLING branch of the SAME
	# setting (matching sequence + item ids, so sequence 3's plus is sequence 3's).
	var tb = _cz_pair_branch(base + (" plus" if increase else " minus"), br)
	if tb != null:
		mc.Pipe(str(tb.get("alias")), tb)
	_cz_announce_after(foc)
	return true

# The branch with EXACTLY this alias and the same item/sequence assignment as `like`.
func _cz_pair_branch(want: String, like):
	var root = get_node_or_null(_CZ_ROOT)
	if root == null: return null
	return _cz_pair_search(root, want.to_lower().strip_edges(),
		int(like.get("assigned_item_id")), int(like.get("assigned_sequence_index")))

func _cz_pair_search(node, want, item, seq):
	if node is MP_MatchCustomization_Branch \
			and str(node.get("alias")).to_lower().strip_edges() == want \
			and int(node.get("assigned_item_id")) == item \
			and int(node.get("assigned_sequence_index")) == seq:
		return node
	for c in node.get_children():
		var r = _cz_pair_search(c, want, item, seq)
		if r != null: return r
	return null

# ── Enter: buttons act (with a spoken outcome); settings nudge up. ──────────────
func _mp_cz_enter() -> bool:
	if not _mp_customize_open(): return false
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var br = _cz_branch_of(foc)
	if br == null: return false
	var base := _cz_base(br.get("alias"))
	if base == "revert to default" or base == "cancel changes" or base == "save changes and return":
		var bc = _mp_button_class(foc)
		if bc == null: return false
		bc.OnPress()   # the game's own click path (Pipe -> save/cancel/revert)
		var msg := "Settings reverted to default."
		if base == "cancel changes": msg = "Changes cancelled. Back to lobby."
		elif base == "save changes and return": msg = "Settings saved. Back to lobby."
		announce(msg, true, false)
		return true
	if base == "skip intro":
		return _mp_skip_intro_space()
	return _mp_customize_slider(true)

# ── R: randomize the focused setting via the game's own "random" aliases. ───────
func _mp_cz_random() -> bool:
	if not _mp_customize_open(): return false
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var br = _cz_branch_of(foc)
	if br == null: return false
	var base := _cz_base(br.get("alias"))
	var mc = _cz_mc(foc)
	if mc == null or not mc.has_method("Pipe"): return false
	var want := ""
	if base == "starting health": want = "starting health random"
	elif base == "number of blanks" or base == "number of lives": want = "shell sequence random"
	elif base == "number of items": want = "number of items random"
	if want == "":
		announce("No random option for this setting.", true, false)
		return true
	var rb = _cz_pair_branch(want, br)
	if rb == null: return true
	mc.Pipe(str(rb.get("alias")), rb)
	_cz_announce_after(foc)
	return true

# SPACE toggles skip-intro when focused (kept from v1 — it pipes the button's own
# alias on its own match-customization instance, exactly like the game's click).
func _mp_skip_intro_space() -> bool:
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var br = _cz_branch_of(foc)
	if br == null: return false
	var balias := str(br.get("alias")).to_lower()
	if not ("skip" in balias and "intro" in balias): return false
	var mc = _cz_mc(foc)
	if mc == null or not mc.has_method("Pipe"): return false
	mc.Pipe(str(br.get("alias")), br)
	_cz_announce_after(foc)
	return true

# Fire the adrenaline steal for the focused steal-grid slot. The grid is raycast-
# driven and the ray only lands on the opponent's table (never the item), so the
# game's own use is a no-op. We resolve the slot the same way the label does
# (group -> other socket ascending, slot = index % 8), grab that item instance from
# game_state, and call the game's InteractWithItemRequest(item, stealing=true) — the
# exact call the game makes on a real click. The host validates it.
func _mp_button_class(foc):
	# The focused Button's MP_ButtonClassMain child — NOT always child(0) (there may
	# be labels/meshes first), so search.
	if foc == null: return null
	for c in foc.get_children():
		if c is MP_ButtonClassMain: return c
	return null

# Deterministic USE for the focused slot of YOUR OWN combat grid. Resolves the item
# from game_state by the button's grid index (exactly like the slot LABEL does) and
# fires the game's own InteractWithItemRequest on that instance — so what you HEAR
# is always what you USE. The game's native press goes through the mouse raycast,
# which lags focus by physics frames and could use a NEIGHBORING item.
func _mp_grid_use() -> bool:
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var bn = str(foc.name).to_lower()
	if not (("inventory grid" in bn) or ("local grid index" in bn)): return false
	var mbc = _mp_button_class(foc)
	var idx = _mp_trailing_int(bn)
	if idx < 0: return false
	return _mp_grid_use_idx(mbc, idx)

# Index-driven core of _mp_grid_use(), shared with the KEY_1..KEY_8 quick-activate
# handler (_mp_number_quick_activate) so both call sites resolve/validate/fire the
# use exactly the same way instead of duplicating this body. `mbc` supplies the
# intermediary (game_state/props/interaction_manager); `idx` is the inventory slot.
func _mp_grid_use_idx(mbc, idx: int) -> bool:
	if mbc == null or idx < 0: return false
	var inter = mbc.get("intermediary")
	var props = inter.get("intermed_properties") if inter != null else null
	var gs = inter.get("game_state") if inter != null else null
	if props == null or gs == null: return false
	var socket = int(props.get("socket_number"))
	var inv = gs.get("MAIN_inventory_by_socket")
	if inv == null or typeof(inv) != TYPE_ARRAY or socket >= inv.size(): return false
	var mine = inv[socket]
	if typeof(mine) != TYPE_ARRAY or idx >= mine.size(): return false
	var entry = mine[idx]
	var item_instance = entry.get("item_instance") if entry is Dictionary else null
	if item_instance == null or not is_instance_valid(item_instance):
		announce("Empty slot.", true, false)
		return true
	var im = mbc.get("interaction_manager")
	var item_interaction = im.get("item_interaction") if im != null else null
	if item_interaction == null: return false
	var nm = str(entry.get("item_name", "item")).replace("_", " ")
	# The game greys out items that are INVALID in context (its own rule table:
	# handsaw when the barrel's already sawed, jammer with no targets, adrenaline
	# with nothing stealable). Our deterministic Enter bypassed that grey-out and
	# could soft-lock you in an empty adrenaline steal. Check the same table and
	# SAY WHY instead of firing a doomed use.
	var invalid = _mp_item_invalid_reason(gs, props, int(entry.get("item_id", -1)))
	if invalid != "":
		announce("Can't use " + nm + ". " + invalid, true, false)
		return true
	_write_log("[GRIDUSE] socket=%d idx=%d item=%s" % [socket, idx, nm])
	item_interaction.InteractWithItemRequest(item_instance, false)
	announce("Using " + nm + ".", true, false)
	return true

# KEY_1..KEY_8 quick-activate, multiplayer side. Not focus-slot-parsed (no button
# for the target slot may be focused at all) — grabs the MP_ButtonClassMain off
# ANY currently-present inventory-grid button just to reach the shared intermediary
# (game_state/props/interaction_manager are the same regardless of which slot's
# button supplied them), then drives the real idx straight through _mp_grid_use_idx()
# so the result matches what Enter-on-that-slot would do, live off game_state.
func _mp_number_quick_activate(idx: int) -> bool:
	if get_node_or_null("/root/mp_main") == null: return false   # combat only, not lobby/menus
	if _mp_loading_not_ready(): return false
	var btn = null
	for b in _mp_combat_buttons():
		var bn = str(b.name).to_lower()
		if ("inventory grid" in bn) or ("local grid index" in bn):
			btn = b
			break
	if btn == null: return false   # no grid on screen right now (not your turn's item phase)
	return _mp_grid_use_idx(_mp_button_class(btn), idx)

# KEY_1..KEY_8 quick-activate, single-player side. SP has no pre-existing deterministic
# activation entry point (the game only exposes it via a Button's native `pressed` on
# RoundManager.deskUI_grids[idx]), so this adds one: focus the slot then fire the SAME
# `pressed` signal the engine emits for a native focused-Enter/click on that control, so
# the real pickup path (ItemInteraction/ItemManager, already hooked by the existing
# patches) runs exactly as it would from a mouse click — nothing reimplemented here.
func _sp_number_quick_activate(idx: int) -> bool:
	if get_node_or_null("/root/mp_main") != null or get_node_or_null("/root/mp_lobby") != null:
		return false   # multiplayer has its own path above
	var rm = _find_round_manager()
	if rm == null or rm.get("deskUI_grids") == null: return false
	var grids = rm.deskUI_grids
	if grids == null or idx < 0 or idx >= grids.size(): return false
	var grid = grids[idx]
	if grid == null or not is_instance_valid(grid): return false
	var im = _find_item_manager()
	if im != null and _item_in_grid(im, idx) == "":
		announce("Empty slot.", true, false)
		return true
	grid.grab_focus()
	if grid.has_signal("pressed"):
		grid.emit_signal("pressed")
	return true

func _mp_adrenaline_steal() -> bool:
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var bn = str(foc.name).to_lower()
	if not ("adrenaline grid" in bn): return false
	# Definitely an adrenaline slot from here -> always consume + log + give feedback.
	var mbc = _mp_button_class(foc)
	var inter = mbc.get("intermediary") if mbc != null else null
	var props = inter.get("intermed_properties") if inter != null else null
	var gs = inter.get("game_state") if inter != null else null
	if mbc == null or props == null or gs == null:
		_write_log("[STEAL] abort: mbc=%s props=%s gs=%s" % [str(mbc), str(props), str(gs)])
		announce("Cannot steal right now.", true, false)
		return true
	var my_socket = int(props.get("socket_number"))
	var n = _mp_trailing_int(bn)
	var group = n / 8
	var slot = n % 8
	var others = []
	for s in [0, 1, 2, 3]:
		if s != my_socket: others.append(s)
	if n < 0 or group < 0 or group >= others.size():
		_write_log("[STEAL] abort: bad index n=%d group=%d" % [n, group])
		return true
	var target = others[group]
	var inv = gs.get("MAIN_inventory_by_socket")
	if inv == null or typeof(inv) != TYPE_ARRAY or int(target) >= inv.size():
		_write_log("[STEAL] abort: inv missing target=%d" % target)
		return true
	var their = inv[int(target)]
	if typeof(their) != TYPE_ARRAY or slot >= their.size():
		announce("Nothing to steal there.", true, false)
		return true
	var entry = their[slot]
	var item_instance = entry.get("item_instance") if entry is Dictionary else null
	var im = mbc.get("interaction_manager")
	var item_interaction = im.get("item_interaction") if im != null else null
	_write_log("[STEAL] target=%d slot=%d entry=%s inst=%s im=%s ii=%s is_stealing=%s perm=%s" % [
		target, slot, str(entry), str(item_instance), str(im), str(item_interaction),
		str(props.get("is_stealing_item")), str(props.get("major_permission_enabled"))])
	if item_instance == null or not is_instance_valid(item_instance):
		announce("That slot is empty.", true, false)
		return true
	if item_interaction == null:
		announce("Cannot steal right now.", true, false)
		return true
	# The game's own rules (GetPropertyInvalidItems) forbid some steals outright:
	# adrenaline can NEVER be stolen with adrenaline, a handsaw is useless while
	# the barrel is already sawed off, a jammer with no eligible targets. The
	# sighted UI shows these greyed out; we say why instead of firing a dead request.
	var steal_id = int(entry.get("item_id", -1)) if entry is Dictionary else -1
	if steal_id == 8:
		announce("You can't steal adrenaline. The game doesn't allow it.", true, false)
		return true
	var reason = _mp_item_invalid_reason(gs, props, steal_id)
	if reason != "":
		announce("Can't steal that. " + reason, true, false)
		return true
	item_interaction.InteractWithItemRequest(item_instance, true)
	announce("Stealing.", true, false)
	return true

# Adrenaline navigation (user-requested): Up/Down jumps between OPPONENTS (present
# seats only), Left/Right moves within the focused opponent's 8 slots. Returns true
# when focus is on an adrenaline slot (so it owns all four arrows there).
func _mp_adrenaline_nav(kc) -> bool:
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var bn = str(foc.name).to_lower()
	if not ("adrenaline grid" in bn): return false
	var cur = _mp_trailing_int(bn)
	if cur < 0: return true
	var group = cur / 8
	var slot = cur % 8
	var grp_node = foc.get_parent()
	if kc == KEY_LEFT or kc == KEY_RIGHT:
		var ns = clampi(slot + (1 if kc == KEY_RIGHT else -1), 0, 7)
		if ns != slot: _mp_adrenaline_focus(grp_node, group * 8 + ns)
		return true
	# Up/Down -> previous/next PRESENT opponent, landing on their first slot.
	var mbc = _mp_button_class(foc)
	var dir = -1 if kc == KEY_UP else 1
	var ng = group + dir
	while ng >= 0 and ng <= 2:
		if _mp_adrenaline_group_present(ng, mbc):
			_mp_adrenaline_focus(grp_node, ng * 8)
			return true
		ng += dir
	return true   # no further opponent that way; stay put

func _mp_adrenaline_focus(grp_node, idx) -> void:
	_mp_focus_named(grp_node, "c adrenaline grid " + str(idx))

func _mp_focus_named(grp_node, want: String) -> void:
	if grp_node == null: return
	var w = want.to_lower()
	for c in grp_node.get_children():
		if str(c.name).to_lower() == w:
			c.grab_focus()
			return

func _mp_game_state():
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	return inter.get("game_state") if inter != null else null

# [live, blank] REMAINING in the currently loaded MP shotgun.
# 1) sequence_in_shotgun (HOST only — the host strips this key from the dict it
#    broadcasts, an anti-cheat, so on clients it simply isn't there): exact truth.
# 2) our tracked tally (seeded at load, minus each shot/beer, inverter-adjusted):
#    the only correct source on CLIENTS.
# Never count the "sequence"/"sequence_visible" arrays here — on clients they are
# the STATIC load list and never shrink, which is why A and S read stale numbers.
func _mp_live_blank() -> Array:
	var gs = _mp_game_state()
	if gs != null:
		var seq = gs.get("MAIN_active_sequence_dict")
		if seq is Dictionary and seq.has("sequence_in_shotgun") \
				and seq["sequence_in_shotgun"] is Array and (seq["sequence_in_shotgun"] as Array).size() > 0:
			var live = 0
			var blank = 0
			for s in seq["sequence_in_shotgun"]:
				if str(s) == "live": live += 1
				elif str(s) == "blank": blank += 1
			return [live, blank]
	if _mp_live_left >= 0 and _mp_blank_left >= 0:
		return [_mp_live_left, _mp_blank_left]
	return [-1, 0]

# === HSA-STYLE ZONE KEYS — V=your hero, F=opponent, C=your hand, B=your board ===
# Matches Hearthstone Access exactly: instant readouts, NOT pop-up menus. The data
# helpers below feed V (_read_start_self) and F (_read_start_opp / _read_field_step).
func _mp_opponents() -> Array:
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	if inter == null: return []
	var handler = inter.get("instance_handler")
	if handler == null: return []
	var arr = handler.get("instance_property_array")
	if arr == null: return []
	var props = inter.get("intermed_properties")
	var my_socket = props.get("socket_number") if props != null else null
	var out = []
	for p in arr:
		if p == null: continue
		if my_socket != null and p.get("socket_number") == my_socket: continue
		out.append(p)
	return out

func _opp_name(p) -> String:
	var nm = str(p.get("user_name")).strip_edges()
	return nm if nm != "" else ("Player " + str(int(p.get("socket_number")) + 1))

# A uniform status entry: {name, hp, max, seat, jammed, turn, is_self}.
func _mp_target(p, is_self := false) -> Dictionary:
	var seat = ""
	if not is_self:
		var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
		var myp = inter.get("intermed_properties") if inter != null else null
		if myp != null:
			seat = _seat_word(str(myp.GetDirection(int(myp.get("socket_number")), int(p.get("socket_number")))))
	return {"name": ("You" if is_self else _opp_name(p)), "hp": int(p.get("health_current")),
		"max": int(p.get("health_on_round_start")), "seat": seat,
		"jammed": bool(p.get("is_jammed")), "turn": bool(p.get("has_turn")), "is_self": is_self,
		"socket": int(p.get("socket_number"))}   # Alt+C reads this player's inventory

func _self_target() -> Dictionary:
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	if inter != null:
		var p = inter.get("intermed_properties")
		if p != null: return _mp_target(p, true)
	var rm = _find_round_manager()
	if rm: return {"name": "You", "hp": int(rm.health_player), "max": -1, "seat": "", "jammed": false, "turn": false, "is_self": true, "socket": -1}
	return {"name": "You", "hp": -1, "max": -1, "seat": "", "jammed": false, "turn": false, "is_self": true, "socket": -1}

func _opp_entries() -> Array:
	var out = []
	var opps = _mp_opponents()
	if not opps.is_empty():
		for p in opps: out.append(_mp_target(p))
	else:
		var rm = _find_round_manager()
		if rm: out.append({"name": "Dealer", "hp": int(rm.health_opponent), "max": -1, "seat": "", "jammed": false, "turn": false, "is_self": false, "socket": -1})
	return out

func _target_summary(t) -> String:
	var hp = int(t["hp"])
	if hp < 0: return str(t["name"])
	if hp <= 0 and not t["is_self"]: return str(t["name"]) + ", out."
	return str(t["name"]) + ", " + str(hp) + " health."

func _target_details(t) -> String:
	var parts = [str(t["name"])]
	var hp = int(t["hp"])
	if hp <= 0 and not t["is_self"]:
		parts.append("out of the round")
	elif hp >= 0:
		if int(t["max"]) > 0: parts.append(str(hp) + " of " + str(int(t["max"])) + " health")
		else: parts.append(str(hp) + " health")
	if str(t["seat"]) != "": parts.append("seated " + str(t["seat"]))
	if bool(t["jammed"]): parts.append("jammed")
	if bool(t["turn"]): parts.append("your turn now" if t["is_self"] else "their turn now")
	return ", ".join(parts) + "."

func _seat_word(d) -> String:
	match d:
		"left": return "on your left"
		"right": return "on your right"
		"forward": return "across from you"
		_: return "nearby"

# V = read yourself, F = read an opponent. The key reads the name, then Down/Up step
# through that target's fields (HSA "read your hero"). F again = next opponent. Any
# other key exits read mode; otherwise arrows stay on the live board.
var _opp_cursor := 0
var _read_field := 0
var _read_active := false
var _read_is_self := false

func _read_current_target() -> Dictionary:
	if _read_is_self: return _self_target()
	var opps = _opp_entries()
	if opps.is_empty(): return {}
	return opps[clampi(_opp_cursor, 0, opps.size() - 1)]

# Fields for a target: name, HP, then position (opponents) or turn + jammed (you, MP).
func _read_fields(t) -> Array:
	if t.is_empty(): return []
	var f = [str(t["name"])]
	var hp = int(t["hp"])
	if hp <= 0:
		f.append("Out of the round")
	elif int(t["max"]) > 0:
		f.append(str(hp) + " of " + str(int(t["max"])) + " health")
	else:
		f.append(str(hp) + " health")
	if t["is_self"]:
		var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
		if inter != null and inter.get("intermed_properties") != null:
			f.append("Your turn now" if bool(t["turn"]) else "Not your turn")
			f.append("Jammed, you skip your next turn" if bool(t["jammed"]) else "Not jammed")
	elif str(t["seat"]) != "":
		f.append("Position: " + str(t["seat"]))
	return f

# V: read yourself; Down/Up then walk your fields.
func _read_start_self() -> void:
	_read_active = true
	_read_is_self = true
	_read_field = 0
	var f = _read_fields(_self_target())
	if not f.is_empty(): announce(f[0], true, false)

# F: start reading opponents. Left/Right then move between opponents, Down/Up read the
# current one's fields. Entering from self / inactive starts at the first opponent;
# pressing F again just re-reads the current one.
func _read_start_opp() -> void:
	var opps = _opp_entries()
	if opps.is_empty():
		announce("No opponents.", true, false)
		_read_active = false
		return
	if not _read_active or _read_is_self:
		_opp_cursor = 0
	_opp_cursor = clampi(_opp_cursor, 0, opps.size() - 1)
	_read_active = true
	_read_is_self = false
	_read_field = 0
	announce(_read_fields(opps[_opp_cursor])[0], true, false)

# Left/Right cycle between opponents while reading them (no wrap). Only acts in
# opponent-read mode, so it never interferes with self-read (V) or lobby/combat arrows.
func _read_cycle_opp(kc) -> bool:
	if not _read_active or _read_is_self:
		return false
	if kc != KEY_LEFT and kc != KEY_RIGHT:
		return false
	var opps = _opp_entries()
	if opps.is_empty():
		_read_active = false
		return false
	if kc == KEY_RIGHT:
		_opp_cursor = clampi(_opp_cursor + 1, 0, opps.size() - 1)
	else:
		_opp_cursor = clampi(_opp_cursor - 1, 0, opps.size() - 1)
	_read_field = 0
	announce(_read_fields(opps[_opp_cursor])[0], true, false)
	return true

# Down/Up while reading: step through the current target's fields, no wrap.
func _read_field_step(kc) -> void:
	var fields = _read_fields(_read_current_target())
	if fields.is_empty():
		_read_active = false
		return
	if kc == KEY_DOWN: _read_field = clampi(_read_field + 1, 0, fields.size() - 1)
	elif kc == KEY_UP: _read_field = clampi(_read_field - 1, 0, fields.size() - 1)
	announce(fields[_read_field], true, false)

# B: jump focus to the shotgun (it sits separate from your item grid on the table).
func _focus_shotgun() -> void:
	for b in _mp_combat_buttons():
		var nm = str(b.name).to_lower()
		if "shotgun" in nm and not ("target" in nm):
			b.grab_focus(); return
	var rm = _find_round_manager()
	if rm and rm.get("deskUI_shotgun") != null:
		var sg = rm.deskUI_shotgun
		if sg != null and is_instance_valid(sg):
			sg.grab_focus(); return
	announce("The shotgun isn't available right now.", true, false)

# C: jump focus to your inventory grid (HS-style "go to hand"), so you're not stuck on
# it. MP = first inventory slot; SP = the desk grid.
func _focus_my_grid() -> void:
	var hits = _mp_combat_buttons()
	for b in hits:
		if "inventory grid 0" in str(b.name).to_lower():
			b.grab_focus(); return
	for b in hits:
		if "inventory grid" in str(b.name).to_lower():
			b.grab_focus(); return
	var rm = _find_round_manager()
	if rm and rm.deskUI_grids != null and rm.deskUI_grids.size() > 0:
		var g = rm.deskUI_grids[0]
		if g != null and is_instance_valid(g):
			g.grab_focus(); return
	announce("Your grid isn't available right now.", true, false)

# True while an MP match scene is up but combat isn't interactable yet — the initial
# lobby->match build (managers not constructed) or a shell-load animation. During this
# window the tree is half-built, so spamming arrows lets the engine's focus navigation
# touch nodes mid-construction and hard-crash. We use this to eat nav keys until ready.
func _mp_loading_not_ready() -> bool:
	var mp = get_node_or_null("/root/mp_main")
	if mp == null: return false   # not in an MP match (lobby / menus / single-player)
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	if inter == null: return true
	var gs = inter.get("game_state")
	var props = inter.get("intermed_properties")
	if gs == null or props == null: return true
	if gs.get("MAIN_shotgun_loading_in_progress") == true: return true
	return false

# Free-look state. Tab in an MP match remembers where you are (e.g. the jammer or
# adrenaline targeting menu), so you can wander off with C / F / V to check your grid,
# the opponents, your stats — then Tab again snaps you back to your action.
var _freelook_active := false
var _freelook_saved_focus = null

func _mp_freelook_toggle() -> bool:
	if get_node_or_null("/root/mp_main") == null:
		return false   # MP only; let Tab stay native in menus / single-player
	if _freelook_active:
		_freelook_active = false
		var saved = _freelook_saved_focus
		_freelook_saved_focus = null
		if saved != null and is_instance_valid(saved) and saved is Control and saved.is_visible_in_tree():
			saved.grab_focus()
			announce("Back to your action.", false, false)
		else:
			announce("Back to the game.", false, false)
		return true
	_freelook_saved_focus = get_viewport().gui_get_focus_owner()
	_freelook_active = true
	announce("Free look. Check your grid with C, opponents with F, yourself with V. Tab to return to your action.", true, false)
	return true

# Backspace: "I don't want to shoot." Drop out of free-look and move focus off the
# (often auto-focused) shotgun onto your item grid, so a stray Enter can't fire it.
func _mp_back_out() -> bool:
	var in_mp = get_node_or_null("/root/mp_main") != null
	if not in_mp and _find_round_manager() == null:
		return false   # not in a match; let Backspace be itself
	# Stuck in an adrenaline steal (e.g. the opponent's hand is empty)? Cancel it
	# first — this used to require relaunching the game.
	if _mp_cancel_steal():
		return true
	_freelook_active = false
	_freelook_saved_focus = null
	announce("Not shooting.", false, false)
	_focus_my_grid()
	return true

# Backspace during an adrenaline steal: mirror the game's OWN recovery — the exact
# sequence MP_UserInstanceProperties.ReceivePacket_TimeoutExceeded runs for the
# "adrenaline" timeout when the turn isn't ending: camera home, main permission
# restored, steal prompts off, turn prompts back, steal flags cleared. The host's
# own adrenaline timeout keeps ticking and fires the same recovery later (a no-op
# by then), so nothing desyncs. The adrenaline itself stays spent — same as when
# the game's timeout expires.
func _mp_cancel_steal() -> bool:
	var inter = get_node_or_null("/root/mp_main/standalone managers/interactions/interaction intermediary")
	var props = inter.get("intermed_properties") if inter != null else null
	if props == null or not bool(props.get("is_stealing_item")): return false
	var cam = props.get("cam")
	if cam != null: cam.BeginLerp("home")
	var perms = props.get("permissions")
	if perms != null: perms.SetMainPermission(true)
	props.SetAdrenalineControllerPrompts(false)
	props.SetTurnControllerPrompts(true)
	props.set("is_stealing_item", false)
	props.set("is_on_secondary_interaction", false)
	announce("Steal cancelled. Back to your turn.", true, false)
	_focus_my_grid()
	return true

# Why an item can't be used/stolen right now, straight from the game's own rule
# table (MP_GameStateManager.GetPropertyInvalidItems): handsaw invalid when the
# barrel is already sawed off, jammer when nobody can be jammed, adrenaline when
# there's nothing stealable (or only adrenalines to steal — the game forbids
# adrenaline-on-adrenaline outright). "" = the item is fine.
func _mp_item_invalid_reason(gs, props, item_id: int) -> String:
	if gs == null or props == null or not gs.has_method("GetPropertyInvalidItems"):
		return ""
	var arr = gs.GetPropertyInvalidItems(props)
	if typeof(arr) != TYPE_ARRAY or item_id < 0 or item_id >= arr.size(): return ""
	if not bool(arr[item_id]): return ""
	match item_id:
		1: return "The barrel is already sawed off."
		3: return "No one can be jammed right now."
		8: return "There is nothing you can steal right now."
	return "That item can't be used right now."

# Ctrl+L — who's in the lobby? On a focused lobby-search row it reads THAT lobby
# (the modded host publishes member names as Steam lobby data; a vanilla host only
# gives us the count). Inside a lobby it reads the live member list the game keeps.
func _lobby_members_readout() -> void:
	# In a MATCH, Ctrl+L is the table roster: every player with seat + health +
	# whose turn (3+ player games had no way to learn who sits where).
	var props = _mp_properties()
	if props.size() > 0:
		var me = null
		for p in props:
			if p.get("is_active"): me = p
		if me != null:
			var parts = []
			for p in props:
				var line = str(p.get("user_name"))
				if p == me:
					line += ", you"
				else:
					line += ", " + _seat_word(str(me.GetDirection(int(me.get("socket_number")), int(p.get("socket_number")))))
				line += ", %d health" % int(p.get("health_current"))
				if p.get("has_turn"): line += ", has the turn"
				parts.append(line)
			announce("At the table: " + ". ".join(parts) + ".", true, false)
			return
	var foc = get_viewport().gui_get_focus_owner()
	var bc = _mp_button_class(foc) if foc != null else null
	var lobby_id := 0
	if bc != null:
		var sa = str(bc.get("sub_alias")).strip_edges()
		if sa.is_valid_int() and sa.length() >= 10:   # steam lobby ids are 17-18 digits
			lobby_id = int(sa)
	if lobby_id != 0:
		var count = str(Steam.getLobbyData(lobby_id, "member_count"))
		var limit = str(Steam.getLobbyData(lobby_id, "player_limit"))
		var names = str(Steam.getLobbyData(lobby_id, "member_names")).strip_edges()
		var host = str(Steam.getLobbyData(lobby_id, "host_name")).strip_edges()
		var line = ""
		if names != "":
			line = "Players: " + names + "."
		elif host != "":
			line = "Hosted by " + host + "."
		else:
			line = "Player names unavailable for this lobby."
		if count != "" and limit != "":
			line += " " + count + " of " + limit + " seats filled."
		announce(line, true, false)
		return
	var gsteam = get_node_or_null("/root/GlobalSteam")
	if gsteam != null and int(gsteam.get("LOBBY_ID")) != 0:
		var members = gsteam.get("LOBBY_MEMBERS")
		if members != null and members.size() > 0:
			var names2 = []
			for m in members:
				names2.append(str(m["steam_name"]))
			announce("In this lobby: " + ", ".join(names2) + ".", true, false)
			return
		announce("You're in a lobby, but the member list is empty.", true, false)
		return
	announce("Focus a lobby in the search list, or join one, then press control L.", true, false)

# Alt+C — read the current F-target's hand from game state (the same authoritative
# MAIN_inventory_by_socket the labels use). Plain C still jumps to YOUR grid.
func _read_opp_items() -> void:
	var t = _read_current_target()
	# Alt+C used to refuse unless you had pressed F first, answering with
	# "Press F to pick an opponent first..." — an instruction standing between you
	# and the thing you just asked for, which is why it came across as a help
	# prompt popping up. Pick an opponent ourselves instead so the key works on its
	# own: the one F last landed on if there was one, otherwise the first.
	#
	# Deliberately does NOT switch the mod into opponent-read mode the way F does —
	# Alt+C is a "just tell me" key, and hijacking the arrows as a side effect of
	# pressing it would be its own surprise. Press F when you want to walk between
	# opponents; the announcement names whose items these are either way.
	if t.is_empty() or not _read_active or _read_is_self:
		var opps = _opp_entries()
		if opps.is_empty():
			announce("No opponents.", true, false)
			return
		t = opps[clampi(_opp_cursor, 0, opps.size() - 1)]
	var socket = int(t.get("socket", -1))
	if socket < 0:
		# Single player: the only opponent is the Dealer, who has no multiplayer
		# socket. F5 already steps through the dealer's items, so do that rather
		# than dead-ending on "no item information" — Alt+C means "show me the
		# opponent's items" in both modes.
		_announce_dealer_items()
		return
	var gs = _mp_game_state()
	if gs == null:
		announce("Item information isn't available right now.", true, false)
		return
	var inv = gs.get("MAIN_inventory_by_socket")
	if inv == null or typeof(inv) != TYPE_ARRAY or socket >= inv.size():
		announce("Item information isn't available right now.", true, false)
		return
	var items = []
	for entry in inv[socket]:
		if entry is Dictionary and entry.has("item_name"):
			var nm = str(entry.get("item_name")).strip_edges()
			if nm != "": items.append(nm.replace("_", " "))
	var who = str(t.get("name", "player"))
	if items.is_empty():
		announce(who + " has no items.", true, false)
		return
	announce(who + "'s items: " + ", ".join(items) + ".", true, false)

# Home / End: jump to the first / last slot of the focused grid (adrenaline steal
# grid or your own inventory grid) for quick navigation.
func _mp_home_end(is_home: bool) -> bool:
	var foc = get_viewport().gui_get_focus_owner()
	if foc == null: return false
	var bn = str(foc.name).to_lower()
	# Single-player desk grid: jump to the first / last item slot.
	var rm = _find_round_manager()
	if rm != null and rm.get("deskUI_grids") != null:
		var grids = rm.deskUI_grids
		if grids != null and grids.size() > 0 and grids.find(foc) != -1:
			var t = grids[0] if is_home else grids[grids.size() - 1]
			if t != null and is_instance_valid(t): t.grab_focus()
			return true
	var grp = foc.get_parent()
	if grp == null: return false
	if "adrenaline grid" in bn:
		var cur = _mp_trailing_int(bn)
		if cur < 0: return true
		var group = cur / 8
		_mp_adrenaline_focus(grp, group * 8 + (0 if is_home else 7))
		return true
	if "inventory grid" in bn:
		_mp_focus_named(grp, "c button inventory grid " + ("0" if is_home else "7"))
		return true
	if "local grid index" in bn:
		_mp_focus_named(grp, "c button_local grid index " + ("0" if is_home else "7"))
		return true
	return false

func _mp_adrenaline_group_present(group, mbc) -> bool:
	if mbc == null or group < 0 or group > 2: return false
	var inter = mbc.get("intermediary")
	if inter == null: return false
	var props = inter.get("intermed_properties")
	if props == null: return false
	var my_socket = int(props.get("socket_number"))
	var others = []
	for s in [0, 1, 2, 3]:
		if s != my_socket: others.append(s)
	if group >= others.size(): return false
	var target = others[group]
	var handler = inter.get("instance_handler")
	if handler == null: return false
	var arr = handler.get("instance_property_array")
	if arr == null: return false
	for p in arr:
		if p != null and p.get("socket_number") == target: return true
	return false

func _input(event: InputEvent) -> void:
	if not (event is InputEventKey and event.pressed):
		return
	var kc = event.keycode
	if event.echo:
		# Held-key repeats: swallow every NAVIGATION/ACTION key echo, EVERYWHERE.
		# An unhandled echo reaches the engine's native focus-nav, which wanders the
		# button grid mid-hold — on the customize screen that was the "slider moves on
		# its own" bug, and in MP COMBAT it silently bounced focus to a neighboring
		# item slot right before Enter landed (the "used cigarettes instead of the
		# inverter" bug). Non-navigation echoes (letters etc.) pass through untouched.
		if kc == KEY_LEFT or kc == KEY_RIGHT or kc == KEY_UP or kc == KEY_DOWN \
				or kc == KEY_ENTER or kc == KEY_KP_ENTER or kc == KEY_SPACE \
				or kc == KEY_HOME or kc == KEY_END or kc == KEY_PAGEUP \
				or kc == KEY_PAGEDOWN or kc == KEY_TAB:
			get_viewport().set_input_as_handled()
		return
	var handled := true
	# Kick menu is modal: while open it owns every key, so nothing else in the lobby
	# reacts until it closes. Up/Down/Home/End choose, Enter kicks, F2 repeats, Backspace
	# or Escape cancels, and any other key is ignored rather than cancelling — identical
	# to the invite picker below.
	if _kick_active:
		if _kick_nav(kc):
			get_viewport().set_input_as_handled()
		return
	# Invite picker is modal too: Up/Down/Home/End choose, Enter invites, F2 repeats,
	# Backspace or Escape cancels, and any other key is ignored rather than cancelling.
	if _invite_active:
		if _invite_nav(kc):
			get_viewport().set_input_as_handled()
		return
	# MP loading guard: while the match scene is half-built (initial load or a shell-load
	# animation), eat navigation keys so neither the engine's focus nav nor our handlers
	# touch nodes mid-construction and crash. This is the "spam arrows during loading" fix.
	if (kc == KEY_LEFT or kc == KEY_RIGHT or kc == KEY_UP or kc == KEY_DOWN or kc == KEY_HOME or kc == KEY_END or kc == KEY_TAB) and _mp_loading_not_ready():
		get_viewport().set_input_as_handled()
		return
	# Read mode (V/F): V, F, and the four arrows stay in it (Left/Right cycle opponents,
	# Up/Down read fields); anything else exits.
	# Alt+C (the opponent's-items key) is exempt too: it READS the F-selected
	# opponent, so it must not clear the selection it is about to read. It used to
	# fall through to this reset on the very same keydown, so _read_opp_items() then
	# saw _read_active == false and always answered with its "Press F to pick an
	# opponent first" prompt instead of the item list — which sounded like the key
	# was popping up a help message. Only the Alt form is exempt: plain C jumps to
	# your own grid and should still leave read mode, so the arrows go back to
	# walking your grid instead of cycling opponents. Deliberately keyed on
	# alt_pressed alone, so Ctrl+Alt+C (and AltGr+C, which many non-US layouts send
	# as Ctrl+Alt) reaches the same place rather than falling through to nothing.
	if _read_active and kc != KEY_F and kc != KEY_V and not (kc == KEY_C and event.alt_pressed) and kc != KEY_UP and kc != KEY_DOWN and kc != KEY_LEFT and kc != KEY_RIGHT:
		_read_active = false
	# MP combat: cycle OUR OWN ordered list of interactables with arrows (recycled
	# from SP's desk navigator). Only acts when focus is already on a combat button,
	# so menus / lobby / sub-dialogs are never touched.
	if kc == KEY_HOME or kc == KEY_END or kc == KEY_PAGEUP or kc == KEY_PAGEDOWN:
		# Customize screen first: Home/End = first/last setting, PageUp/Down = groups.
		if _mp_customize_nav(kc):
			get_viewport().set_input_as_handled()
			return
		if (kc == KEY_HOME or kc == KEY_END) and _mp_home_end(kc == KEY_HOME):
			get_viewport().set_input_as_handled()
			return
	if kc == KEY_LEFT or kc == KEY_RIGHT or kc == KEY_UP or kc == KEY_DOWN:
		# Adrenaline steal grid: Up/Down = switch opponent, Left/Right = slot.
		if _mp_adrenaline_nav(kc):
			get_viewport().set_input_as_handled()
			return
		# Reading yourself or an opponent (after V/F): Down/Up walk the fields.
		if _read_active and (kc == KEY_DOWN or kc == KEY_UP):
			_read_field_step(kc)
			get_viewport().set_input_as_handled()
			return
		# Reading opponents (after F): Left/Right cycle between opponents.
		if _read_cycle_opp(kc):
			get_viewport().set_input_as_handled()
			return
		# Match-settings screen (v2): we own ALL FOUR arrows while it's open.
		# Left/Right slide the focused setting (whitelisted — arrows can never fire
		# save/cancel/revert), Up/Down walk the curated setting list. Values are read
		# from the game's own customization dictionary, never from screen labels.
		if _mp_customize_open():
			if kc == KEY_LEFT or kc == KEY_RIGHT:
				if _mp_customize_slider(kc == KEY_RIGHT):
					get_viewport().set_input_as_handled()
					return
			elif _mp_customize_nav(kc):
				get_viewport().set_input_as_handled()
				return
		if _mp_combat_arrow(kc):
			get_viewport().set_input_as_handled()
			return
		# Single-player: own the desk grid so arrows never wander onto the shotgun.
		if _sp_combat_arrow(kc):
			get_viewport().set_input_as_handled()
		return
	if kc == KEY_ENTER or kc == KEY_KP_ENTER:
		# Adrenaline steal: the grid button's raycast only hits the opponent's TABLE,
		# so the game's own "use" does nothing. Fire the steal directly with the
		# (socket, slot) we resolve for the focused slot.
		if _mp_adrenaline_steal():
			get_viewport().set_input_as_handled()
			return
		# YOUR OWN combat grid: use EXACTLY the item in the focused slot, straight
		# from game_state (same deterministic call the steal uses). Without this,
		# Enter fell to the game's raycast-driven press, and the ray lags focus by
		# physics frames — you heard "Inverter, slot 3" but the game used what the
		# ray still pointed at ("used cigarettes" while on the inverter).
		if _mp_grid_use():
			get_viewport().set_input_as_handled()
			return
		# Customize screen: Enter = activate save / cancel / revert (with a spoken
		# outcome), toggle skip-intro, or nudge the focused setting up. Other lobby
		# buttons (Start, Continue) fall through to the game's own handling.
		if _mp_cz_enter():
			get_viewport().set_input_as_handled()
			return
	if kc == KEY_F1: _announce_current_status()
	elif kc == KEY_F2: repeat_last()
	elif kc == KEY_F3: toggle_enabled()
	elif kc == KEY_F4: announce_shell_history()           # last shells ejected
	elif kc == KEY_F5: _announce_dealer_items()           # step through dealer's items
	elif kc == KEY_F6: _announce_help()                   # list the hotkeys
	elif kc == KEY_F7: _full_game_dump()                  # dump the whole scene tree (diagnostic)
	elif kc == KEY_F12: _mp_combat_dump()                 # MP combat layout dump (diagnostic)
	elif kc == KEY_V: _read_start_self()                  # V = read yourself; Down/Up = fields
	elif kc == KEY_F: _read_start_opp()                   # F = read opponents; Left/Right cycle, Down/Up = fields
	elif kc == KEY_C:
		# C = your hand; Alt+C = the currently-read opponent's hand (after F).
		if event.alt_pressed: _read_opp_items()
		else: _focus_my_grid()
	elif kc == KEY_B: _focus_shotgun()                    # B = your board (jump to shotgun)
	elif kc == KEY_L:
		# Ctrl+L = who's in the lobby (focused search result, or the one you're in).
		if event.ctrl_pressed: _lobby_members_readout()
		else: handled = false
	elif kc == KEY_K:
		# Ctrl+Alt+K = host kick-player menu (was bare K; user asked for the chord
		# so a stray K during play can never open a modal menu).
		if event.ctrl_pressed and event.alt_pressed: _kick_open()
		else: handled = false
	elif kc == KEY_TAB:
		if not _mp_freelook_toggle(): handled = false     # Tab = step out to free-look / back
	elif kc == KEY_BACKSPACE:
		if not _mp_back_out(): handled = false             # Backspace = don't shoot, back to grid
	elif kc == KEY_SPACE:
		# Space toggles skip-intro when it's focused (lobby); otherwise describe item.
		if not (_mp_skip_intro_space() or _handle_describe_key()): handled = false
	elif kc == KEY_H: _announce_health(not event.shift_pressed)   # H = you, Shift+H = dealer/opponent
	elif kc == KEY_R:
		# Customize screen: R randomizes the focused setting (health / shells / items);
		# everywhere else R reads the round number.
		if not _mp_cz_random(): _announce_round_key()
	elif kc == KEY_T: _announce_turn_key()                # whose turn
	elif kc == KEY_A: _announce_shell_count(true)         # how many LIVE rounds remain
	elif kc == KEY_S: _announce_shell_count(false)        # how many BLANK rounds remain
	elif kc == KEY_COMMA:
		if event.shift_pressed: _buffer_jump(false)
		else: _buffer_walk(1)
	elif kc == KEY_PERIOD:
		if event.shift_pressed: _buffer_jump(true)
		else: _buffer_walk(-1)
	elif kc >= KEY_1 and kc <= KEY_8:
		# Quick-activate: 1-8 use the hand item in that live grid slot (MP first,
		# SP second — the two are mutually exclusive by scene, see each function).
		if not (_mp_number_quick_activate(kc - KEY_1) or _sp_number_quick_activate(kc - KEY_1)):
			handled = false
	else:
		handled = false
	# Consume only OUR keys, so the game never double-handles them (and so nothing can
	# eat them before us now that we run first).
	if handled:
		get_viewport().set_input_as_handled()

func _announce_current_status() -> void:
	# Single-player: full status line.
	var rm = _find_round_manager()
	if rm:
		var player_hp = rm.health_player
		var dealer_hp = rm.health_opponent
		var shells_left = rm.shellSpawner.sequenceArray.size() if rm.shellSpawner else 0
		announce_current_status(player_hp, dealer_hp, shells_left)
		return
	# Multiplayer: read each player's health from their instance properties.
	var props = _mp_properties()
	if not props.is_empty():
		var parts = []
		for p in props:
			var nm = "You" if p.is_active else (str(p.user_name) if str(p.user_name) != "" else "Player " + str(p.socket_number + 1))
			parts.append(nm + " " + str(p.health_current) + " health")
		announce("Status. " + ", ".join(parts) + ".", true, false)
		return
	announce("No game in progress.", true, false)

# === HEALTH / ROUND / TURN HOTKEYS (H, Shift+H, R, T) ===
# Stay silent outside a game so the keys don't chatter in menus.
func _announce_health(mine: bool) -> void:
	var rm = _find_round_manager()
	if rm:
		var hp = rm.health_player if mine else rm.health_opponent
		announce(("Your health: " if mine else "Dealer's health: ") + str(hp) + ".", true, false)
		return
	var props = _mp_properties()
	if props.is_empty(): return
	if mine:
		for p in props:
			if p.is_active:
				announce("Your health: " + str(p.health_current) + ".", true, false)
				return
	else:
		var parts = []
		for p in props:
			if not p.is_active:
				var nm = str(p.user_name) if str(p.user_name) != "" else ("Player " + str(p.socket_number + 1))
				parts.append(nm + ", " + str(p.health_current))
		if not parts.is_empty():
			announce("Opponent health. " + ", ".join(parts) + ".", true, false)

func _announce_round_key() -> void:
	var rm = _find_round_manager()
	if rm:
		var r = (rm.playerData.currentBatchIndex + 1) if rm.playerData else 1
		announce("Round " + str(r) + ".", true, false)
		return
	var gs = _find_node_by_class(get_tree().root, "MP_GameStateManager")
	if gs:
		# MAIN_active_current_main_round_index is never set by the game (always 0);
		# MAIN_active_round_index is the real per-round counter.
		announce("Round " + str(gs.MAIN_active_round_index + 1) + ".", true, false)

func _announce_turn_key() -> void:
	# Multiplayer: whichever socket currently holds the turn.
	var props = _mp_properties()
	if not props.is_empty():
		for p in props:
			if p.has_turn:
				if p.is_active:
					announce("It is your turn.", true, false)
				else:
					var nm = str(p.user_name) if str(p.user_name) != "" else ("Player " + str(p.socket_number + 1))
					announce("It is " + nm + "'s turn.", true, false)
				return
		announce("Waiting for the next turn.", true, false)
		return
	# Single-player: the mod tracks whose turn it is as it changes.
	var rm = _find_round_manager()
	if rm:
		announce("It is your turn." if current_turn == "player" else "It is the dealer's turn.", true, false)

# A / S: how many live / blank rounds are still loaded. This is the same count a sighted
# player tracks after the shotgun is loaded (it never reveals the ORDER, only the totals).
func _announce_shell_count(want_live: bool) -> void:
	# PARITY: read ONLY the load-time tally minus public ejections — never the
	# game's live sequence array (it shrinks per shot and flips on the inverter,
	# which would tell us things a sighted player can't see).
	if _mp_live_left < 0 or _mp_blank_left < 0:
		return   # no loaded shotgun this round — stay quiet
	var n = _mp_live_left if want_live else _mp_blank_left
	var kind = "live" if want_live else "blank"
	var msg = "%d %s round%s left" % [n, kind, "" if n == 1 else "s"]
	if _inverter_since_load:
		msg += ". An inverter has been used, so one shell may differ"
	announce(msg + ".", true, false)

func _mp_properties() -> Array:
	var out = []
	_collect_by_class(get_tree().root, "MP_UserInstanceProperties", out)
	return out

func _collect_by_class(node: Node, cls: String, out: Array) -> void:
	if _node_is(node, cls):
		out.append(node)
	for c in node.get_children():
		_collect_by_class(c, cls, out)

# Godot 4.1 has NO Script.get_global_name() (added in 4.3), so the old string-based class
# lookup silently failed mid-game — that is the real reason H / R / T / A / S / F1 / F5 and
# the item descriptions all reported "no game in progress". Match the registered class_name
# types with `is` instead; that works on every Godot 4.x.
func _node_is(node, cls: String) -> bool:
	if cls == "RoundManager": return node is RoundManager
	elif cls == "ItemManager": return node is ItemManager
	elif cls == "MP_GameStateManager": return node is MP_GameStateManager
	elif cls == "MP_UserInstanceProperties": return node is MP_UserInstanceProperties
	return false

# True while a multiplayer match is live — the MP game-state manager only exists in MP scenes.
func _is_mp() -> bool:
	var out = []
	_collect_by_class(get_tree().root, "MP_GameStateManager", out)
	return out.size() > 0

# === REVIEWABLE HISTORY BUFFER (Comma / Period) ===
# Same idea as the Plague Inc Access buffer: every announcement is logged into a
# ring, and the player can review it without stopping the game. Comma = older,
# Period = newer, Shift+Comma = oldest, Shift+Period = newest. Newest is index 0.
const _BUF_MAX := 40
var _buf: Array = []
var _buf_cursor: int = -1

func _buffer_add(text: String) -> void:
	if text == "": return
	_buf.push_front(text)
	while _buf.size() > _BUF_MAX: _buf.pop_back()
	_buf_cursor = -1   # a new entry re-anchors review to the newest

func _buffer_walk(direction: int) -> void:
	# direction +1 = toward older, -1 = toward newer.
	if _buf.is_empty():
		_speak_raw("History is empty.", true); return
	var cur = _buf_cursor
	if cur < 0:
		cur = 0   # first press lands on the newest entry
	else:
		var nxt = cur + direction
		if nxt < 0:
			_speak_raw("Newest. " + str(_buf[0]), true); return
		if nxt >= _buf.size():
			_speak_raw("Oldest. " + str(_buf[_buf.size() - 1]), true); return
		cur = nxt
	_buf_cursor = cur
	_speak_raw(str(_buf[cur]), true)

func _buffer_jump(newest: bool) -> void:
	if _buf.is_empty():
		_speak_raw("History is empty.", true); return
	if newest:
		_buf_cursor = 0
		_speak_raw("Newest. " + str(_buf[0]), true)
	else:
		_buf_cursor = _buf.size() - 1
		_speak_raw("Oldest. " + str(_buf[_buf_cursor]), true)

# === GAME'S OWN ITEM DESCRIPTION (Space) ===
# Keyboard focus never sets the game's mouse-driven activeParent, so its
# description panel never shows for us. Resolve the focused desk slot (or held
# item) to its PickupIndicator and read the game's exact itemName + itemDescription.
func _focused_item_game_desc() -> String:
	var rm = _find_round_manager()
	if rm == null: return ""
	var im = rm.itemManager
	if im == null: return ""
	# Holding a freshly-drawn item.
	if str(im.heldItemName) != "" and im.activeItem != null and is_instance_valid(im.activeItem):
		var d = _pickup_desc(im.activeItem)
		if d != "": return d
	# Combat: the focused desk slot -> the player item sitting in it.
	var focused = get_viewport().gui_get_focus_owner()
	if focused != null and rm.deskUI_grids != null:
		var gi = rm.deskUI_grids.find(focused)
		if gi != -1 and im.items_dynamicInteractionArray != null:
			for ib in im.items_dynamicInteractionArray:
				if ib != null and is_instance_valid(ib) and ib.isPlayerSide and ib.itemGridIndex == gi:
					var d = _pickup_desc(ib.get_parent())
					if d != "": return d
	return ""

func _pickup_desc(item_node) -> String:
	if item_node == null or not is_instance_valid(item_node): return ""
	for c in item_node.get_children():
		if "itemDescription" in c and "itemName" in c:
			# tr(): these fields hold LOCALIZATION KEYS ("CIGARETTE DESC"), not
			# display text — without tr() the reader speaks the raw key.
			var nm = tr(str(c.itemName)).strip_edges()
			var ds = tr(str(c.itemDescription)).strip_edges()
			if ds != "":
				return (nm + ". " + ds) if nm != "" else ds
	return ""

# The shotgun also carries the game's own itemName + itemDescription on an indicator
# node (like the items do), but it's never "held", so the held/desk paths can't reach
# it. Search the live scene for the node whose itemName mentions the shotgun and read
# its description so Space speaks the game's exact text.
func _shotgun_game_desc() -> String:
	return _find_desc_by_name(get_tree().root, "shotgun")

func _find_desc_by_name(node, needle: String) -> String:
	if node == null or not is_instance_valid(node): return ""
	if "itemDescription" in node and "itemName" in node:
		var nm = tr(str(node.itemName)).strip_edges()
		var ds = tr(str(node.itemDescription)).strip_edges()
		# Match on the raw key too, since needles like "shotgun" may only appear there.
		if ds != "" and (needle in nm.to_lower() or needle in str(node.itemName).to_lower()):
			return (nm + ". " + ds)
	for c in node.get_children():
		var r = _find_desc_by_name(c, needle)
		if r != "": return r
	return ""

# === HELP (F6) ===
func _announce_help() -> void:
	announce("Accessibility keys. F1 status. F2 repeat. F3 toggle the mod. F4 shell history. " +
		"F5 dealer's items. Space describe the focused item. H your health. Shift H dealer or " +
		"opponent health. R round number. T whose turn. A live rounds left. S blank rounds left. " +
		"V read yourself, F read opponents. Alt C reads an opponent's items on its own; " +
		"after F it reads that opponent's. " +
		"B jump to the shotgun, C jump to your item grid. " +
		"Number keys 1 through 8 use that item in your hand straight away. " +
		"Control L in a match reads everyone at the table with seats and health; " +
		"in the lobby screens it lists who is in a lobby. " +
		"Comma and period review the announcement history, shift comma and shift period jump to " +
		"oldest and newest. Tab steps out to free look and back. Backspace backs off the " +
		"shotgun, and cancels an adrenaline steal if you're stuck in one. " +
		"Control alt K opens the kick-player menu when you host a lobby. Invite friends opens " +
		"a spoken friend list. In both: up and down choose, Home and End jump to the ends, " +
		"Enter confirms, F2 repeats the entry, Backspace cancels. " +
		"F6 this help. F7 dump the screen to a file for the developer.", true, false)

func _find_round_manager():
	# Search for RoundManager in the scene tree
	var nodes = get_tree().get_nodes_in_group("round_manager")
	if nodes.size() > 0:
		return nodes[0]
	# Fallback: search by class name
	return _find_node_by_class(get_tree().root, "RoundManager")

func _find_node_by_class(node: Node, class_name_str: String):
	if _node_is(node, class_name_str):
		return node
	for child in node.get_children():
		var result = _find_node_by_class(child, class_name_str)
		if result:
			return result
	return null
