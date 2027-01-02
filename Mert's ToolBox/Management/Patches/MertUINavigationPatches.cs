using Game.Prefabs;
using Game.Tools;
using Game.UI.InGame;
using HarmonyLib;
using MertsToolBox.Core;
using System;
using Unity.Entities;

namespace MertsToolBox.Management.Patches
{
    /// <summary>
    /// Shared safety for every Harmony patch of the mod: Prepare() skips a patch (instead of failing the whole mod)
    /// when a game update removed its target, and a patch that throws disables itself after logging once, falling
    /// back to vanilla.
    /// </summary>
    internal static class MertPatchGuard
    {
        /// <summary>True when the target method exists; logs once and returns false otherwise.</summary>
        internal static bool TargetExists(string patchName, Type type, string methodName, Type[] parameters)
        {
            try
            {
                bool found = (parameters == null
                    ? AccessTools.Method(type, methodName)
                    : AccessTools.Method(type, methodName, parameters)) != null;
                if (!found)
                    ModRuntime.Warn($"{patchName}: {type.Name}.{methodName} not found; patch skipped.");
                return found;
            }
            catch (Exception)
            {
                // Ambiguous lookup (e.g. a new overload): leave the decision to Harmony's own target resolution.
                return true;
            }
        }

        /// <summary>Logs the first failure of a patch; the caller then stops running its body.</summary>
        internal static void ReportFailure(string patchName, Exception e)
        {
            ModRuntime.Warn($"{patchName} disabled after an error: {e}");
        }
    }

    [HarmonyPatch(typeof(ToolbarUISystem), "SelectAsset", new[] { typeof(Entity), typeof(bool) })]
    public static class SelectAsset_CustomToolAbortPatch
    {
        private static bool s_Failed;

        /// <summary>True only while vanilla runs a road swap in which the ObjectTool must stay active.</summary>
        internal static bool KeepActiveTool { get; private set; }

        public static bool Prepare() =>
            MertPatchGuard.TargetExists(nameof(SelectAsset_CustomToolAbortPatch), typeof(ToolbarUISystem), "SelectAsset", new[] { typeof(Entity), typeof(bool) });

        public static bool Prefix(Entity assetEntity, bool updateTool, out bool __state)
        {
            __state = false;

            if (s_Failed)
                return true;

            try
            {
                // While the stamp is on the cursor, vanilla's OnUpdate tries to select it as a toolbar asset
                // every frame. Letting it through overwrites the selected road and the category's
                // "last selected" memory with the stamp.
                if (!updateTool && IsRuntimeStamp(assetEntity))
                    return false;

                if (!MertToolbarHandoffMemory.IsAnyCustomToolOpen())
                    return true;

                if (assetEntity == Entity.Null)
                    return true;

                if (!MertToolbarHandoffMemory.IsSupportedNetPrefab(assetEntity, out NetPrefab road))
                    return true;

                if (MertToolState.ActiveTool.CanHostRoad(road))
                {
                    MertToolState.RoadSwapDepth++;
                    __state = true;

                    // Vanilla still records the new selection; only its tool switch is skipped
                    // (the switch made the road tools flash).
                    KeepActiveTool = updateTool && TrySetRoadWithoutToolSwitch(road);
                    return true;
                }

                MertToolState.ActiveTool.RequestDisable(ToolExitMode.VanillaToolbarClear);
            }
            catch (Exception e)
            {
                s_Failed = true;
                MertPatchGuard.ReportFailure(nameof(SelectAsset_CustomToolAbortPatch), e);
            }

            return true;
        }

        private static bool IsRuntimeStamp(Entity assetEntity)
        {
            return MertToolbarHandoffMemory.TryResolvePrefab(assetEntity, out PrefabBase prefab) &&
                   MertToolbarHandoffMemory.IsCurrentStamp(prefab);
        }

        /// <summary>
        /// Gives the road to the inactive NetTool, as vanilla does before activating it. Returns false
        /// (vanilla then switches tools as before) unless the ObjectTool is active and the road was accepted.
        /// </summary>
        private static bool TrySetRoadWithoutToolSwitch(NetPrefab road)
        {
            World world = World.DefaultGameObjectInjectionWorld;
            ToolSystem toolSystem = world?.GetExistingSystemManaged<ToolSystem>();
            NetToolSystem netTool = world?.GetExistingSystemManaged<NetToolSystem>();

            bool swapped = toolSystem != null &&
                           netTool != null &&
                           toolSystem.activeTool is ObjectToolSystem &&
                           netTool.TrySetPrefab(road);

            ModRuntime.Log($"[DIAG] RoadSwap: road={road.name} withoutToolSwitch={swapped}"); // TEST
            return swapped;
        }

        public static void Postfix(bool __state)
        {
            if (s_Failed || !__state)
                return;

            try
            {
                MertToolState.ActiveTool?.RefreshAfterRoadChange();
            }
            catch (Exception e)
            {
                s_Failed = true;
                MertPatchGuard.ReportFailure(nameof(SelectAsset_CustomToolAbortPatch), e);
            }
        }

        public static void Finalizer(bool __state)
        {
            if (__state)
            {
                KeepActiveTool = false;
                MertToolState.RoadSwapDepth--;
            }
        }
    }

    [HarmonyPatch(typeof(ToolbarUISystem), "ActivatePrefabTool", new[] { typeof(Entity) })]
    public static class ActivatePrefabTool_KeepStampPatch
    {
        public static bool Prepare() =>
            MertPatchGuard.TargetExists(nameof(ActivatePrefabTool_KeepStampPatch), typeof(ToolbarUISystem), "ActivatePrefabTool", new[] { typeof(Entity) });

        public static bool Prefix() => !SelectAsset_CustomToolAbortPatch.KeepActiveTool;
    }

    /// <summary>
    /// Menu / category change: vanilla picks the new asset and switches to its tool in the same call
    /// (Apply -> ActivatePrefabTool -> ToolSystem.ActivatePrefabTool). We only close our tool first.
    /// </summary>
    internal static class MertNavigationClose
    {
        internal static void Run(string source)
        {
            if (MertToolState.RoadSwapDepth > 0 || !MertToolbarHandoffMemory.IsAnyCustomToolOpen())
                return;

            ModRuntime.Log($"[DIAG] {source}: closing tool, vanilla switches"); // TEST
            MertToolState.ActiveTool.RequestDisable(ToolExitMode.VanillaToolbarClear);
        }
    }

    [HarmonyPatch(typeof(ToolbarUISystem), "SelectAssetCategory")]
    public static class SelectCategory_CloseToolPatch
    {
        private static bool s_Failed;

        public static bool Prepare() =>
            MertPatchGuard.TargetExists(nameof(SelectCategory_CloseToolPatch), typeof(ToolbarUISystem), "SelectAssetCategory", null);

        public static void Prefix(Entity assetCategory)
        {
            if (s_Failed || assetCategory == Entity.Null)
                return;

            try
            {
                MertNavigationClose.Run("SelectAssetCategory");
            }
            catch (Exception e)
            {
                s_Failed = true;
                MertPatchGuard.ReportFailure(nameof(SelectCategory_CloseToolPatch), e);
            }
        }
    }

    [HarmonyPatch(typeof(ToolbarUISystem), "SelectAssetMenu")]
    public static class SelectMenu_CloseToolPatch
    {
        private static bool s_Failed;

        public static bool Prepare() =>
            MertPatchGuard.TargetExists(nameof(SelectMenu_CloseToolPatch), typeof(ToolbarUISystem), "SelectAssetMenu", null);

        public static void Prefix()
        {
            if (s_Failed)
                return;

            try
            {
                MertNavigationClose.Run("SelectAssetMenu");
            }
            catch (Exception e)
            {
                s_Failed = true;
                MertPatchGuard.ReportFailure(nameof(SelectMenu_CloseToolPatch), e);
            }
        }
    }

    [HarmonyPatch(typeof(ToolbarUISystem), "ClearAssetSelection", new[] { typeof(bool) })]
    public static class ClearAssetSelection_bool_ControlledReplayPatch
    {
        private static bool s_Failed;

        public static bool Prepare() =>
            MertPatchGuard.TargetExists(nameof(ClearAssetSelection_bool_ControlledReplayPatch), typeof(ToolbarUISystem), "ClearAssetSelection", new[] { typeof(bool) });

        public static bool Prefix(ToolbarUISystem __instance, bool updateTool)
        {
            if (s_Failed)
                return true;

            try
            {
                return MertToolbarClearController.TryHandleClearSelection(__instance, updateTool);
            }
            catch (Exception e)
            {
                s_Failed = true;
                MertPatchGuard.ReportFailure(nameof(ClearAssetSelection_bool_ControlledReplayPatch), e);
                return true;
            }
        }
    }
}