// prism_native.h — thin C++ wrapper around prism.dll (the real screen-reader
// library). Kept free of <windows.h> and godot headers so prism_native.cpp
// (which pulls in <windows.h>) never collides with godot-cpp's headers.
#pragma once

namespace prismnat {

// Load prism.dll (next to the game exe), init a context, and acquire the best
// available backend = whatever screen reader is actually running (NVDA/JAWS/…).
// Returns true only if a backend is live. Idempotent.
bool init();

// Name of the active backend ("NVDA", "JAWS", "SAPI"…) or "none".
const char *backend_name();

// Speak UTF-8 text. interrupt=true cancels current speech first.
void speak(const char *utf8_text, bool interrupt);

// Cancel current speech.
void stop();

// Is the backend currently speaking?
bool is_speaking();

// Speech rate hint passed straight to the backend.
void set_rate(float rate);

// Release backend + context (called when the Prism object is freed).
void shutdown();

} // namespace prismnat
