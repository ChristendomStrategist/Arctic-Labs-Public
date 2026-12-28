# MP_ShotgunInteractionPatch.gd — patch for
# res://multiplayer/scripts/user scripts/MP_ShotgunInteraction.gd
#
# Real vanilla location confirmed under vanilla_baseline/multiplayer/scripts/
# user scripts/MP_ShotgunInteraction.gd (class_name MP_ShotgunInteraction).
extends "res://multiplayer/scripts/user scripts/MP_ShotgunInteraction.gd"

# --- SetTargetControllerPrompts(state): Pattern A (trailing, condition ------
# re-checked) -----------------------------------------------------------
# Original insertion is the last statement of the `if state:` branch. `state`
# is an unmutated parameter, so re-checking it after calling super correctly
# gates the announce to only that branch. No awaits in the original body.
func SetTargetControllerPrompts(state: bool):
	super.SetTargetControllerPrompts(state)
	if state:
		var _am = get_node_or_null("/root/AccessibilityManager")
		if _am: _am.announce("Choose your target. Press Enter to shoot yourself, or aim at an opponent.", true, false)

# --- ReceivePacket_Shoot(packet_dictionary): Pattern C (member/param -------
# state unmutated before insertion, hoisted to Prefix) ----------------------
# The insertion reads only packet_dictionary.shooter_socket_self/target
# (param fields) plus properties.socket_number/is_active — none mutated by
# anything earlier in the function. _announce_mp_shooting() does its own
# "only the shooter's instance announces" gate internally. No awaits in
# ReceivePacket_Shoot()'s own body (Shoot_FirstPerson/ThirdPerson are called
# without await in vanilla too), so no await needed on the super call.
func ReceivePacket_Shoot(packet_dictionary: Dictionary = {}):
	_announce_mp_shooting(packet_dictionary)
	super.ReceivePacket_Shoot(packet_dictionary)

# --- ShootingOutcome(): full reimplementation (announce needs a value -------
# produced by mutation mid-loop, and downstream calls in the same function
# could mutate it again) -----------------------------------------------
# The live-shot announcement needs `instance.health_current` AFTER this
# function's own damage subtraction/clamp but BEFORE `instance.death.
# DeathRequest(dir)` runs (which may itself revive/reset health) — so it must
# be read at exactly that mid-loop point, not reconstructed from a Prefix
# (health_current is mutated earlier in the SAME iteration, Pattern D) nor
# safely from a Postfix (DeathRequest() could mutate it again before control
# returns to this override). The whole function is reproduced verbatim, with
# the two accessibility calls inserted exactly where the diff places them
# (once per dead-shot instance in the live-shell loop; once, unconditionally,
# for the blank case). ShootingOutcome() awaits once at the very top
# (`await get_tree().create_timer(.1, ...)`) and nowhere else — reproduced as
# a coroutine the same way.
func ShootingOutcome():
	await get_tree().create_timer(.1, false).timeout
	var current_shell = intermediary.game_state.MAIN_shooter_shell
	if intermediary.game_state.MAIN_sequence_length_on_outcome == 1: for property in intermediary.instance_handler.instance_property_array: property.running_fast_revival = true

	if current_shell == "live":
		PlaySound_LiveFire()
		anim_light_muzzle.play("flash")
		MuzzleFlashPlane()
		intermediary.anim_pp_muzzle_flash.play("pp muzzle flash")
		if !properties.is_active: anim_recoil_thirdperson.play("recoil third person")
		else: anim_recoil_firstperson.play("recoil first person")
		if properties.is_active: cam_shaker.Shake()
		for property in properties.intermediary.instance_handler.instance_property_array:
			if property.socket_number == active_shooter_socket_target:
				property.cam_shaker.Shake()
				break
		anim_muzzle_cone.play("flash cone")
		SmokeParticles()
		BloodParticles()
	else: PlaySound_BlankFire()

	if current_shell == "live":
		properties.stat_damage_dealt += active_shooter_shotgun_damage
	if current_shell == "live" && active_shooter_socket_target == active_shooter_socket_self:
		properties.stat_number_of_times_shot_self_with_live += 1

	if current_shell == "live" && active_shooter_socket_target == active_shooter_socket_self:
		if properties.is_active:
			animator_shotgun.play("RESET")
			properties.oscillator_manager.LerpToOriginal("shotgun")
			ShotgunBarrel_Grow()
		else:
			animator_shotgun_thirdperson.play("user shoot self transition_live thirdperson")
			FailsafeAfterSelfShot()
	if current_shell == "blank" && active_shooter_socket_target == active_shooter_socket_self:
		if properties.is_active:
			PlaySound_ShotgunFoley(true, "transition")
			animator_shotgun.play("user shoot self transition_blank")
		else:
			PlaySound_ShotgunFoley(false, "transition")
			animator_shotgun_thirdperson.play("user shoot self transition_blank thirdperson")

	if current_shell == "live":
		for instance in intermediary.instance_handler.instance_property_array:
			if instance.socket_number == active_shooter_socket_target:
				print("death request on instance: ", instance.user_name)
				instance.health_current -= active_shooter_shotgun_damage
				if instance.health_current < 0:
					instance.health_current = 0
				# ACCESSIBILITY: Announce shot result
				_announce_mp_shot_result(true, active_shooter_socket_target, instance.health_current)
				var dir = GetDirection(instance.socket_number, active_shooter_socket_self)
				instance.death.DeathRequest(dir)
	else:
		# ACCESSIBILITY: Announce blank result
		_announce_mp_shot_result(false, active_shooter_socket_target, 0)

	RemoveFirstShellFromSequence()

	CheckIfFinalShot()

# === ACCESSIBILITY (all new) ================================================
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _get_player_name_by_socket(socket: int) -> String:
	for prop in intermediary.instance_handler.instance_property_array:
		if prop.socket_number == socket:
			if prop.user_name != "":
				return prop.user_name
			else:
				return "Player " + str(socket + 1)
	return "Player " + str(socket + 1)

func _announce_mp_shooting(packet: Dictionary):
	var am = _get_accessibility_manager()
	if am == null:
		return

	var shooter_socket = packet.shooter_socket_self
	# Every player's mirrored MP_ShotgunInteraction instance receives this packet, so
	# without a gate the line was spoken 2-3 times per shot ("yael_g shoots you" twice
	# in the logs). Announce only on the SHOOTER's instance — exactly one per client.
	if int(shooter_socket) != int(properties.socket_number):
		return
	var target_socket = packet.shooter_socket_target
	var shooter_name = _get_player_name_by_socket(shooter_socket)
	var target_name = _get_player_name_by_socket(target_socket)

	var announcement = ""
	if properties.is_active and shooter_socket == properties.socket_number:
		# This player is shooting
		if target_socket == shooter_socket:
			announcement = "You shoot yourself."
		else:
			announcement = "You shoot " + target_name + "."
	else:
		# Another player is shooting
		if target_socket == shooter_socket:
			announcement = shooter_name + " shoots themselves."
		else:
			announcement = shooter_name + " shoots " + target_name + "."

	am.announce(announcement, false)

func _announce_mp_shot_result(was_live: bool, target_socket: int, health_remaining: int):
	var am = _get_accessibility_manager()
	if am == null:
		return

	var target_name = _get_player_name_by_socket(target_socket)
	var is_self = properties.is_active and target_socket == properties.socket_number

	var announcement = ""
	if was_live:
		if is_self:
			announcement = "Bang! You took damage. " + str(health_remaining) + " health remaining."
		else:
			announcement = "Bang! " + target_name + " hit. " + str(health_remaining) + " health remaining."
	else:
		announcement = "Click. Blank round."

	am.announce(announcement, true)

	# ACCESSIBILITY: record the ejected shell so F4 history works in multiplayer too.
	# From the LOCAL player's view: shots you fired go in your bucket, everyone else's
	# in the opponent bucket. Fires here because this is the vetted once-per-shot point.
	var fired_by_me = properties.is_active and active_shooter_socket_self == properties.socket_number
	am.record_ejected_shell("player" if fired_by_me else "dealer", "live" if was_live else "blank")
