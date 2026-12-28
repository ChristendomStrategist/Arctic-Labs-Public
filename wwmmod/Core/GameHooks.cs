using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace VI_Millionaire
{
    /// <summary>
    /// Wires the mod to the game: finds every screen and every patch group, then installs them.
    /// </summary>
    /// <remarks>
    /// Both lists are discovered by reflection over this assembly rather than written out by
    /// hand. A new screen is a class deriving from <see cref="AccessScreen"/> with a static
    /// <c>Instance</c>; a new patch group is a static class with a
    /// <c>RegisterHooks(HookInstaller)</c> method. Neither requires editing this file, which
    /// keeps the wiring from becoming the bottleneck it is in the mod this design is based on.
    /// </remarks>
    public static class GameHooks
    {
        public static int Applied { get; private set; }
        public static int Skipped { get; private set; }

        /// <summary>Every screen found and registered, for diagnostics.</summary>
        public static int ScreenCount { get; private set; }

        public static void InstallAll(HarmonyLib.Harmony harmony)
        {
            // Startup is the one place the mod's own cost is visible to the player: it happens
            // before the game has drawn anything, so every millisecond here is a millisecond
            // added to the launch. Reported rather than assumed.
            long started = System.Diagnostics.Stopwatch.GetTimestamp();

            RegisterScreens();

            HookInstaller installer = new HookInstaller(harmony);

            foreach (MethodInfo registrar in FindRegistrars())
            {
                try
                {
                    registrar.Invoke(null, new object[] { installer });
                }
                catch (Exception ex)
                {
                    Log.Exception("GameHooks.InstallAll(" + registrar.DeclaringType.Name + ")", ex);
                }
            }

            Applied = installer.Applied;
            Skipped = installer.Skipped;

            double total =
                (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

            Log.Info("Hooks installed: " + Applied + " active, " + Skipped + " skipped, across " + ScreenCount
                     + " screens, in " + total.ToString("F0") + " ms ("
                     + GameReflect.TypeLookupMillis.ToString("F0") + " ms finding game types).");
        }

        /// <summary>A one-line health summary, spoken at startup when anything was skipped.</summary>
        public static string StatusLine()
        {
            int total = Applied + Skipped;
            if (Skipped == 0) return "";
            return Applied + " of " + total + " features active";
        }

        private static void RegisterScreens()
        {
            ScreenCount = 0;

            foreach (Type type in SafeGetTypes())
            {
                if (type == null || type.IsAbstract) continue;
                if (!typeof(AccessScreen).IsAssignableFrom(type)) continue;

                try
                {
                    int found = RegisterInstancesOf(type);
                    if (found == 0)
                    {
                        Log.Warn("Screen " + type.Name + " exposes no static instance; it will never open.");
                        continue;
                    }

                    ScreenCount += found;
                }
                catch (Exception ex)
                {
                    Log.Exception("GameHooks.RegisterScreens(" + type.Name + ")", ex);
                }
            }
        }

        /// <summary>
        /// Registers every screen instance a type exposes as a public static member.
        /// </summary>
        /// <remarks>
        /// Usually that is a single <c>Instance</c>, but some screens are one class serving
        /// several game screens with different field names — <see cref="ChoiceScreen"/> exposes
        /// two. Scanning for the type rather than for a fixed member name means those get reset
        /// on a scene change like everything else, instead of quietly keeping stale state.
        /// </remarks>
        private static int RegisterInstancesOf(Type screenType)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            int found = 0;

            foreach (FieldInfo field in screenType.GetFields(flags))
            {
                if (!typeof(AccessScreen).IsAssignableFrom(field.FieldType)) continue;

                AccessScreen screen = field.GetValue(null) as AccessScreen;
                if (screen == null) continue;

                ScreenStack.Register(screen);
                found++;
            }

            foreach (PropertyInfo property in screenType.GetProperties(flags))
            {
                if (!typeof(AccessScreen).IsAssignableFrom(property.PropertyType)) continue;
                if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;

                AccessScreen screen = property.GetValue(null, null) as AccessScreen;
                if (screen == null) continue;

                ScreenStack.Register(screen);
                found++;
            }

            return found;
        }

        private static IEnumerable<MethodInfo> FindRegistrars()
        {
            List<MethodInfo> registrars = new List<MethodInfo>();

            foreach (Type type in SafeGetTypes())
            {
                if (type == null) continue;

                MethodInfo method = type.GetMethod("RegisterHooks",
                    BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(HookInstaller) }, null);

                if (method != null) registrars.Add(method);
            }

            // Deterministic order, so a log from one run lines up with a log from another.
            registrars.Sort((a, b) => string.CompareOrdinal(a.DeclaringType.FullName, b.DeclaringType.FullName));
            return registrars;
        }

        private static Type[] SafeGetTypes()
        {
            try
            {
                return Assembly.GetExecutingAssembly().GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                // Return whatever did load; one unloadable type should not stop the rest.
                List<Type> loaded = new List<Type>();
                foreach (Type type in ex.Types)
                {
                    if (type != null) loaded.Add(type);
                }
                Log.Warn("Some mod types failed to load; continuing with " + loaded.Count + ".");
                return loaded.ToArray();
            }
            catch (Exception ex)
            {
                Log.Exception("GameHooks.SafeGetTypes", ex);
                return new Type[0];
            }
        }
    }
}
