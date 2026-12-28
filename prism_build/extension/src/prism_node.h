// prism_node.h — GDScript-facing "Prism" class.
//
// Phase 1 (this file's .cpp) is a STUB: it proves the GDExtension loads and
// that AccessibilityManager routes speech through it, without yet touching
// prism.dll. Phase 2 swaps the body of speak()/stop()/initialize() to call
// the real Prism screen-reader library (LoadLibrary("prism.dll") + the
// prism_* C ABI) — the GDScript side and this interface stay identical.
#pragma once

#include <godot_cpp/classes/ref_counted.hpp>
#include <godot_cpp/core/class_db.hpp>
#include <godot_cpp/variant/string.hpp>

namespace godot {

class Prism : public RefCounted {
    GDCLASS(Prism, RefCounted);

protected:
    static void _bind_methods();

public:
    Prism();
    ~Prism();

    // Bring up the screen-reader backend. Returns true if speech is available.
    bool initialize();

    // Speak text. When interrupt is true, cancel anything currently speaking.
    void speak(const String &text, bool interrupt);

    // Cancel current speech.
    void stop();

    // Is the backend currently speaking?
    bool is_speaking();

    // 0.0 .. 1.0-ish speech rate hint (no-op in the stub).
    void set_rate(double rate);

    // Name of the active backend ("stub" in phase 1; e.g. "NVDA"/"JAWS"/"SAPI"
    // once Prism is wired). Lets GDScript log which reader is in use.
    String backend_name();
};

} // namespace godot
