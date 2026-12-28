using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace VI_Millionaire
{
    /// <summary>
    /// Installs Harmony patches one at a time, skipping any whose target the game no longer has.
    /// </summary>
    /// <remarks>
    /// This is the single most important robustness change in the rewrite.
    ///
    /// The old mod used <c>[HarmonyPatch]</c> attributes and let MelonLoader call
    /// <c>PatchAll</c>. That is an all-or-nothing operation: forty-odd patches resolved by type
    /// name and method-name string, and the first one that fails to resolve throws out of
    /// <c>PatchAll</c>, MelonLoader unregisters the mod, and every other patch is lost. A single
    /// method renamed in a game update therefore turned a working accessibility mod into a
    /// completely silent one — and the only evidence was a line in a log file the player it
    /// affects most may not be able to read.
    ///
    /// Patching each target individually means a renamed method costs exactly the one feature
    /// that used it. The counts are reported at startup and spoken to the player, so "37 of 41
    /// features active" is something they hear rather than something they have to go looking for.
    /// </remarks>
    public sealed class HookInstaller
    {
        private readonly HarmonyLib.Harmony harmony;

        public int Applied { get; private set; }
        public int Skipped { get; private set; }

        public HookInstaller(HarmonyLib.Harmony harmony)
        {
            this.harmony = harmony;
        }

        public bool TypeExists(string gameTypeName)
        {
            return GameReflect.HasType(gameTypeName);
        }

        /// <summary>Runs our method after the game's, which is the usual case for narration.</summary>
        public bool Postfix(string gameTypeName, string gameMethodName, Type patchType, string patchMethodName, int? argumentCount = null)
        {
            return Install(gameTypeName, gameMethodName, patchType, patchMethodName, argumentCount, prefix: false);
        }

        /// <summary>Runs our method before the game's. Used only where we may need to suppress it.</summary>
        public bool Prefix(string gameTypeName, string gameMethodName, Type patchType, string patchMethodName, int? argumentCount = null)
        {
            return Install(gameTypeName, gameMethodName, patchType, patchMethodName, argumentCount, prefix: true);
        }

        private bool Install(string gameTypeName, string gameMethodName, Type patchType, string patchMethodName,
                             int? argumentCount, bool prefix)
        {
            string label = gameTypeName + "." + gameMethodName;

            try
            {
                Type gameType = GameReflect.Type(gameTypeName);
                if (gameType == null)
                {
                    Skip(label, "type not found in this build of the game");
                    return false;
                }

                MethodBase target = FindTarget(gameType, gameMethodName, argumentCount, label);
                if (target == null)
                {
                    Skip(label, "method not found");
                    return false;
                }

                MethodInfo patch = patchType.GetMethod(patchMethodName,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (patch == null)
                {
                    // This one is our bug, not the game's, so it is an error rather than a skip.
                    Log.Error("Patch method " + patchType.Name + "." + patchMethodName + " does not exist.");
                    Skipped++;
                    return false;
                }

                HarmonyMethod harmonyMethod = new HarmonyMethod(patch);
                harmony.Patch(target,
                    prefix: prefix ? harmonyMethod : null,
                    postfix: prefix ? null : harmonyMethod);

                Applied++;
                Log.Debug("Patched " + label + (prefix ? " (prefix)" : " (postfix)"));
                return true;
            }
            catch (Exception ex)
            {
                Skip(label, ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Finds the method to patch, preferring one this type declares itself.
        /// </summary>
        /// <remarks>
        /// The inherited fallback is the dangerous case and is why every patch body checks the
        /// instance type. Names like <c>StartStep</c> are exactly what a shared step-machine base
        /// class would define, and six different screens register a hook on <c>StartStep</c>. If
        /// none of them override it, all six patches land on the one base method and entering any
        /// screen fires all six — six screens pushed, the wrong one on top. Patching the base is
        /// still the right thing to do, because that is the method the game actually runs; the
        /// patch just has to check who it was called for.
        ///
        /// An ambiguous overload is refused rather than guessed at: reflection does not define
        /// the order <c>GetMethods</c> returns, so guessing would pick a different overload on
        /// different runs.
        /// </remarks>
        private MethodBase FindTarget(Type gameType, string methodName, int? argumentCount, string label)
        {
            const BindingFlags flags =
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            MethodInfo[] candidates = gameType.GetMethods(flags);
            List<MethodInfo> declared = new List<MethodInfo>();
            List<MethodInfo> inherited = new List<MethodInfo>();

            for (int i = 0; i < candidates.Length; i++)
            {
                MethodInfo candidate = candidates[i];
                if (candidate.Name != methodName) continue;
                if (candidate.IsAbstract) continue;
                if (argumentCount.HasValue && candidate.GetParameters().Length != argumentCount.Value) continue;

                if (candidate.DeclaringType == gameType) declared.Add(candidate);
                else inherited.Add(candidate);
            }

            List<MethodInfo> chosen = declared.Count > 0 ? declared : inherited;
            if (chosen.Count == 0) return null;

            if (chosen.Count > 1)
            {
                Log.Warn("Skipped " + label + ": " + chosen.Count +
                         " overloads and no argument count given, so which one gets patched would be arbitrary.");
                return null;
            }

            if (declared.Count == 0)
            {
                Log.Debug("Patching " + label + " on its base type " + chosen[0].DeclaringType.Name +
                          "; the patch checks the instance type before acting.");
            }

            return chosen[0];
        }

        private void Skip(string label, string reason)
        {
            Skipped++;
            Log.Warn("Skipped " + label + ": " + reason + ". The feature that uses it is off.");
        }
    }
}
