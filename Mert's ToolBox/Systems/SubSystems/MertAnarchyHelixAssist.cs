using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Tools;
using MertsToolBox.Core;

namespace MertsToolBox.Systems.SubSystems
{
    /// <summary>
    /// While the helix tool builds with Anarchy, raises the error checks the helix needs from "Never" to "Anarchy".
    /// Only Anarchy's in-memory list is changed, nothing is written to its settings files, so a crash or a forced
    /// quit cannot leave the player's settings altered. A value the player changes meanwhile is left alone.
    /// </summary>
    internal static class MertAnarchyHelixAssist
    {
        #region Constants & Fields
        private const int k_Never = 0;
        private const int k_WithAnarchy = 1;
        private const BindingFlags k_Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly ErrorType[] s_Road = { ErrorType.OverlapExisting };
        private static readonly ErrorType[] s_Pier = { ErrorType.OverlapExisting, ErrorType.SteepSlope, ErrorType.NotEnoughClearance };
        private static readonly ErrorType[] s_None = new ErrorType[0];

        /// <summary>Error checks handled in this session, with the value the player had.</summary>
        private static readonly Dictionary<int, int> s_Original = new();

        private static bool s_Broken;
        #endregion

        #region Public API
        /// <summary>Brings the error checks in line with the current build mode and prefab kind.</summary>
        internal static void Sync(object anarchyUiSystem, bool anarchyBuild, bool isPier)
        {
            Run(anarchyUiSystem, !anarchyBuild ? s_None : isPier ? s_Pier : s_Road);
        }

        /// <summary>Gives the player's values back. Safe to call when nothing was changed.</summary>
        internal static void Restore(object anarchyUiSystem)
        {
            if (anarchyUiSystem != null)
                Run(anarchyUiSystem, s_None);

            s_Original.Clear();
        }
        #endregion

        #region Core Processing
        private static void Run(object system, ErrorType[] wanted)
        {
            if (s_Broken || system == null || (wanted.Length == 0 && s_Original.Count == 0))
                return;

            try
            {
                object helper = system.GetType().GetField("m_ErrorChecksBinding", k_Instance)?.GetValue(system);
                IEnumerable checks = helper?.GetType().GetProperty("Value", k_Instance)?.GetValue(helper) as IEnumerable;
                if (checks == null)
                {
                    Fail("the error check list was not found");
                    return;
                }

                bool changed = false;
                foreach (object check in checks)
                {
                    Type type = check.GetType();
                    int id = (int)type.GetProperty("ID").GetValue(check);
                    PropertyInfo state = type.GetProperty("DisabledState");
                    int current = (int)state.GetValue(check);

                    bool isWanted = Array.IndexOf(wanted, (ErrorType)id) >= 0;
                    bool handled = s_Original.TryGetValue(id, out int original);

                    if (isWanted && !handled)
                    {
                        s_Original[id] = current;
                        if (current == k_Never)
                        {
                            state.SetValue(check, k_WithAnarchy);
                            changed = true;
                        }
                    }
                    else if (!isWanted && handled)
                    {
                        // Undo only our own write; any other value is the player's choice.
                        if (original == k_Never && current == k_WithAnarchy)
                        {
                            state.SetValue(check, k_Never);
                            changed = true;
                        }
                        s_Original.Remove(id);
                    }
                }

                if (changed)
                    PushToUi(helper);
            }
            catch (Exception e)
            {
                Fail($"{e.GetType().Name}: {e.Message}");
            }
        }
        #endregion

        #region Helpers
        /// <summary>The list object is the same one, so the binding has to be told to send it again.</summary>
        private static void PushToUi(object helper)
        {
            object binding = helper.GetType().GetProperty("Binding", k_Instance)?.GetValue(helper);
            binding?.GetType().GetMethod("TriggerUpdate", Type.EmptyTypes)?.Invoke(binding, null);
        }

        /// <summary>Marks the reflection bridge as broken and logs the reason once.</summary>
        private static void Fail(string reason)
        {
            s_Broken = true;
            ModRuntime.Warn($"[BuildOption] Anarchy error check settings are left untouched: {reason}");
        }
        #endregion
    }
}