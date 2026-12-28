# PatchLoader.gd — the windowless hook loader for Buckshot Access.
#
# This replaces AccessibilityManager.gd as the thing GlobalVariables.gd
# bootstraps directly (see GlobalVariables.gd's _load_accessibility_manager()).
# It is the ONLY new entry point; everything else the mod needs is either
# AccessibilityManager.gd itself (100% new, untouched by this file) or one of
# the *Patch.gd files registered in the two dictionaries below.
#
# What it does, in order:
#   1. Instantiates AccessibilityManager exactly the way GlobalVariables.gd's
#      old _load_accessibility_manager() did (load script -> Node.new() ->
#      set_script() -> add_child deferred onto the tree root).
#   2. Connects to SceneTree.node_added.
#   3. On every node added to the tree, checks whether the node's CURRENT
#      script's resource_path matches a key in the merged patch registry. If
#      so, and the node hasn't already been patched, swaps in the patch
#      script with node.set_script() and logs it.
#
# Full authoring guide, the insertion-pattern classification framework, and
# the vanilla MP folder-structure gotcha: src/patches/CONVENTIONS.md.
# Empirically-confirmed timing details for why this works are also there
# under "Phase 1 pilot findings".
extends Node

# ---------------------------------------------------------------------------
# REGISTRY — vanilla res:// path -> patch script res:// path.
#
# Two separate dictionaries so the two Phase 2 agents (SP / MP) never touch
# the same lines of this file. Add new entries at the marked spot in YOUR
# dictionary only; don't reorder or reformat the other one.
# ---------------------------------------------------------------------------

# Single-player patches. Phase 1 established the pattern with these 6 entries;
# Phase 2 Agent A adds the rest of the single-player conversions below.
const SP_PATCHES := {
	"res://scripts/ShellSpawner.gd": "res://patches/ShellSpawnerPatch.gd",
	"res://scripts/ItemManager.gd": "res://patches/ItemManagerPatch.gd",
	"res://scripts/ItemInteraction.gd": "res://patches/ItemInteractionPatch.gd",
	"res://scripts/RoundManager.gd": "res://patches/RoundManagerPatch.gd",
	"res://scripts/ShotgunShooting.gd": "res://patches/ShotgunShootingPatch.gd",
	"res://scripts/HandManager.gd": "res://patches/HandManagerPatch.gd",

	# --- Phase 2 Agent A: add remaining single-player entries BELOW this line ---
	"res://scripts/BurnerPhone.gd": "res://patches/BurnerPhonePatch.gd",
	"res://scripts/ButtonClass.gd": "res://patches/ButtonClassPatch.gd",
	"res://scripts/ButtonClass_Main.gd": "res://patches/ButtonClass_MainPatch.gd",
	"res://scripts/ControllerManager.gd": "res://patches/ControllerManagerPatch.gd",
	"res://scripts/CrtManager.gd": "res://patches/CrtManagerPatch.gd",
	"res://scripts/DealerIntelligence.gd": "res://patches/DealerIntelligencePatch.gd",
	"res://scripts/DialogueManager.gd": "res://patches/DialogueManagerPatch.gd",
	"res://scripts/HeavenManager.gd": "res://patches/HeavenManagerPatch.gd",
	"res://scripts/InteractionManager.gd": "res://patches/InteractionManagerPatch.gd",
	"res://scripts/IntroManager.gd": "res://patches/IntroManagerPatch.gd",
	"res://scripts/LeaderboardManager.gd": "res://patches/LeaderboardManagerPatch.gd",
	"res://scripts/MedicineManager.gd": "res://patches/MedicineManagerPatch.gd",
	"res://scripts/MenuManager.gd": "res://patches/MenuManagerPatch.gd",
	"res://scripts/OptionsManager.gd": "res://patches/OptionsManagerPatch.gd",
	"res://scripts/SignatureManager.gd": "res://patches/SignatureManagerPatch.gd",
}

# Multiplayer patches (Phase 2 Agent B).
#
# IMPORTANT — the original (key) paths here are NOT the same shape as this
# repo's src/multiplayer/scripts/MP_*.gd layout. The real PCK nests MP
# scripts under two subfolders with SPACES in their names:
#   res://multiplayer/scripts/global scripts/MP_Whatever.gd
#   res://multiplayer/scripts/user scripts/MP_Whatever.gd
# (confirmed against vanilla_baseline/multiplayer/scripts/{global scripts,user
# scripts}/ — that extraction is ground truth, NOT src/multiplayer/scripts/'s
# flattened layout, which only exists for this repo's own source organization).
# A few files also exist directly under .../multiplayer/scripts/ with no
# subfolder (MP_ControllerManager.gd, MP_CursorManager.gd, MP_LobbyController.gd,
# MP_LobbyManager.gd, MP_PacketManager.gd) — check vanilla_baseline per file,
# don't assume. See CONVENTIONS.md for the full list and how to verify a path.
const MP_PATCHES := {
	# --- Phase 2 Agent B: add multiplayer entries BELOW this line ---
	"res://multiplayer/scripts/global scripts/MP_ButtonClass.gd": "res://multiplayer/patches/MP_ButtonClassPatch.gd",
	"res://multiplayer/scripts/global scripts/MP_ButtonClassMain.gd": "res://multiplayer/patches/MP_ButtonClassMainPatch.gd",
	"res://multiplayer/scripts/MP_ControllerManager.gd": "res://multiplayer/patches/MP_ControllerManagerPatch.gd",
	"res://multiplayer/scripts/user scripts/MP_ItemInteraction.gd": "res://multiplayer/patches/MP_ItemInteractionPatch.gd",
	"res://multiplayer/scripts/user scripts/MP_ItemManager.gd": "res://multiplayer/patches/MP_ItemManagerPatch.gd",
	"res://multiplayer/scripts/MP_LobbyManager.gd": "res://multiplayer/patches/MP_LobbyManagerPatch.gd",
	"res://multiplayer/scripts/global scripts/MP_LobbyUI.gd": "res://multiplayer/patches/MP_LobbyUIPatch.gd",
	"res://multiplayer/scripts/global scripts/MP_Matchmaking.gd": "res://multiplayer/patches/MP_MatchmakingPatch.gd",
	"res://multiplayer/scripts/global scripts/MP_Matchmaking_Result.gd": "res://multiplayer/patches/MP_Matchmaking_ResultPatch.gd",
	"res://multiplayer/scripts/global scripts/MP_OutroManager.gd": "res://multiplayer/patches/MP_OutroManagerPatch.gd",
	"res://multiplayer/scripts/global scripts/MP_RoundManager.gd": "res://multiplayer/patches/MP_RoundManagerPatch.gd",
	"res://multiplayer/scripts/user scripts/MP_ShotgunInteraction.gd": "res://multiplayer/patches/MP_ShotgunInteractionPatch.gd",
	"res://multiplayer/scripts/global scripts/MP_WinManager.gd": "res://multiplayer/patches/MP_WinManagerPatch.gd",
}

# Built once in _ready() by merging the two dictionaries above. Read-only
# after that; don't edit this directly.
var _all_patches := {}

# node.get_instance_id() -> true, for every node we've already swapped, so a
# node that re-enters the tree (or a signal that double-fires) never gets
# set_script() called on it twice.
var _patched_ids := {}

# Kept so patch-load log lines can be written into the SAME log file
# AccessibilityManager uses (user://accessibility_log.txt), in addition to
# print(), which lands in godot.log when the game's file logging is on.
var _am: Node = null

# Guard so install_hooks() is safe to call more than once (GlobalVariables calls
# it synchronously; _ready() calls it again as a fallback).
var _hooks_installed := false

# Connect the node_added hook. MUST be called SYNCHRONOUSLY, as early as
# possible — this is the whole ballgame for timing.
#
# Why it isn't just done in _ready(): GlobalVariables adds this node with
# call_deferred("add_child"), so _ready() doesn't run until the END of the
# current frame — by which time the menu scene has already been built and every
# one of its nodes has entered the tree UNHOOKED. That silently produced zero
# patches for all menu-scene scripts (MenuManager, ButtonClass_Main, ...) while
# still logging a cheerful "PatchLoader ready", because the log line that reads
# "PatchLoader added to scene tree" is printed right after the DEFERRED call is
# queued, not after the node actually enters the tree. Late-loading scenes
# (multiplayer) were patched fine, which is exactly why this looked like it
# worked. Connecting synchronously from GlobalVariables._ready() — which runs
# before the menu scene loads — is what makes the early scenes get hooked.
#
# The SceneTree is passed in because at the moment GlobalVariables calls this,
# PatchLoader is NOT yet in the tree, so get_tree() would return null here.
func install_hooks(tree: SceneTree) -> void:
	if _hooks_installed or tree == null:
		return
	_hooks_installed = true

	_all_patches = {}
	for k in SP_PATCHES.keys():
		_all_patches[k] = SP_PATCHES[k]
	for k in MP_PATCHES.keys():
		_all_patches[k] = MP_PATCHES[k]

	if not tree.node_added.is_connected(_on_node_added):
		tree.node_added.connect(_on_node_added)
	print("[Buckshot Access] PatchLoader hooks installed - watching for %d patch target(s)" % _all_patches.size())

	# Safety net for anything that entered the tree before we connected (other
	# autoloads, mainly). With the synchronous call above this should normally
	# find nothing; if it ever reports hits, that's a signal the bootstrap
	# ordering regressed and is worth investigating rather than ignoring.
	_sweep_existing(tree.root)

# Retroactively patch nodes already in the tree.
#
# IMPORTANT: these nodes have ALREADY had their vanilla _ready() dispatched, and
# we deliberately do NOT re-run it — three patches (ControllerManagerPatch,
# HeavenManagerPatch, MP_ControllerManagerPatch) override _ready(), and calling
# it again would re-run the vanilla body inside their super._ready(), risking
# double-connected signals. So a swept node gets its method overrides but not
# its patched _ready() side effects. Logged distinctly so it's visible.
func _sweep_existing(root: Node) -> void:
	var swept := 0
	for node in _walk(root):
		if _try_patch(node, true):
			swept += 1
	if swept > 0:
		print("[Buckshot Access] Retroactively patched %d node(s) already in tree" % swept)

func _walk(node: Node) -> Array:
	var out: Array = [node]
	for child in node.get_children():
		out.append_array(_walk(child))
	return out

func _ready() -> void:
	# Fallback only — normally GlobalVariables already called this synchronously.
	install_hooks(get_tree())
	_load_accessibility_manager()

# Identical pattern to GlobalVariables.gd's old _load_accessibility_manager():
# load() the script, make a bare Node, set_script(), add deferred to root.
# Kept here (instead of GlobalVariables.gd) since PatchLoader is now the
# single bootstrapped entry point.
func _load_accessibility_manager() -> void:
	print("Loading AccessibilityManager...")
	var script = load("res://scripts/AccessibilityManager.gd")
	if script:
		var am = Node.new()
		am.name = "AccessibilityManager"
		am.set_script(script)
		_am = am
		get_tree().root.call_deferred("add_child", am)
		print("AccessibilityManager added to scene tree")
	else:
		print("ERROR: Could not load AccessibilityManager.gd")

# Fires at TREE-ENTRY time for every node added anywhere in the tree, BEFORE
# Godot dispatches that node's _ready() (Godot defers _ready() until the
# whole branch has finished entering the tree; node_added fires synchronously
# per-node as each one enters). That ordering is what makes the swap-then-
# super._ready()-chain pattern in every *Patch.gd safe — confirmed empirically
# against the real game in the Phase 1 smoke test, see CONVENTIONS.md.
func _on_node_added(node: Node) -> void:
	_try_patch(node, false)

# Swap in the patch script for one node, if it's a registered target and hasn't
# been patched already. Returns true if a swap actually happened.
func _try_patch(node: Node, retroactive: bool) -> bool:
	var script = node.get_script()
	if script == null:
		return false
	var original_path: String = script.resource_path
	if original_path == "" or not _all_patches.has(original_path):
		return false
	var id := node.get_instance_id()
	if _patched_ids.has(id):
		return false
	_patched_ids[id] = true

	var patch_path: String = _all_patches[original_path]
	var patch_script = load(patch_path)
	if patch_script == null:
		push_error("[Buckshot Access] Could not load patch script: " + patch_path)
		return false

	# set_script() builds a FRESH script instance with default values, discarding
	# whatever the old one held. That must be undone on BOTH paths, for two different
	# reasons, or the node keeps working structurally while behaving as though it had
	# never been set up — and nothing errors at swap time to point at the cause:
	#
	#  * normal path (node_added, before _ready()): the scene has ALREADY applied this
	#    node's @export values by the time it enters the tree, so the swap wipes every
	#    scene-wired reference. This is what crashed multiplayer: mp_lobby's 96
	#    MP_ButtonClassMain buttons each lost `intermediary`, `interaction_manager`,
	#    `ui_element_to_affect` and the rest the instant they were patched, and the
	#    vanilla code behind them dereferences those without guarding.
	#  * retroactive path: vanilla's _ready() has additionally run and populated
	#    members (cached node refs, arrays, flags), which would be lost too.
	#
	# An earlier version of this function preserved properties only when retroactive,
	# which is exactly why the boot-time menu scripts looked fine while multiplayer —
	# loaded later, through the normal path — died.
	#
	# Safe on both paths because the patch `extends` the original, so every original
	# property still exists on the new script; a property the patch adds simply isn't
	# in the snapshot and keeps its own default.
	var saved := {}
	for p in node.get_property_list():
		if p.usage & PROPERTY_USAGE_SCRIPT_VARIABLE:
			saved[p.name] = node.get(p.name)

	node.set_script(patch_script)

	for k in saved.keys():
		node.set(k, saved[k])

	if retroactive:
		# Opt-in hook for patches whose _ready() override does accessibility setup
		# that the swap missed. Must contain ONLY the added behaviour, never
		# super._ready() — the vanilla _ready() has already run for this node.
		if node.has_method("_a11y_post_swap"):
			node._a11y_post_swap()

	var msg := "[Buckshot Access] Patched: " + original_path
	if retroactive:
		msg += " (retroactive)"
	print(msg)
	if _am and _am.has_method("_write_log"):
		_am._write_log(msg)
	return true
