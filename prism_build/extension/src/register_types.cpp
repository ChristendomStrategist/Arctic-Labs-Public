// register_types.cpp — GDExtension entry point. Registers the Prism class so
// GDScript can do `Prism.new()`.
#include "prism_node.h"

#include <gdextension_interface.h>
#include <godot_cpp/core/class_db.hpp>
#include <godot_cpp/core/defs.hpp>
#include <godot_cpp/godot.hpp>

using namespace godot;

static void prism_initialize(ModuleInitializationLevel p_level) {
    if (p_level != MODULE_INITIALIZATION_LEVEL_SCENE) {
        return;
    }
    ClassDB::register_class<Prism>();
}

static void prism_uninitialize(ModuleInitializationLevel p_level) {
    (void)p_level;
}

extern "C" {
// Entry symbol referenced by prism.gdextension.
GDExtensionBool GDE_EXPORT prism_library_init(
        GDExtensionInterfaceGetProcAddress p_get_proc_address,
        GDExtensionClassLibraryPtr p_library,
        GDExtensionInitialization *r_initialization) {
    godot::GDExtensionBinding::InitObject init_obj(p_get_proc_address, p_library, r_initialization);
    init_obj.register_initializer(prism_initialize);
    init_obj.register_terminator(prism_uninitialize);
    init_obj.set_minimum_library_initialization_level(MODULE_INITIALIZATION_LEVEL_SCENE);
    return init_obj.init();
}
}
