using Game.Prefabs;
using Game.Tools;
using Game.UI.InGame;
using HarmonyLib;
using MertsToolBox.Core;
using MertsToolBox.Management;
using System;
using System.Reflection;
using Unity.Entities;
using UnityEngine.InputSystem;

public static class MertToolbarClearController
{
    #region Constants & Fields
    private static readonly MethodInfo s_ClearAssetSelectionNoArg =
        AccessTools.Method(
            typeof(ToolbarUISystem),
            "ClearAssetSelection",
            Type.EmptyTypes);

    private static readonly MethodInfo s_ClearAssetSelectionBool =
        AccessTools.Method(
            typeof(ToolbarUISystem),
            "ClearAssetSelection",
            new[] { typeof(bool) });
    #endregion

    #region Public API
    /// <summary>
    /// Intercepts toolbar clear-selection requests while a custom tool is open, preserving road
    /// selection or restoring control to a tool that took over.
    /// </summary>
    public static bool TryHandleClearSelection(
    ToolbarUISystem toolbar,
    bool? updateTool)
    {
        if (MertToolState.ControlledClearSelectionReplay)
            return true;

        if (MertToolState.ControlledSelectAssetReplay)
            return true;

        // Do not let vanilla's own clear close the tool during a road swap.
        if (MertToolState.RoadSwapDepth > 0)
            return true;

        if (!MertToolbarHandoffMemory.IsAnyCustomToolOpen())
            return true;

        // If another tool took over control, still run the normal clear (road memory and
        // seal cleanup), then hand control back to that tool at the end.
        bool takenOver = IsTakenOverByAnotherTool(
            updateTool,
            out ToolSystem toolSystem,
            out ToolBaseSystem newTool);

        NetPrefab oldRoad = MertToolState.LaunchRoadPrefab;
        Entity oldRoadEntity = Entity.Null;

        if (oldRoad == null ||
            !MertToolbarHandoffMemory.TryResolveEntity(oldRoad, out oldRoadEntity))
        {
            if (takenOver)
            {
                MertToolState.ActiveTool?.RequestDisable(
                    ToolExitMode.VanillaToolbarClear);
            }

            return true;
        }

        bool skipClearReplay = !takenOver && IsEscapeClearNow();

        MertToolState.ActiveTool?.RequestDisable(
            ToolExitMode.VanillaToolbarClear);

        MertToolbarReflection.ReplaySelectAsset(
            toolbar,
            oldRoadEntity,
            true);

        if (takenOver)
        {
            toolSystem.activeTool = newTool;
            return true; // vanilla ClearAssetSelection(false) closes the menu, does not touch the tool
        }

        if (skipClearReplay) return false;

        try
        {
            MertToolState.ControlledClearSelectionReplay = true;

            if (updateTool.HasValue)
            {
                s_ClearAssetSelectionBool?.Invoke(
                    toolbar,
                    new object[] { updateTool.Value });
            }
            else
            {
                s_ClearAssetSelectionNoArg?.Invoke(
                    toolbar,
                    Array.Empty<object>());
            }
        }
        finally
        {
            MertToolState.ControlledClearSelectionReplay = false;
        }

        return false;
    }
    #endregion

    #region Helpers
    /// <summary>
    /// ToolbarUISystem.OnUpdate calls ClearAssetSelection(false) when switching to a prefabless
    /// tool. If the active tool is not ObjectTool while our tool is open, we were taken over.
    /// </summary>
    private static bool IsTakenOverByAnotherTool(
        bool? updateTool,
        out ToolSystem toolSystem,
        out ToolBaseSystem newTool)
    {
        toolSystem = null;
        newTool = null;

        if (updateTool != false)
            return false;

        World world = World.DefaultGameObjectInjectionWorld;
        toolSystem = world?.GetExistingSystemManaged<ToolSystem>();
        ObjectToolSystem objectTool = world?.GetExistingSystemManaged<ObjectToolSystem>();

        if (toolSystem == null || objectTool == null)
            return false;

        newTool = toolSystem.activeTool;

        if (newTool == null || newTool == objectTool)
            return false;

        ModRuntime.Log($"[DIAG] Takeover: activeTool={newTool.toolID}"); // Diagnostics
        return true;
    }

    /// <summary>
    /// Returns whether the Escape key is currently pressed to skip replaying the toolbar clear.
    /// </summary>
    private static bool IsEscapeClearNow()
    {
        return Keyboard.current != null &&
               Keyboard.current.escapeKey.isPressed;
    }
    #endregion
}