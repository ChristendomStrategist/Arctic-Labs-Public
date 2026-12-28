# RoundManagerPatch.gd — patch for res://scripts/RoundManager.gd
#
# The most involved of the Phase 1 reference conversions: 7 insertion points
# across 7 different functions, each handled with the technique that fits it.
# See CONVENTIONS.md for the named pattern classification (A/B/C/D/E/F)
# referenced in the comments below.
extends "res://scripts/RoundManager.gd"

# --- _process(delta): Pattern A (trailing addition) -------------------------
# Original insertion just appended a call at the very end of _process(). Pure
# Postfix. _process() is a per-frame engine callback and is never async in
# GDScript, so no `await` is needed on the super call.
func _process(delta):
	super._process(delta)
	_a11y_watch_dealer_heal()

# --- RoundIndicator(): Pattern C (member state, unmutated before insertion) -
# Original insertion reads playerData.currentBatchIndex, roundArray[currentRound]
# and health_opponent partway through this coroutine (after two awaits).
# Nothing before that point in the function mutates any of those three
# members, so reading them in a Prefix (before calling super at all) gives
# identical values. Trade-off: the round announcement now fires immediately
# instead of ~1.6s into the round-indicator animation — acceptable (faster
# feedback, same content).
func RoundIndicator():
	_announce_round_start()
	await super.RoundIndicator()

# --- BeginPlayerTurn(): Pattern E (branch-mirrored Prefix), with care -------
# Two independent original insertions live in this function:
#   1. Two handcuffs announcements, one per branch of
#      `if (playerAboutToBreakFree == false): ... else: ...` inside
#      `if (playerCuffed):`. Each announcement's content depends only on
#      literal branch identity, not on anything mutated earlier in the
#      function — safe to mirror as a Prefix `if/else`.
#   2. A "your turn" announcement right before this function's own trailing
#      call to SetupDeskUI() — which the original ONLY reaches when the
#      cuffed-and-not-breaking-free path does NOT early-return
#      (`if (returning): return`). `returning` is function-local and can't be
#      read from outside, but it's a pure boolean over playerCuffed /
#      playerAboutToBreakFree — both unmutated before this point — so the
#      same predicate is replicated here (a read-only boolean check, not
#      duplicated side-effecting logic) to decide whether to fire it.
# Ordering matters: original fires the handcuffs announcement (if any) BEFORE
# the turn announcement (which comes later, at the function's tail) — this
# patch fires them in the same relative order.
func BeginPlayerTurn():
	if playerCuffed:
		if not playerAboutToBreakFree:
			_a11y_announce_handcuffs("player", false)
		else:
			_a11y_announce_handcuffs_break("player")

	var _will_reach_desk_setup = not (playerCuffed and not playerAboutToBreakFree)
	if _will_reach_desk_setup:
		_a11y_announce_player_turn()

	# BeginPlayerTurn() awaits internally — must await the super call.
	await super.BeginPlayerTurn()

# --- SetupDeskUI(): Pattern A (trailing addition) ---------------------------
# Original insertion is the last thing in the function, after
# `controller.previousFocus = deskUI_shotgun`. Pure Postfix. No awaits in the
# original body, so no `await` needed here either. NOTE: SetupDeskUI() is
# also called directly from ItemInteraction.gd (roundManager.SetupDeskUI()),
# so this announcement intentionally fires on every call, not just from
# BeginPlayerTurn() — matching the original's placement inside SetupDeskUI()
# itself rather than inside its caller.
func SetupDeskUI():
	super.SetupDeskUI()
	_a11y_desk_active = true
	var _am_desk = _get_accessibility_manager()
	if _am_desk:
		_am_desk.announce("Shotgun. Arrow keys for your items. Enter to use.")

# --- ClearDeskUI(includingParent): Pattern B/A (order-independent) ---------
# Original insertion sets `_a11y_desk_active = false` as the FIRST statement,
# but nothing else in the function reads or is read by that flag, so Prefix
# vs Postfix are equivalent here. Using Postfix for consistency with the
# SetupDeskUI() pairing above.
func ClearDeskUI(includingParent: bool):
	super.ClearDeskUI(includingParent)
	_a11y_desk_active = false

# --- OutOfHealth(who): Pattern E (branch-mirrored Prefix) -------------------
# Both branches' announcements depend only on the `who` parameter (already
# known at function entry), not on anything the branches themselves mutate.
func OutOfHealth(who: String):
	if who == "player":
		_a11y_announce_game_over(false)
	else:
		_a11y_announce_game_over(true)
	# The dealer branch awaits internally — await the super call.
	await super.OutOfHealth(who)

# --- EndMainBatch(): Pattern D (Postfix + re-check final state) ------------
# The original insertion is deep inside this coroutine, gated behind
# `playerData.currentBatchIndex == 3 and not endless`, and
# playerData.currentBatchIndex is INCREMENTED by this same function right at
# its own start (`playerData.currentBatchIndex += 1`) — so unlike the Pattern
# C cases above, reading it in a Prefix (before super runs) would read the
# PRE-increment value and get the win-check wrong. Rather than replicating
# the "+= 1" prediction, this uses a genuine Postfix: let the whole original
# function run first (including the increment and the early `return` inside
# its own `if (endless): ... return` branch), then re-check the same two
# fields afterward — both are stable (nothing later in the function, or
# after it returns, changes them back) so the check is accurate no matter
# which internal path was taken.
# Trade-off: the "You beat the Dealer" announcement now fires AFTER
# brief.MainRoutine() has already been called (that call is fire-and-forget,
# not awaited, in the original), instead of immediately before it. Content is
# unchanged; only a sub-second reordering relative to the briefcase-summary
# screen opening.
func EndMainBatch():
	await super.EndMainBatch()

	if playerData.currentBatchIndex == 3 and not endless:
		var _am_win = _get_accessibility_manager()
		if _am_win:
			_am_win.announce("You beat the Dealer. You win!")

# === ACCESSIBILITY HELPER FUNCTIONS (all new, no vanilla equivalents) ======
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _a11y_announce_player_turn():
	var am = _get_accessibility_manager()
	if am: am.announce_player_turn()

func _a11y_announce_dealer_turn():
	var am = _get_accessibility_manager()
	if am: am.announce_dealer_turn()

func _a11y_announce_handcuffs(who: String, used: bool):
	var am = _get_accessibility_manager()
	if am:
		if used:
			am.announce_handcuffs_used(who)
		else:
			am.announce("You are handcuffed. Skipping turn.")

func _a11y_announce_handcuffs_break(who: String):
	var am = _get_accessibility_manager()
	if am: am.announce_handcuffs_break(who)

func _a11y_announce_game_over(player_won: bool):
	var am = _get_accessibility_manager()
	if am: am.announce_game_over(player_won)

func _announce_round_start():
	var am = _get_accessibility_manager()
	if am:
		# The real round number is the batch index (0,1,2 -> "Round 1..3"), bumped in
		# EndMainBatch. roundArray[0].indicatorNumber is only a 3D-indicator slot and
		# never tracks progression, so the old code read the wrong number every round.
		var round_num = playerData.currentBatchIndex + 1
		var health = roundArray[currentRound].startingHealth
		am.announce("Round " + str(round_num) + ". " + str(health) + " health each.")
		# Fresh shell casings each round — clear the F4 eject history.
		am.reset_shell_history()
	# Re-baseline the dealer-heal watcher so the new round's full-health reset is
	# not misread as a heal.
	_a11y_last_dealer_hp = health_opponent

# ACCESSIBILITY: announce dealer healing — the one combat event the original mod
# never tracked (README known issue). Watch the dealer's health for a small
# upward tick (cigarette = +1, medicine = +2). The big jump at a new round is
# excluded because _announce_round_start re-baselines _a11y_last_dealer_hp.
var _a11y_last_dealer_hp := -1
func _a11y_watch_dealer_heal():
	if _a11y_last_dealer_hp < 0:
		_a11y_last_dealer_hp = health_opponent
		return
	if health_opponent > _a11y_last_dealer_hp:
		var gained = health_opponent - _a11y_last_dealer_hp
		if gained >= 1 and gained <= 2:
			var am = _get_accessibility_manager()
			if am:
				am.announce("Dealer healed " + str(gained) + ". Dealer at " + str(health_opponent) + " health.")
	_a11y_last_dealer_hp = health_opponent

# === ACCESSIBILITY: player-turn desk navigation (#1) ===
# On your turn the shotgun + your placed item slots are normally walked by Godot's
# built-in focus, which makes you "mash" arrows. While the desk is up we drive
# focus manually through the shotgun and ONLY the slots that hold an item, reading
# each. Enter still activates whatever is focused, exactly as before. Gated on
# _a11y_desk_active so it never touches the other combat screens.
# NOTE: vanilla RoundManager.gd has no _input() of its own — this is a brand
# new method, not an override, so there's nothing to call super into.
var _a11y_desk_active := false

func _input(event):
	if not _a11y_desk_active: return
	var dir = 0
	if event.is_action_pressed("ui_down") or event.is_action_pressed("ui_right"): dir = 1
	elif event.is_action_pressed("ui_up") or event.is_action_pressed("ui_left"): dir = -1
	if dir != 0:
		_a11y_desk_move(dir)
		get_viewport().set_input_as_handled()

func _a11y_desk_list() -> Array:
	var out = [deskUI_shotgun]
	if currentRound < roundArray.size() and roundArray[currentRound].usingItems:
		for i in range(deskUI_grids.size()):
			if _a11y_desk_item(i) != "":
				out.append(deskUI_grids[i])
	return out

func _a11y_desk_item(grid_index: int) -> String:
	if itemManager == null or itemManager.items_dynamicInteractionArray == null: return ""
	for ib in itemManager.items_dynamicInteractionArray:
		if ib != null and is_instance_valid(ib) and ib.isPlayerSide and ib.itemGridIndex == grid_index:
			return str(ib.itemName)
	return ""

func _a11y_desk_move(dir):
	var list = _a11y_desk_list()
	var n = list.size()
	if n == 0: return
	var cur = get_viewport().gui_get_focus_owner()
	var idx = list.find(cur)
	if idx == -1:
		idx = 0
	else:
		idx = clampi(idx + dir, 0, n - 1)  # no wrap: stop at shotgun / last item
	var target = list[idx]
	if target != null and is_instance_valid(target):
		target.grab_focus()
		controller.previousFocus = target
		_a11y_desk_say(target)

func _a11y_desk_say(target):
	var am = _get_accessibility_manager()
	if am == null: return
	if target == deskUI_shotgun:
		am.announce("Shotgun", true, false)
		return
	var gi = deskUI_grids.find(target)
	var it = _a11y_desk_item(gi) if gi != -1 else ""
	if it != "":
		am.announce(it.replace("_", " ").capitalize(), true, false)
	else:
		am.announce("Item slot", true, false)
