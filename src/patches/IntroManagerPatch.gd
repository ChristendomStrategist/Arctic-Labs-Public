# IntroManagerPatch.gd — patch for res://scripts/IntroManager.gd
#
# Four insertion points, all Pattern A (trailing addition) — each announce is
# the LAST statement of its function:
# - MainBathroomStart(): coroutine -> await super.
# - Interaction_PillBottle(): coroutine -> await super.
# - Interaction_BackroomDoor(): NOT a coroutine (no `await` in its vanilla
#   body) -> plain super call, no await.
# - Interaction_BathroomDoor(): coroutine -> await super.
extends "res://scripts/IntroManager.gd"

func MainBathroomStart():
	await super.MainBathroomStart()
	# ACCESSIBILITY: Announce bathroom location and guidance
	_announce_location("Bathroom. Click the door ahead to exit.")

func Interaction_PillBottle():
	await super.Interaction_PillBottle()
	# ACCESSIBILITY: Announce pill choice
	_announce_location("Endless mode. Take the pill to enter endless mode, or refuse to play normal game. Use arrow keys and Enter to choose.")

func Interaction_BackroomDoor():
	super.Interaction_BackroomDoor()
	# ACCESSIBILITY: Announce entering game room
	_announce_location("Entering the game room.")

func Interaction_BathroomDoor():
	await super.Interaction_BathroomDoor()
	# ACCESSIBILITY: Announce hallway and guidance
	_announce_location("Hallway. Click the door ahead to enter the game room.")

# === ACCESSIBILITY ===
func _get_accessibility_manager():
	return get_node_or_null("/root/AccessibilityManager")

func _announce_location(text: String):
	var am = _get_accessibility_manager()
	if am:
		am.announce(text)
