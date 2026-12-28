# Architecture

## What "windowless" means here

The first version of this mod was a set of independent Harmony postfixes that watched the game's
own highlight and read out whatever label was under it. That design has a ceiling. The mod can
only ever describe the one item the game happens to be focused on; it cannot say how long a list
is, what the next item would be, which entries are unavailable, or anything at all about a screen
the game does not move a highlight on. And when the game's highlight does not move — because the
value changed rather than the focus, or because the screen was re-entered at the same index — the
mod goes silent, which a player cannot distinguish from a crash.

Windowless inverts the relationship. **The mod owns a model of the screen and a cursor into it.**
Everything the player hears comes from that model, so a screen can answer questions the game's UI
never asks: how many packs are there, which two answers did the fifty-fifty remove, what is on
the rung above this one, which lifelines are spent.

### Who owns the arrow keys

This is the one place the design has to diverge from RimWorld Access, and it is worth
understanding before writing a screen.

RimWorld's input arrives as an IMGUI event, so `Event.current.Use()` genuinely takes a keypress
away from the game and a windowless state can own the arrows outright. This game uses Unity's
legacy polled `Input.GetKeyDown`: the game polls the same key in the same frame no matter what
the mod does. A screen that also stepped its own cursor would move twice per keypress.

So `AccessScreen.OwnsCursor` decides, per screen:

**Mirror mode (the default).** The game keeps the arrows. The mod follows through
`FollowGameIndex`, driven from a postfix on the game's own move or highlight method — which means
it tracks mouse and controller movement for free, not just the keys the mod watches.

    player presses Down
      -> the game moves its own index and calls its highlight method
      -> our postfix calls FollowGameIndex(newIndex)
      -> the screen finds that GameIndex in its model and announces the item

**Owned mode.** For a surface the game gives no cursor at all — currently just the prize ladder —
the screen handles the arrows itself, because there is nothing to collide with.

Either way, **absolute jumps stay the mod's**: Home, End and type-to-search go through
`MoveTo` → `ApplySelection`, which writes the game's index once rather than competing with it
frame by frame.

## The pieces

| File | Responsibility |
|---|---|
| `Core/TolkHelper.cs` | Native screen-reader output. Loads Tolk explicitly, falls back to NVDA directly. |
| `Core/Speech.cs` | The only thing that speaks. Batches a frame's announcements into one utterance, keeps history. |
| `Core/Loc.cs` | Every phrase the mod itself produces, in the player's language. |
| `Core/GameReflect.cs` | All access to game internals. Cached, non-throwing, logs each miss once. |
| `Core/AccessItem.cs` | One row of the model. |
| `Core/AccessScreen.cs` | The screen contract. Model, cursor, navigation, announcement. |
| `Core/ScreenStack.cs` | Which screen owns the keyboard. |
| `Core/AccessRouter.cs` | The single keyboard read, once per frame. |
| `Core/HookInstaller.cs` | Installs Harmony patches one at a time so one bad target costs one feature. |
| `Core/GameHooks.cs` | Finds screens and patch groups by reflection and wires them up. |
| `Core/GameState.cs` | The few facts the game shows once and discards. |
| `Core/OnlineFlow.cs` | The state of an online match: standings, rank, eliminations, sudden death. |

## Writing a screen

Derive from `AccessScreen`, expose a static `Instance`, and implement two members.

```csharp
public sealed class ExampleScreen : AccessScreen
{
    public static readonly ExampleScreen Instance = new ExampleScreen();

    /// <summary>The live game object this screen is describing.</summary>
    private object host;

    public override string Name { get { return "Example"; } }

    /// <summary>Closes the screen when the game leaves it by a route we did not see.</summary>
    public override bool StillValid
    {
        get { return host != null && GameReflect.IsVisible(host); }
    }

    public void Open(object gameInstance)
    {
        host = gameInstance;
        ScreenStack.Push(this);
    }

    /// <summary>Reads the model out of the game. Called on open and on every Refresh.</summary>
    public override void Rebuild()
    {
        Items.Clear();
        IList entries = GameReflect.GetList(host, "mChoices");
        if (entries == null) return;

        for (int i = 0; i < entries.Count; i++)
        {
            object entry = entries[i];
            Items.Add(new AccessItem
            {
                Label     = GameReflect.TextField(entry, "mText"),
                Status    = ...,
                Enabled   = ...,
                Tag       = entry,     // used to keep the cursor on the same item across a Refresh
                GameIndex = i
            });
        }
    }

    /// <summary>
    /// Pushes our cursor into the game. In mirror mode this is only reached by Home, End and
    /// type-to-search — the arrows are the game's.
    /// </summary>
    protected override void ApplySelection(int index)
    {
        AccessItem item = Current;
        if (item == null) return;
        GameReflect.Set(host, "mCurrentSelected", item.GameIndex);
    }

    /// <summary>Called from a postfix on the game's own highlight method.</summary>
    public void OnGameMoved(object gameInstance)
    {
        host = gameInstance;
        if (!ScreenStack.IsOpen(this)) return;
        FollowGameIndex(GameReflect.Get(host, "mCurrentSelected", 0));
    }
}
```

Do not call the game's own *move* method from `ApplySelection`. Those are input handlers, not
redraws — calling one makes the game read the arrow keys a second time and move again.

`AccessScreen` already provides navigation, Home/End, Space to describe, type-to-search in long
lists, position announcements, wrap policy and end-of-list feedback. Override only what differs:

- `OwnsCursor` — true only where the game has no cursor of its own.
- `HorizontalNavigation` — with `OwnsCursor`, true when left/right move rather than change a value.
- `AdjustCurrent(int direction)` — left/right on a settings row the mod drives. Announce the new
  value by calling `AnnounceCurrent()`.
- `ActivateCurrent()` — what Enter does. **Return `false` to let the key reach the game**, which
  is the right answer whenever the game already commits correctly from the index we set. Return
  `true` only to block something that would silently do nothing, saying why.
- `ClosesOnBack` — false when Escape should reach the game instead of closing our screen.
- `AnnounceOpen()` — the heading. The default is `Name` plus the focused item.
- `ExtraKeyHelp` — screen-specific keys, read by F6.

## Rules

**Never let an exception reach the game.** `GameReflect` never throws; use it for everything.
Where you must catch, catch around the whole patch body — a patch that throws does not merely
lose an announcement, it breaks the game method it was attached to, for sighted players too.

**Never speak a raw identifier.** Run enum names through `MenuHelper.Humanize` — screen readers
spell `FIFTY_FIFTY` out letter by letter. Run game text through `MenuHelper.Clean`
(`GameReflect.TextOf` already does) to strip rich-text markup.

**Never hard-code English.** Mod phrasing goes in `Loc`/`Str`. Game text is passed through
untranslated, because the game already rendered it in the player's language.

**Use `Speech.Say`, not `TolkHelper` directly.** Several announcements in one frame are meant to
merge into one utterance; going round `Speech` reintroduces the clobbering this design removes.

**Reset nothing by hand.** State lives in the screen and is cleared by `Reset()` on a scene
change. Do not add a static "last announced index" — that pattern is what made the previous
version fall silent on every screen re-entry.

## Writing a patch group

A static class with a `RegisterHooks(HookInstaller)` method is discovered automatically; no
central list to edit.

```csharp
internal static class ExamplePatches
{
    public static void RegisterHooks(HookInstaller install)
    {
        install.Postfix("SomeGameClass", "StartStep",  typeof(ExamplePatches), nameof(OnStart));
        install.Postfix("SomeGameClass", "FinishStep", typeof(ExamplePatches), nameof(OnFinish));
    }

    // __instance is typed as object on purpose: the mod does not reference the game assembly at
    // compile time, so a class the game renames costs one hook instead of the whole build.
    private static void OnStart(object __instance)
    {
        try { ExampleScreen.Instance.Open(__instance); }
        catch (Exception ex) { Log.Exception("ExamplePatches.OnStart", ex); }
    }
}
```

Arguments arrive through `object[] __args` rather than by parameter name, because Harmony binds
named parameters against the game's own signature and a renamed parameter throws at patch time.

## Building

    dotnet build wwmmod/wwm.stubcheck.csproj      # type-check against ../stubs, no game needed
    dotnet build wwmmod/wwm.csproj -p:GameDir=... # the real build

The mod does not reference the game assembly at all. Every game type is resolved by name at
runtime, which is what makes a partial match with a future game version survive.
