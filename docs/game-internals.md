# How Access Dragon Pass finds its way around the game

King of Dragon Pass (Steam, v2.4.0) is a native C++ game built with the **Marmalade SDK**,
not Unity. There is no managed code to patch, so the Six Ages approach (BepInEx +
Harmony) does not apply. Everything below was recovered from the game binary and from
live memory; the addresses are for this exact build.

## Files

| File | What it is |
|---|---|
| `King of Dragon Pass.exe` | The Marmalade loader (window, input, file system, extensions). |
| `King of Dragon Pass.s86` | The game itself: a 32-bit PE DLL (preferred base 0x10000000, relocated at run time) with MSVC RTTI. Timestamp `0x63ECD541`. |
| `extensions\*.dll` | Marmalade extensions. The loader loads **every** DLL in this folder. |
| `KoDp\uiFiles\*.ui` | IwUI layouts, with the element names the mod uses. |
| `KoDp\Manual`, `KoDp\Text` | The HTML the game shows in its web view (manual, myths). |

## Getting in

The loader `LoadLibrary`s every DLL in `extensions\`. If the DLL exports `_IwMain`, it is
called as `int __cdecl _IwMain(void*)`; if it returns 0 the loader then looks for
`RegisterExt` and `FreeLibrary`s the DLL when that is missing.

`AccessDragonPassBoot.dll` is a tiny ilasm-built .NET assembly whose `_IwMain` is a real
unmanaged export (`.vtfixup` + `.export`). The call starts the CLR and loads
`AccessDragonPass\AccessDragonPass.Core.dll`, whose `Entry.Start` pins the boot DLL (so the
`FreeLibrary` is harmless), sets up logging and Tolk, and starts the mod's own thread.

## Threads and the safe point

- The game runs on the loader's main thread **inside a fiber with a 128 KB stack**.
  No managed code may ever run there.
- The window (`MainWndClass`, with `s3eGLWndClass` / `s3eSurfaceWndClass` children) has
  its own UI thread with a `GetMessage` loop.
- The mod runs on its own thread.

The s86 calls every Marmalade API through a 698-entry import table (16-byte entries:
name, next, **function pointer at +8**, djb2 hash; table at RVA `0x49E428`), each through
a `jmp [entry+8]` stub. `GameThread` points `s3eDeviceYield` (RVA `0x4A0458`, called once
per frame) at a native stub. When the mod asks, the stub signals "parked" and waits, so
the mod reads a consistent UI tree between frames (`RunParked`). A call the mod queues
while parked is made **by the game thread** as it leaves the stub (`GameThread.Call`),
which is how buttons are pressed.

Keys come from subclassing the game window on its UI thread: keys the mod handles are
queued for the mod thread and swallowed; modifiers, Alt+F4, Alt+Enter, Alt+Tab and the
screen reader's keys always pass through. While a text field is being edited
(`CIwUISoftKeyboard` visible) every key goes to the game.

## Finding the UI

- `IwGetUIView()` global: RVA `0x4DBF54` → `CIwUIView`; its root element is embedded at +0x0C.
- `RootController` global: RVA `0x4C62B4`. Its children are the screens (controllers).
- Class of any object: its vtable → RTTI name (`GameOffsets.g.cs`, generated).
- Element names are only stored as `IwHashString(name)` = djb2 over the lower-cased
  name. The mod hashes every `name "..."` in the `.ui` files at startup to name them.

### CIwUIElement (all offsets in bytes)

| Offset | Field |
|---|---|
| +0x04 | name hash |
| +0x18 | parent |
| +0x1C / +0x20 | children array / count |
| +0x2C | flags; `0x20000` = visible |
| +0x5C, +0x60 | position x, y (relative to parent) |
| +0x64, +0x68 | size w, h |
| +0xB8 | first property; properties are a list linked through +0x10 |

A property has its name hash at +0x04 and its value at +0x14: a pointer to `{ char* }`
for strings (`caption`, UTF-8), a byte for bools (`enabled`, `checked`), a short for
sliders (`sliderValue`, `sliderMin`, `sliderMax`), `0xAABBGGRR` for `textColour`.

## Doing things (all `__thiscall` on the game thread)

| What | Function (RVA) | Notes |
|---|---|---|
| Press a button | `CIwUIButton::SetPressed(bool)` `0x93653` | true then false fires `OnButtonClick`; works for every class whose vtable slot 36 is `0x938CD` (list rows, advice portraits...). Ignored while the button's `enabled` property is false. |
| Enable a button | `CIwUIButton::SetEnabled(bool)` `0x9357C` | Development only (see *Testing the late game*). |
| Open a text field | `CIwUITextField::SetPressed(bool)` `0xABFD3` | |
| Tick a checkbox | `CIwUICheckbox::SetChecked(bool)` `0x9D731` | fires `OnCheckboxChecked`; `CCheckBox` byte +0x100 = radio mode. |
| Set a slider | `CIwUISlider::SetValue(short)` `0x9EC67` | clamps, fires `OnSliderChanged`. |
| Tap a list row | `PickListItm::ToggleSelected()` `0x19D0C0`, then vtable slot 52 `(index, x, y)` | index at +0x104, selected flag at +0x120. |
| Pick a filter segment | `ListFilterSegments::SegmentTapped(seg)` `0x160930` | `this` = segment+0x100; selected index at `ListFilter`+0x120. |
| Tap a person | `PersonList::Select(index)` `0x19B5C0` | `this` = model+0x104, index = model+0x108; selection is only a texture. |
| Tap the map | `MapView::Tapped(const CIwVec2*)` `0x16EC80` | map-image coordinates (780×826); in explore mode moves the exploration cross. |
| Ring membership / chief | `ReorganizeController::ringChecked` `0x1AD370`, `chiefChecked` `0x1ACE00` | `(box, bool)`; they ignore a box unless its byte +0x102 ("tapped by the player") is set. |

Synthetic mouse clicks (posted `WM_LBUTTON*`) reach plain buttons but are swallowed by
scroll views, so the mod only falls back to them for elements it has no function for.


## Game data the UI does not show

- **People:** our clan's record is at RVA `0x4B1278` (see below); `[clan+0xE0]` is an array of 0x78-byte persons,
  id N at index N−1; age is a short at +0, the name a std::string (begin/end) at +0x0C.
  A portrait (`CPersonModel`) keeps its list's ids *in display order* at +0x120/+0x124
  and its own position at +0x108 — the list's unsorted ids at +0x1C are not the order
  on screen.
- **The clan ring:** `ReorganizeController`+0x1E0, seven shorts (person ids, −1 empty);
  slot 0 is the chief.
- **Map places:** `KoDp\Map.opalmap` records are `{ short w, h, x, y, labelX, labelY;
  pascal name; mask }` in map-image coordinates. Kero Fin is painted on the map and
  not in the file (about 230, 440).
- **Segmented controls:** either the selected button is opaque (element colour +0x9C
  alpha 0xFF) and the others transparent, or its `buttonUp` texture is the `_` variant
  of a pair such as `Segmiddle` / `Segmiddle_`.

### Our clan and the others

`[RVA 0x4B1278]` is **our clan's record**, not a people list; the people array hangs
off it at +0xE0. The same record layout is used for every clan in `[RVA 0x4B1280]`
(`Clan*[count]`, id N at index N−1, count a short at RVA `0x4B1270`; id 1 is us).

| Offset | Field |
|---|---|
| +0x36 / +0x38 | kind (2: another people — elves, trolls, nomads) / people id (31, 32: the duck clans, which the map does label) |
| +0xA8 | kingship reputation (short) |
| +0x100 / +0x104 | the tula's map cells, `short[]` begin/end; each cell (`[RVA 0x4B2438]` → `Cell*[]`) has its centre at +0x1A/+0x1C in map-image pixels |
| +0x114 / +0x118 | name, begin/end |
| +0x170 | (our record) red-black tree of what we know about each clan: children at +8/+0xC, parent at +4, clan id at +0x10, knowledge at +0x24 (0 = unknown; the map only paints known clans) |
| +0x4FA | non-zero once we have made a tribe |

**Exploration** is a separate hex grid over the map image: 32 rows of 27 bytes at RVA
`0x4B1E80`, non-zero once explored. MapView starts from the blank-parchment map
(`unGameMapE`) and cuts out every explored hex to show the painted one (`GameMapE`)
(`0x170D30`). Hex (row r, column c) is the 32×34 rectangle at x = 30c + (3 on even
rows, −12 on odd), y = 26r (`0x14FDF0`). An exploration target is any map point:
`MapView::Tapped` hands it to the Explore panel as is.

The 122 **map regions** (`[RVA 0x4B2438]` → `Cell*[]`, end at `0x4B243C`) are the
`Map.opalmap` records: bounding box and bitmask at +0x10…+0x20 (`0x172AE0` is the
game's point-in-region test), centre at +0x1A/+0x1C, owning clan id at +0x40.

MapView's own hit test (`0x170BA0`) reads exactly these; the label sits at the average
of the cells. The map's scale bar is 63 px for 10 miles.

**Reputation** is drawn at Sacred Time (TulaController, the year recap) as a dot on an
arc at 90 − 4.4 × reputation degrees, clamped to 24°–156°, so the visible scale is
−15…15; with a tribe the value is shifted by −23 and the ends are renamed from
Stickpicker/King to Bad King Urgrain/Heort.

### Gods and blessings

In our clan record, deity ids run 1–20. The Magic screen's list shows the ids whose
bit is set in +0x600, in order, leaving out id 12 while the byte at RVA `0x4C6274` is
set (`0x1A3F10`). A bit per id in +0x26C, +0x2D8, +0x64 means shrine, temple, great
temple (`0x12FE80`); the byte at +0x257 + id is the "sacrificed within the year" flame
(`0x12CEC0`). The byte at +0x26D + 5 × id + slot (slots 1–4) says the god-house gives
that blessing. The blessing checkboxes are set up by `0x1654D0`: `CCheckBox` byte
+0x101 clear means not learned (the box is drawn at half alpha and cannot be chosen;
the same flag marks unlearned blessings in the Sacrifice dialog, and is 1 on every
ordinary checkbox), byte +0xF8 means active from a sacrifice (shown as the
`CheckboxSacrifice` flame when unticked). The deity-list icons are created in code
without a texture property, so the mod reads these facts rather than the pictures.

Images laid out in `.ui` files carry a `texture` property whose value is a
`CIwTexture*`; its hash at +4 is `IwHashString` of the image file's name.

## The end of the game

`RootController` methods: `0x1B1100(short reason)` shows **LostController**;
`0x1B2300(int)` shows **VictoryController** (a wordless slideshow of `EndGame/E*.jpg`
that moves on by itself) and, when called again from it, **WonController**. The saga
(`SagaView`) opens inside those screens; picking an earlier year shows `butRestore`,
which asks for confirmation in an AlertView and restarts from that year's Sacred Time.

`OtherSideController` exists only in the phone layouts (`uiFiles480`).

## Testing the late game

The game ships its developers' **scene picker**: Controls has a `CntCDebugInfoBut`
("DebugWindow") that the game hides and disables at start-up. Enabling and pressing
it (debug command `press CntCDebugInfoBut`) opens `ScenePicker`: four digits choose a
scene — the index into `KoDp/scenes.dat`'s offset table (after an 8-byte header,
1761 increasing u32 offsets; each scene is bytecode with its text in plain ASCII) —
and **Queue and Go** plays it. "Win Next" / "Lose Next" only force the next contest
(a battle, a duel), not the game's ending. Scenes played out of context can crash the
game (a king's succession with no tribe does), and so does opening a tribe dialog with
no tribe; the end screens are reached safely with `rootcall 1B2300 0` and
`rootcall 1B1100 1`. Back up `Steam\userdata\<id>\352220\local\Save` first: the game
autosaves.

## The web view

The manual and myths are HTML in an embedded browser the UI tree cannot see. The game
navigates it through a wrapper at RVA `0x1DFF40` (`s3eWebViewNavigate(view, url)`).
`WebViewHook` patches the wrapper's first 8 bytes with a jump to a stub that copies the
URL (e.g. `ram://KoDp/Manual/Info.html`) and replays the instructions. The mod then reads
the same file from disk.

## Advisors

Screens that ask for a decision show the ring as `AdviceButton`s inside an `AdviceView`.
Pressing one shows `name` + advice in a `DescriptionBox`; pressing the advisor already
shown switches it to their profile. Responses the advisor recommends turn blue: their
`textColour` goes from `0xFF041A33` to `0xFF854F32`.

## Regenerating after a game update

1. `py tools\gen_offsets.py` — new vtable table and import-table RVAs.
2. Check the function RVAs above against the new binary (their byte patterns are in the
   disassembly notes in the commit history); `WebViewHook` refuses to patch if the bytes
   it expects are not there.
3. The mod checks the s86 timestamp and image size at startup and turns itself off,
   with a spoken message, if they do not match.
