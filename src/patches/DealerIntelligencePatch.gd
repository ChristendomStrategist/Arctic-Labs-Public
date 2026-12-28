# DealerIntelligencePatch.gd — patch for res://scripts/DealerIntelligence.gd
#
# Four insertion points across three functions:
#
# 1. BeginDealerTurn(): announce is the FIRST statement -> Pattern B (Prefix).
#    Coroutine internally (DealerChoice() call chain awaits elsewhere, though
#    BeginDealerTurn itself has no direct `await`) — kept as a plain call
#    since the vanilla function has no `await` in its own body; DealerChoice()
#    is fire-and-forget from here in vanilla too.
#
# 2. DealerChoice(): TWO insertions, both deep inside a ~200-line recursive
#    coroutine, and neither can be safely Prefixed or Postfixed:
#      - The "beer" branch reads shellSpawner.sequenceArray[0] inside a `for`
#        loop with per-item `break`s (Pattern C candidate on its own — nothing
#        mutates sequenceArray[0] before this specific branch fires), BUT
#        knowing WHETHER the beer branch fires at all requires knowing the
#        outcome of the whole item-selection loop.
#      - The "dealerWantsToUse != ''" announce needs the FINAL value of
#        dealerWantsToUse — a local that can be re-assigned by a LATER
#        CoinFlip()-gated block (RNG) after the item-selection loop finishes.
#        This is squarely Pattern D territory (local mutated by a stateful/
#        nondeterministic call before the read point) with no member escape
#        hatch: dealerWantsToUse has no persisted member equivalent.
#    A genuine Postfix is not viable either: DealerChoice() recurses on
#    itself for chained item uses (`DealerChoice(); return` at the tail), so
#    `await super.DealerChoice()` wouldn't return until the ENTIRE dealer
#    turn (every chained item use) had already resolved — far too late to
#    attribute an announcement to a specific item. And no Pattern-F retarget
#    helper exists: the eventual `hands.PickupItemFromTable(dealerWantsToUse)`
#    call belongs to a DIFFERENT script (HandManager, already patched in
#    Phase 1 with its own generic "Dealer uses X" announce) that this file
#    can't override.
#    Resolution: full-body override of DealerChoice(), NOT calling super —
#    a verbatim copy of vanilla (confirmed against vanilla_baseline) with the
#    two accessibility blocks inserted at their exact original points. No
#    double RNG draw (CoinFlip(), the burner-phone randi_range(), and the
#    item-selection loop each still run exactly once). Recursive self-calls
#    inside this override resolve to this SAME patched version (GDScript
#    virtual dispatch, CONVENTIONS.md #8), so chained item uses each get
#    their own correct announcement too.
#
# 3. Shoot(who): TWO insertions, both effectively at the top of the function,
#    reading only the `who` parameter and `shellSpawner.sequenceArray[0]`
#    (a member untouched by anything earlier in the function — the original
#    computes an equivalent local, `currentRoundInChamber`, as literally the
#    first statement). Pattern C, hoisted to a Prefix. Shoot() is a coroutine
#    (awaits inside the match branches) -> `await super.Shoot(who)`.
extends "res://scripts/DealerIntelligence.gd"

func BeginDealerTurn():
	# ACCESSIBILITY: Announce dealer's turn
	var am = get_node_or_null("/root/AccessibilityManager")
	if am: am.announce_dealer_turn()
	super.BeginDealerTurn()

func Shoot(who: String):
	# ACCESSIBILITY: Announce dealer's target before shooting
	_announce_dealer_aims(who)
	var _current_round_in_chamber = shellSpawner.sequenceArray[0]
	# ACCESSIBILITY (#3): the dealer is firing — log the ejected casing for F4 history.
	var _am_eject = _get_accessibility_manager()
	if _am_eject: _am_eject.record_ejected_shell("dealer", _current_round_in_chamber)
	# Shoot() awaits internally (animation timers) — must await the super call.
	await super.Shoot(who)

# --- DealerChoice(): full-body override, no super. See header comment. -----
func DealerChoice():
	var dealerWantsToUse = ""
	var dealerFinishedUsingItems = false
	var hasHandsaw = false
	var hasCigs = false
	if (roundManager.requestedWireCut):
		await(roundManager.defibCutter.CutWire(roundManager.wireToCut))
	if (shellSpawner.sequenceArray.size() == 0):
		roundManager.StartRound(true)
		return

	if (roundManager.endless && !dealerKnowsShell):
		dealerKnowsShell = FigureOutShell()
		if (dealerKnowsShell):
			if (roundManager.shellSpawner.sequenceArray[0] == "blank"):
				knownShell = "blank"
				dealerTarget = "self"
			else:
				knownShell = "live"
				dealerTarget = "player"

	if (roundManager.shellSpawner.sequenceArray.size() == 1):
		knownShell = shellSpawner.sequenceArray[0]
		if (shellSpawner.sequenceArray[0] == "live"): knownShell = "live"
		else: knownShell = "blank"
		if (knownShell == "live"): dealerTarget = "player"
		else: dealerTarget = "self"
		dealerKnowsShell = true
	for i in range(itemManager.itemArray_dealer.size()):
		if (itemManager.itemArray_dealer[i] == "cigarettes"):
			hasCigs = true
			break

	inv_playerside = []
	inv_dealerside = []
	itemManager.itemArray_dealer = []
	itemManager.itemArray_instances_dealer = []
	var usingAdrenaline = false
	var ch = itemManager.itemSpawnParent.get_children()
	for c in ch.size():
		if(ch[c].get_child(0) is PickupIndicator):
			var temp_interaction : InteractionBranch = ch[c].get_child(1)
			if (temp_interaction.itemName == "adrenaline" && !temp_interaction.isPlayerSide):
				usingAdrenaline = true
				adrenalineSetup	= true
	for c in ch.size():
		if(ch[c].get_child(0) is PickupIndicator):
			var temp_indicator : PickupIndicator = ch[c].get_child(0)
			var temp_interaction : InteractionBranch = ch[c].get_child(1)
			if (ch[c].transform.origin.z > 0): temp_indicator.whichSide = "right"
			else: temp_indicator.whichSide= "left"
			if (!temp_interaction.isPlayerSide):
				inv_dealerside.append(temp_interaction.itemName)
				itemManager.itemArray_dealer.append(temp_interaction.itemName)
				itemManager.itemArray_instances_dealer.append(ch[c])
	for c in ch.size():
		if(ch[c].get_child(0) is PickupIndicator):
			var temp_indicator : PickupIndicator = ch[c].get_child(0)
			var temp_interaction : InteractionBranch = ch[c].get_child(1)
			if (ch[c].transform.origin.z > 0): temp_indicator.whichSide = "right"
			else: temp_indicator.whichSide= "left"
			if (temp_interaction.isPlayerSide && usingAdrenaline):
				itemManager.itemArray_dealer.append(temp_interaction.itemName)
				itemManager.itemArray_instances_dealer.append(ch[c])
				inv_playerside.append(temp_interaction.itemName)

	for i in range(itemManager.itemArray_dealer.size()):
		if (itemManager.itemArray_dealer[i] == "magnifying glass" && !dealerKnowsShell && shellSpawner.sequenceArray.size() != 1):
			dealerWantsToUse = "magnifying glass"
			if (shellSpawner.sequenceArray[0] == "live"): knownShell = "live"
			else: knownShell = "blank"
			if (knownShell == "live"): dealerTarget = "player"
			else: dealerTarget = "self"
			dealerKnowsShell = true
			break
		if (itemManager.itemArray_dealer[i] == "cigarettes"):
			if (roundManager.health_opponent < roundManager.roundArray[0].startingHealth):
				dealerWantsToUse = "cigarettes"
				hasCigs = false
				break
		if (itemManager.itemArray_dealer[i] == "expired medicine" && roundManager.health_opponent < (roundManager.roundArray[0].startingHealth) && !hasCigs && !usingMedicine):
			if (roundManager.health_opponent != 1):
				dealerWantsToUse = "expired medicine"
				usingMedicine = true
				break
		if (itemManager.itemArray_dealer[i] == "beer" && knownShell != "live" && shellSpawner.sequenceArray.size() != 1):
			dealerWantsToUse = "beer"
			# ACCESSIBILITY (#2): announce the dealer's beer + the shell it ejects, and
			# log that casing for the F4 shell-history readout.
			var _ej = shellSpawner.sequenceArray[0] if shellSpawner.sequenceArray.size() > 0 else ""
			var _am_beer = _get_accessibility_manager()
			if _am_beer and _ej != "":
				_am_beer.announce("Dealer used beer. Ejected a " + _ej + " round.")
				_am_beer.record_ejected_shell("dealer", _ej)
			shellEject_dealer.FadeOutShell()
			if (roundManager.endless):
				dealerKnowsShell = false
				knownShell = ""
			break
		if (itemManager.itemArray_dealer[i] == "handcuffs" && roundManager.playerCuffed == false && shellSpawner.sequenceArray.size() != 1):
			dealerWantsToUse = "handcuffs"
			roundManager.playerCuffed = true
			break
		if (itemManager.itemArray_dealer[i] == "handsaw" && !roundManager.barrelSawedOff && knownShell == "live"):
			dealerWantsToUse = "handsaw"
			usingHandsaw = true
			roundManager.barrelSawedOff = true
			roundManager.currentShotgunDamage = 2
			break
		if (itemManager.itemArray_dealer[i] == "burner phone" && roundManager.shellSpawner.sequenceArray.size() > 2):
			var sequence  = roundManager.shellSpawner.sequenceArray
			var len = sequence.size()
			var randindex =  randi_range(1, len - 1)
			if(randindex == 8): randindex -= 1
			sequenceArray_knownShell[randindex] = true
			dealerWantsToUse = "burner phone"
			break
		if (itemManager.itemArray_dealer[i] == "inverter" && dealerKnowsShell && knownShell == "blank"):
			dealerWantsToUse = "inverter"
			knownShell = "live"
			dealerKnowsShell = true
			roundManager.shellSpawner.sequenceArray[0] = "live"
			dealerTarget = "player"
			break

	if (dealerWantsToUse == ""): mainLoopFinished = true
	for i in range(itemManager.itemArray_dealer.size()):
		if (itemManager.itemArray_dealer[i] == "handsaw"): hasHandsaw = true
	if (mainLoopFinished && !usingHandsaw && hasHandsaw && !roundManager.barrelSawedOff && knownShell != "blank"):
		var decision = CoinFlip()
		if (decision == 0): dealerTarget = "self"
		else:
			dealerUsedItem = true
			dealerTarget = "player"
			dealerWantsToUse = "handsaw"
			usingHandsaw = true
			roundManager.barrelSawedOff = true
			roundManager.currentShotgunDamage = 2

	if (dealerWantsToUse != ""):
		# ACCESSIBILITY (#2): tell the player which item the dealer is using.
		_a11y_announce_dealer_item(dealerWantsToUse)
		if (dealerHoldingShotgun):
			animator_shotgun.play("enemy put down shotgun")
			shellLoader.DealerHandsDropShotgun()
			dealerHoldingShotgun = false
			await get_tree().create_timer(.45, false).timeout
		dealerUsedItem = true
		if (roundManager.waitingForDealerReturn):
			await get_tree().create_timer(1.8, false).timeout
			roundManager.waitingForDealerReturn = false

		var returning = false

		if (dealerWantsToUse == "expired medicine"):
			var medicine_outcome = randf_range(0.0, 1.0)
			var dying
			if (medicine_outcome < .5): dying = false
			else: dying = true
			medicine.dealerDying = dying
			returning = true
		var amountArray : Array[AmountResource] = amounts.array_amounts
		for res in amountArray:
			if (dealerWantsToUse == res.itemName):
				res.amount_dealer -= 1
				break

		var stealingFromPlayer = true
		for i in range(inv_dealerside.size()):
			if (inv_dealerside[i] == dealerWantsToUse): stealingFromPlayer = false
		var subtracting = true
		var temp_stealing = false
		for i in range(itemManager.itemArray_instances_dealer.size()):
			if (itemManager.itemArray_instances_dealer[i].get_child(1).itemName == dealerWantsToUse && itemManager.itemArray_instances_dealer[i].get_child(1).isPlayerSide && dealerWantsToUse != "adrenaline" && adrenalineSetup && stealingFromPlayer):
				temp_stealing = true
				await(hands.PickupItemFromTable("adrenaline"))
				itemManager.numberOfItemsGrabbed_enemy -= 1
				subtracting = false
				adrenalineSetup = false
				break

		if (temp_stealing): hands.stealing = true
		await(hands.PickupItemFromTable(dealerWantsToUse))
		#if (dealerWantsToUse == "handcuffs"): await get_tree().create_timer(.8, false).timeout #additional delay for initial player handcuff check (continues outside animation)
		if (dealerWantsToUse == "cigarettes"): await get_tree().create_timer(1.1, false).timeout #additional delay for health update routine (called in aninator. continues outside animation)
		itemManager.itemArray_dealer.erase(dealerWantsToUse)
		if (subtracting): itemManager.numberOfItemsGrabbed_enemy -= 1

		if (returning): return

		DealerChoice()
		return
	if (dealerWantsToUse == ""): dealerFinishedUsingItems = true
	if (roundManager.waitingForDealerReturn):
		await get_tree().create_timer(1.8, false).timeout
	if (!dealerHoldingShotgun && dealerFinishedUsingItems):
		GrabShotgun()
		await get_tree().create_timer(1.4 + .5 - 1, false).timeout
	await get_tree().create_timer(1, false).timeout
	if (dealerTarget == ""): ChooseWhoToShootRandomly()
	else: Shoot(dealerTarget)
	dealerTarget = ""
	knownShell = ""
	dealerKnowsShell = false
	pass

# === ACCESSIBILITY HELPER FUNCTIONS ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_dealer_aims(who: String):
	var am = _get_accessibility_manager()
	if am:
		if who == "self":
			am.announce("Dealer aims at themselves")
		else:
			am.announce("Dealer aims at you")

# ACCESSIBILITY (#2): announce the dealer using an item. Beer is announced at its
# branch (where the ejected shell can still be read); cigarettes / expired medicine
# heals are announced by RoundManager's dealer-heal watcher, so they are skipped here.
func _a11y_announce_dealer_item(item: String) -> void:
	var am = _get_accessibility_manager()
	if not am: return
	match item:
		"handsaw": am.announce("Dealer used handsaw. Next shot deals double damage.")
		"handcuffs": am.announce("Dealer used handcuffs on you. You skip your next turn.")
		"inverter": am.announce("Dealer used inverter. Current shell flipped.")
		"magnifying glass": am.announce("Dealer used magnifying glass.")
		"burner phone": am.announce("Dealer used burner phone.")
		"adrenaline": am.announce("Dealer used adrenaline to steal an item.")
