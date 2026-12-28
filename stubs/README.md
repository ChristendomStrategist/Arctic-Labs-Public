# Compile-only stubs

These projects are **not** part of the mod and are never shipped. They exist so the
mod can be compiled and type-checked on a machine that does not have the game
installed.

Each project declares the *minimum* public surface of a real assembly that the mod
binds to at compile time. Everything the mod reaches through reflection is
deliberately absent here — reflection is resolved at runtime against the real game.

Build the mod against the real game with `wwmmod/wwm.csproj` (edit `GameDir` at the
top of that file). Build it against these stubs with
`wwmmod/wwm.stubcheck.csproj`, which is what CI/local verification uses.

If a stub signature ever disagrees with the real assembly, the real build is the
authority — fix the stub, not the mod.
