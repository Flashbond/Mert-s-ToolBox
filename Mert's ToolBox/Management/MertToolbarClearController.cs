using Game.Prefabs;
using Game.Tools;
using Game.UI.InGame;
using MertsToolBox.Core;
using MertsToolBox.Management;
using Unity.Entities;
using UnityEngine.InputSystem;

public static class MertToolbarClearController
{
    /// <summary>
    /// Vanilla is clearing the toolbar selection while a custom tool is open (Escape, menu closed,
    /// or another tool took over). Close our tool and let vanilla finish; Escape is the exception
    /// and returns to the road. Returns false to skip vanilla's clear.
    /// </summary>
    public static bool TryHandleClearSelection(ToolbarUISystem toolbar, bool updateTool)
    {
        // Do not let vanilla's own clear close the tool during a road swap.
        if (MertToolState.RoadSwapDepth > 0)
            return true;

        if (!MertToolbarHandoffMemory.IsAnyCustomToolOpen())
            return true;

        bool escape = updateTool &&
                      Keyboard.current != null &&
                      Keyboard.current.escapeKey.isPressed;

        MertToolState.ActiveTool.RequestDisable(ToolExitMode.VanillaToolbarClear);

        NetPrefab road = MertToolState.LaunchRoadPrefab;
        ToolSystem toolSystem = World.DefaultGameObjectInjectionWorld?
            .GetExistingSystemManaged<ToolSystem>();

        // The toolbar still shows the road, so switching the tool is enough.
        bool backToRoad = escape && road != null && toolSystem != null &&
                          toolSystem.ActivatePrefabTool(road);

        ModRuntime.Log($"[DIAG] ClearAssetSelection({updateTool}) escape={escape} backToRoad={backToRoad}"); // TEST
        return !backToRoad;
    }
}
