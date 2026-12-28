// prism_node.cpp — PHASE 2: the Prism class now drives the real prism.dll
// (via prism_native), so speech goes to the running screen reader (NVDA/JAWS).
// The GDScript side is unchanged: it calls initialize()/speak()/stop()/
// backend_name() exactly as before.
#include "prism_node.h"
#include "prism_native.h"

#include <godot_cpp/core/class_db.hpp>

using namespace godot;

void Prism::_bind_methods() {
    ClassDB::bind_method(D_METHOD("initialize"), &Prism::initialize);
    ClassDB::bind_method(D_METHOD("speak", "text", "interrupt"), &Prism::speak);
    ClassDB::bind_method(D_METHOD("stop"), &Prism::stop);
    ClassDB::bind_method(D_METHOD("is_speaking"), &Prism::is_speaking);
    ClassDB::bind_method(D_METHOD("set_rate", "rate"), &Prism::set_rate);
    ClassDB::bind_method(D_METHOD("backend_name"), &Prism::backend_name);
}

Prism::Prism() {}
Prism::~Prism() {
    prismnat::shutdown();
}

bool Prism::initialize() {
    return prismnat::init();
}

void Prism::speak(const String &text, bool interrupt) {
    // Godot String -> UTF-8; keep the CharString alive across the call.
    CharString utf8 = text.utf8();
    prismnat::speak(utf8.get_data(), interrupt);
}

void Prism::stop() {
    prismnat::stop();
}

bool Prism::is_speaking() {
    return prismnat::is_speaking();
}

void Prism::set_rate(double rate) {
    prismnat::set_rate(static_cast<float>(rate));
}

String Prism::backend_name() {
    return String(prismnat::backend_name());
}
