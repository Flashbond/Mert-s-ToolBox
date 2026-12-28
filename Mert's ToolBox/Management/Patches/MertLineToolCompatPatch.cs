using Game.Prefabs;
using Game.Tools;
using HarmonyLib;
using MertsToolBox.Core;
using System;
using System.Linq;
using System.Reflection;
using Unity.Entities;

namespace MertsToolBox.Management.Patches
{
    /// <summary>
    /// Line Tool satırını bizim mührümüzde ve boş prefab durumunda gizler.
    /// Tüm modlar yüklendikten sonra TryApply() ile elle uygulanır (attribute yok).
    /// </summary>
    public static class LineToolModeRow_CompatPatch
    {
        private const string HarmonyId = "MertsToolBox.LineToolCompat"; 

        private static Harmony s_Harmony;
        private static bool s_Tried;
        private static bool s_Failed;

        public static void TryApply()
        {
            if (s_Tried)
                return;

            s_Tried = true;

            try
            {
                int patched = 0;

                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string assemblyName = assembly.GetName().Name;
                    bool looksRelated = assemblyName.IndexOf("LineTool", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (looksRelated)
                        ModRuntime.Log($"LineTool compat: candidate assembly '{assemblyName}'.");

                    foreach (Type type in GetTypesSafe(assembly))
                    {
                        if (type.Name.IndexOf("LineTool", StringComparison.OrdinalIgnoreCase) < 0 &&
                            !looksRelated)
                            continue;

                        MethodInfo target = type.GetMethod(
                            "ShouldShowModeRow",
                            BindingFlags.Instance | BindingFlags.Static |
                            BindingFlags.Public | BindingFlags.NonPublic |
                            BindingFlags.DeclaredOnly);

                        if (target == null || target.ReturnType != typeof(bool))
                            continue;

                        s_Harmony ??= new Harmony(HarmonyId);
                        s_Harmony.Patch(target, postfix: new HarmonyMethod(typeof(LineToolModeRow_CompatPatch), nameof(Postfix)));
                        patched++;

                        ModRuntime.Log($"LineTool compat: patched {type.FullName} in '{assemblyName}'.");
                    }
                }

                if (patched == 0)
                    ModRuntime.Log("LineTool compat: ShouldShowModeRow not found in any assembly.");
            }
            catch (Exception e)
            {
                MertPatchGuard.ReportFailure(nameof(LineToolModeRow_CompatPatch), e);
            }
        }

        public static void Remove()
        {
            s_Harmony?.UnpatchAll(HarmonyId);
            s_Harmony = null;
            s_Tried = false;
        }

        private static Type[] GetTypesSafe(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(t => t != null).ToArray();
            }
            catch (Exception)
            {
                return Type.EmptyTypes;
            }
        }

        private static void Postfix(ref bool __result)
        {
            if (s_Failed || !__result)
                return;

            try
            {
                var world = World.DefaultGameObjectInjectionWorld;
                var toolSystem = world?.GetExistingSystemManaged<ToolSystem>();

                // Line Tool'un kendisi aktifse dokunma.
                if (toolSystem?.activeTool is not ObjectToolSystem objectTool)
                    return;

                PrefabBase prefab = objectTool.GetPrefab();

                if (prefab == null || MertToolbarHandoffMemory.IsCurrentStamp(prefab))
                    __result = false;
            }
            catch (Exception e)
            {
                s_Failed = true;
                MertPatchGuard.ReportFailure(nameof(LineToolModeRow_CompatPatch), e);
            }
        }
    }
}
