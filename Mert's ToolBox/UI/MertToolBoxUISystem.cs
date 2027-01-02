using Colossal.UI.Binding;
using Game.Input;
using Game.Prefabs;
using Game.Tools;
using Game.UI;
using MertsToolBox.Core;
using MertsToolBox.Management;
using MertsToolBox.Settings;
using MertsToolBox.Systems;
using MertsToolBox.UI;
using MertsToolBox.Utilities;
using MertsToolBox.Utilities.Preset;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Entities;
using UnityEngine.Scripting;

namespace MertsToolBox
{
    public partial class MertToolBoxUISystem : UISystemBase
    {
        #region Constants & Fields
        private const string ModId = "MertsToolBox";

        private static readonly float[] s_DefaultElevationSteps = new float[] { 10f, 5f, 2.5f, 1.25f };

        private ToolSystem m_ToolSystem;

        private ShapeToolSystem m_Shape;
        private HelixToolSystem m_Helix;
        private SoftBlockToolSystem m_SoftBlock;
        private GridToolSystem m_Grid;
        private SpanToolSystem m_QuickSpan;

        private ValueBinding<int> m_FocusPulseBinding;
        private ValueBinding<string> m_ToolListBinding;
        private ValueBinding<string> m_PresetListBinding;

        private ProxyAction m_FocusLastNumericFieldAction;
        private ProxyAction m_OpenShapeToolAction;
        private ProxyAction m_OpenHelixToolAction;
        private ProxyAction m_OpenSoftBlockToolAction;
        private ProxyAction m_OpenGridToolAction;
        private ProxyAction m_OpenSpanToolAction;
        private ProxyAction m_UndoToolParameterAction;
        private ProxyAction m_RedoToolParameterAction;

        private PrefabBase m_LastProbed; // TEST
        #endregion

        #region Lifecycle Methods
        /// <summary>
        /// Initializes systems, UI bindings, hotkey actions, and the initial tool list state.
        /// </summary>
        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            m_ToolSystem = World.GetOrCreateSystemManaged<ToolSystem>();

            m_Shape = World.GetOrCreateSystemManaged<ShapeToolSystem>();
            m_Helix = World.GetOrCreateSystemManaged<HelixToolSystem>();
            m_SoftBlock = World.GetOrCreateSystemManaged<SoftBlockToolSystem>();
            m_Grid = World.GetOrCreateSystemManaged<GridToolSystem>();
            m_QuickSpan = World.GetOrCreateSystemManaged<SpanToolSystem>();

            if (m_ToolSystem != null)
                m_ToolSystem.EventToolChanged += OnToolChanged;

            RegisterCoreBindings();
            RegisterSharedBindings();
            RegisterShapeBindings();
            RegisterHelixBindings();
            RegisterSoftBlockBindings();
            RegisterGridBindings();
            RegisterSpanBindings();

            m_FocusLastNumericFieldAction = Mod.settings?.GetAction(ToolBoxSettings.FocusLastNumericField);
            m_OpenShapeToolAction = Mod.settings?.GetAction(ToolBoxSettings.OpenShapeTool);
            m_OpenHelixToolAction = Mod.settings?.GetAction(ToolBoxSettings.OpenHelixTool);
            m_OpenSoftBlockToolAction = Mod.settings?.GetAction(ToolBoxSettings.OpenSoftBlockTool);
            m_OpenGridToolAction = Mod.settings?.GetAction(ToolBoxSettings.OpenGridTool);
            m_OpenSpanToolAction = Mod.settings?.GetAction(ToolBoxSettings.OpenSpanTool);
            m_UndoToolParameterAction = Mod.settings?.GetAction(ToolBoxSettings.UndoToolParameter);
            m_RedoToolParameterAction = Mod.settings?.GetAction(ToolBoxSettings.RedoToolParameter);

            EnableAction(m_FocusLastNumericFieldAction);
            EnableAction(m_OpenShapeToolAction);
            EnableAction(m_OpenHelixToolAction);
            EnableAction(m_OpenSoftBlockToolAction);
            EnableAction(m_OpenGridToolAction);
            EnableAction(m_OpenSpanToolAction);
            EnableAction(m_UndoToolParameterAction);
            EnableAction(m_RedoToolParameterAction);

            RefreshToolListBinding();
        }

        /// <summary>
        /// Runs per-frame stale stamp recovery and processes hotkey inputs.
        /// </summary>
        protected override void OnUpdate()
        {
            base.OnUpdate();

            MertToolState.HasReleasedStaleObjectToolThisFrame = false;
            if (!MertToolState.ControlledClearSelectionReplay &&
                !MertToolState.ControlledSelectAssetReplay &&
                !MertToolState.ControlledSelectCategoryReplay)
            {
                TryReleaseStaleStampAfterReload();
            }

            ProcessHotkeys();


            PrefabBase p = m_ToolSystem.activePrefab;
            if (p != m_LastProbed)
            {
                m_LastProbed = p;
                var prefabs = World.GetOrCreateSystemManaged<PrefabSystem>();
                if (p != null && prefabs.TryGetEntity(p, out Entity e) && EntityManager.HasComponent<PlaceableObjectData>(e))
                {
                    var d = EntityManager.GetComponentData<PlaceableObjectData>(e);
                    ModRuntime.Warn($"[SnapProbe] {p.name} flags={d.m_Flags} sub={d.m_SubReplacementType}");
                }
            }
        }

        /// <summary>
        /// Unsubscribes from tool change events before destroying the UI system.
        /// </summary>
        [Preserve]
        protected override void OnDestroy()
        {
            if (m_ToolSystem != null)
                m_ToolSystem.EventToolChanged -= OnToolChanged;

            base.OnDestroy();
        }
        #endregion

        #region Binding Registration
        /// <summary>
        /// Registers core toolbox bindings, active tool status, and tool toggle triggers.
        /// </summary>
        private void RegisterCoreBindings()
        {
            m_ToolListBinding = new ValueBinding<string>(ModId, "ToolList", GetToolListPipe());
            m_FocusPulseBinding = new ValueBinding<int>(ModId, "LastNumericFieldFocusPulse", 0);

            AddBinding(m_ToolListBinding);
            AddBinding(m_FocusPulseBinding);

            AddUpdateBinding(new GetterValueBinding<string>(ModId, "ActiveTool", GetActiveToolPipe));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "IsToolBoxAllowed", GetIsToolBoxAllowed));
            AddUpdateBinding(new GetterValueBinding<string>(ModId, "ActionStatusText", GetActionStatusText));

            AddBinding(new TriggerBinding<string>(ModId, "ToggleTool", (toolId) =>
            {
                MertToolState.ClearControlledReplayFlags();
                CloseTools(ToolExitMode.UserSelectionClose);

                if (toolId == m_Shape?.ToolId)
                    m_Shape.SetToolState(true);
                else if (toolId == m_Helix?.ToolId)
                    m_Helix.SetToolState(true);
                else if (toolId == m_SoftBlock?.ToolId)
                    m_SoftBlock.SetToolState(true);
                else if (toolId == m_Grid?.ToolId)
                    m_Grid.SetToolState(true);
                else if (toolId == m_QuickSpan?.ToolId)
                    m_QuickSpan.SetToolState(true);
            }));
        }

        /// <summary>
        /// Registers shared elevation, snap, direction, suppression, and preset bindings.
        /// </summary>
        private void RegisterSharedBindings()
        {
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "MainDirectionState",
                () => GetEnabledTool()?.GetMainDirectionState() ?? true));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "SuppressCrosswalks",
                () => GetEnabledTool() != null && MertToolState.SuppressCrosswalks));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "ElevationStepValue",
                () => GetEnabledTool()?.GetElevationStepValue() ?? 10f));
            AddBinding(new ValueBinding<float[]>(ModId, "ElevationStepArray",
                GetCurrentElevationSteps(), new ArrayWriter<float>()));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "ElevationValue",
                () => GetEnabledTool()?.GetCurrentNetToolElevation() ?? 0f));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "IsSnapGeometryActive",
                () => GetEnabledTool()?.IsSnapGeometryEnabled() ?? false));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "IsFlattenActive",
                () => GetEnabledTool() != null && MertToolState.FlattenGeometryEnabled));

            // Preset Binding
            m_PresetListBinding = new ValueBinding<string>(ModId, "PresetList", "");
            AddBinding(m_PresetListBinding);

            // Shared Triggers
            AddBinding(new TriggerBinding<float>(ModId, "ElevationStep",
                val => GetEnabledTool()?.SetElevationStepFromUi(val)));
            AddBinding(new TriggerBinding(ModId, "ElevationUp",
                () => GetEnabledTool()?.QueueElevationChangeFromUi(+1)));
            AddBinding(new TriggerBinding(ModId, "ElevationDown",
                () => GetEnabledTool()?.QueueElevationChangeFromUi(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetElevation",
                val => GetEnabledTool()?.SetElevationFromUi(val)));
            AddBinding(new TriggerBinding(ModId, "ToggleSnap",
                () => GetEnabledTool()?.QueueSnapToggle()));
            AddBinding(new TriggerBinding(ModId, "ToggleMainDirection",
                () => GetEnabledTool()?.QueueToggleMainDirection()));
            AddBinding(new TriggerBinding(ModId, "ToggleSuppressCrosswalks", () =>
            {
                MertToolState.SuppressCrosswalks = !MertToolState.SuppressCrosswalks;
                GetEnabledTool()?.QueuePreviewRebuild();
            }));

            AddBinding(new TriggerBinding(ModId, "ToggleParallelSwitchSide",
                () => GetEnabledTool()?.ToggleParallelSwitchSideFromUi()));
            AddBinding(new TriggerBinding(ModId, "ToggleFlattenGeometry",
                () => GetEnabledTool()?.QueueFlattenToggle()));

            // Preset Triggers
            AddBinding(new CallBinding<string, bool>(ModId, "SavePreset", (toolId) =>
            {
                try
                {
                    MertBaseToolSystem tool = GetToolById(toolId);
                    MertToolPreset preset = tool?.CreatePresetSnapshot();
                    return preset != null && MertToolPresetStorage.SavePreset(preset);
                }
                catch (Exception e)
                {
                    ModRuntime.Warn($"[CallBinding] Save preset binding error: {e.Message}");
                    return false;
                }
            }));
            AddBinding(new TriggerBinding<string>(ModId, "LoadPreset", (presetDisplayName) =>
            {
                MertBaseToolSystem tool = GetActiveCustomTool();
                NetPrefab prefab = tool?.GetCurrentSelectedNetPrefabForUi();
                if (tool == null || prefab == null)
                    return;

                MertToolPreset preset = MertToolPresetStorage
                    .LoadPresets(tool.ToolId, prefab.name)
                    .FirstOrDefault(p => p.DisplayName == presetDisplayName);

                if (preset != null)
                    tool.ApplyPresetSnapshot(preset);
            }));
            AddBinding(new TriggerBinding(ModId, "RefreshPresetList", RefreshPresetListBinding));
            AddBinding(new TriggerBinding<string>(ModId, "DeletePreset", (presetDisplayName) =>
            {
                MertBaseToolSystem tool = GetActiveCustomTool();
                NetPrefab prefab = tool?.GetCurrentSelectedNetPrefabForUi();
                if (tool == null || prefab == null)
                    return;

                if (MertToolPresetStorage.DeletePreset(tool.ToolId, prefab.name, presetDisplayName))
                    RefreshPresetListBinding();
            }));
        }

        /// <summary>
        /// Registers UI bindings and triggers for the Shape tool.
        /// </summary>
        private void RegisterShapeBindings()
        {
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "ShapeDimension",
                () => IsToolActive(m_Shape) ? m_Shape.GetCurrentDimension() : 96f));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "ShapeDimensionStepValue",
                () => IsToolActive(m_Shape) ? m_Shape.GetDimensionStepSize() : 8));
            AddBinding(new ValueBinding<int[]>(ModId, "ShapeDimensionStepArray",
                m_Shape?.m_DimensionSteps ?? Array.Empty<int>(), new ArrayWriter<int>()));
            AddBinding(new ValueBinding<string[]>(ModId, "ShapeNamesArray",
                ShapeToolSystem.ShapeDefinitions.Select(s => s.Name).ToArray(), new ArrayWriter<string>()));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "ShapeCurrentIndex",
                () => IsToolActive(m_Shape) ? m_Shape.GetCurrentSidesIndex() : 0));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "ShapeMaxIndex",
                () => ShapeToolSystem.ShapeDefinitions.Length - 1));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ShapeIsOneWaySupported",
                () => IsToolActive(m_Shape) && m_Shape.IsCurrentPrefabValidForOneWayPattern()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ShowShapeCtrlWheelHint",
                () => Mod.settings != null && Mod.settings.UseCtrlWheelForShapeDimensionAdjustment));

            AddBinding(new TriggerBinding(ModId, "ShapeDimensionUp", () => m_Shape?.QueueDimensionChange(+1)));
            AddBinding(new TriggerBinding(ModId, "ShapeDimensionDown", () => m_Shape?.QueueDimensionChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetShapeDimension", val =>
            {
                m_Shape?.QueueSetDimension(val);
            }));
            AddBinding(new TriggerBinding<int>(ModId, "ShapeDimensionStep", val => m_Shape?.QueueSetDimensionStep(val)));
            AddBinding(new TriggerBinding(ModId, "ShapeSidesUp", () => m_Shape?.QueueSidesChange(+1)));
            AddBinding(new TriggerBinding(ModId, "ShapeSidesDown", () => m_Shape?.QueueSidesChange(-1)));
        }

        /// <summary>
        /// Registers UI bindings and triggers for the Helix tool.
        /// </summary>
        private void RegisterHelixBindings()
        {
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "HelixDiameter",
                () => IsToolActive(m_Helix) ? m_Helix.GetCurrentDiameter() : 96f));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "HelixDiameterStepValue",
                () => IsToolActive(m_Helix) ? m_Helix.GetDiameterStepSize() : 8));
            AddBinding(new ValueBinding<int[]>(ModId, "HelixDiameterStepArray",
                m_Helix?.m_DiameterSteps ?? Array.Empty<int>(), new ArrayWriter<int>()));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "HelixTurns",
                () => IsToolActive(m_Helix) ? m_Helix.GetCurrentTurns() : 3f));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "HelixTurnStepValue",
                () => IsToolActive(m_Helix) ? m_Helix.GetTurnStepSize() : 2f));
            AddBinding(new ValueBinding<float[]>(ModId, "HelixTurnStepArray",
                m_Helix?.m_TurnSteps ?? Array.Empty<float>(), new ArrayWriter<float>()));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "HelixClearance",
                () => IsToolActive(m_Helix) ? m_Helix.GetCurrentClearance() : 9f));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "HelixClearanceStepValue",
                () => IsToolActive(m_Helix) ? m_Helix.GetClearanceStepSize() : 2f));
            AddBinding(new ValueBinding<float[]>(ModId, "HelixClearanceStepArray",
                m_Helix?.m_ClearanceSteps ?? Array.Empty<float>(), new ArrayWriter<float>()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "HelixIsOneWaySupported",
                () => IsToolActive(m_Helix) && m_Helix.IsCurrentPrefabValidForOneWayPattern()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "HelixIsClockwise",
                () => !IsToolActive(m_Helix) || m_Helix.GetIsClockwise()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "HelixAnarchyInstalled",
                () => IsToolActive(m_Helix) && MertHelixBuildOption.IsAnarchyInstalled));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "HelixBuildMode",
                () => IsToolActive(m_Helix) ? (int)MertHelixBuildOption.Current : 0));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ShowHelixCtrlWheelHint",
                () => Mod.settings != null && Mod.settings.UseCtrlWheelForHelixTurnAdjustment));

            AddBinding(new TriggerBinding<int>(ModId, "HelixSetBuildMode", mode => MertHelixBuildOption.Select((HelixBuildMode)mode)));
            AddBinding(new TriggerBinding(ModId, "HelixDiameterUp", () => m_Helix?.QueueDiameterChange(+1)));
            AddBinding(new TriggerBinding(ModId, "HelixDiameterDown", () => m_Helix?.QueueDiameterChange(-1)));
            AddBinding(new TriggerBinding<int>(ModId, "HelixDiameterStep", val => m_Helix?.QueueSetDiameterStep(val)));
            AddBinding(new TriggerBinding<float>(ModId, "SetHelixDiameter", val =>
            {
                m_Helix?.QueueSetDiameter(val);
            }));
            AddBinding(new TriggerBinding(ModId, "HelixTurnsUp", () => m_Helix?.QueueTurnChange(+1)));
            AddBinding(new TriggerBinding(ModId, "HelixTurnsDown", () => m_Helix?.QueueTurnChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "HelixTurnStep", val => m_Helix?.QueueSetTurnStep(val)));
            AddBinding(new TriggerBinding<float>(ModId, "SetHelixTurn", val =>
            {
                m_Helix?.QueueSetTurn(val);
            }));
            AddBinding(new TriggerBinding(ModId, "HelixClearanceUp", () => m_Helix?.QueueClearanceChange(+1)));
            AddBinding(new TriggerBinding(ModId, "HelixClearanceDown", () => m_Helix?.QueueClearanceChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetHelixClearance", val =>
            {
                m_Helix?.QueueSetClearance(val);
            }));
            AddBinding(new TriggerBinding<float>(ModId, "HelixClearanceStep", val => m_Helix?.QueueSetClearanceStep(val)));
            AddBinding(new TriggerBinding(ModId, "HelixToggleDirection", () => m_Helix?.QueueToggleDirection()));
        }

        /// <summary>
        /// Registers UI bindings and triggers for the Soft Block tool.
        /// </summary>
        private void RegisterSoftBlockBindings()
        {
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "SoftBlockWidth",
                () => IsToolActive(m_SoftBlock) ? m_SoftBlock.GetCurrentWidth() : 96f));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "SoftBlockStepValue",
                () => IsToolActive(m_SoftBlock) ? m_SoftBlock.GetStepSize() : 8));
            AddBinding(new ValueBinding<int[]>(ModId, "SoftBlockStepArray",
                m_SoftBlock?.m_Steps ?? Array.Empty<int>(), new ArrayWriter<int>()));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "SoftBlockLength",
                () => IsToolActive(m_SoftBlock) ? m_SoftBlock.GetCurrentLength() : 192f));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "SoftBlockLengthLocked",
                () => IsToolActive(m_SoftBlock) && m_SoftBlock.GetLengthLocked()));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "GetBorderRadius",
                () => IsToolActive(m_SoftBlock) ? m_SoftBlock.GetCurrentBorderRadius() : 5f));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "SoftBlockStraightCorners",
                () => IsToolActive(m_SoftBlock) && m_SoftBlock.GetUseStraightCorners()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "SoftBlockStraightCornersSupported",
                () => IsToolActive(m_SoftBlock) && m_SoftBlock.IsStraightCornersSupported()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "SoftBlockIsOneWaySupported",
                () => IsToolActive(m_SoftBlock) && m_SoftBlock.IsCurrentPrefabValidForOneWayPattern()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ShowSoftBlockCtrlWheelHint",
                () => Mod.settings != null && Mod.settings.UseCtrlWheelForSoftBlockBorderRadius));

            AddBinding(new TriggerBinding(ModId, "SoftBlockWidthUp", () => m_SoftBlock?.QueueWidthChange(+1)));
            AddBinding(new TriggerBinding(ModId, "SoftBlockWidthDown", () => m_SoftBlock?.QueueWidthChange(-1)));
            AddBinding(new TriggerBinding<int>(ModId, "SoftBlockWidthStep", val => m_SoftBlock?.QueueSetWidthStep(val)));
            AddBinding(new TriggerBinding<float>(ModId, "SetSoftBlockWidth", val =>
            {
                m_SoftBlock?.QueueSetWidth(val);
            }));

            AddBinding(new TriggerBinding(ModId, "SoftBlockLengthUp", () => m_SoftBlock?.QueueLengthChange(+1)));
            AddBinding(new TriggerBinding(ModId, "SoftBlockLengthDown", () => m_SoftBlock?.QueueLengthChange(-1)));
            AddBinding(new TriggerBinding(ModId, "SoftBlockToggleLengthLock", () => m_SoftBlock?.QueueToggleLengthLock()));
            AddBinding(new TriggerBinding<float>(ModId, "SetSoftBlockLength", val =>
            {
                m_SoftBlock?.QueueSetLength(val);
            }));

            AddBinding(new TriggerBinding<float>(ModId, "SetBorderRadius", value => m_SoftBlock?.SetBorderRadiusFromUi(value)));
            AddBinding(new TriggerBinding(ModId, "BeginBorderRadiusDrag", () => m_SoftBlock?.BeginBorderRadiusDrag()));
            AddBinding(new TriggerBinding<float>(ModId, "SetSoftBlockBorderRadius", val =>
            {
                m_SoftBlock?.QueueSetBorderRadius(val);
            }));

            AddBinding(new TriggerBinding(ModId, "EndBorderRadiusDrag", () => m_SoftBlock?.EndBorderRadiusDrag()));
            AddBinding(new TriggerBinding(ModId, "SoftBlockToggleStraightCorners", () => m_SoftBlock?.QueueToggleStraightCorners()));
        }

        /// <summary>
        /// Registers UI bindings and triggers for the Grid tool.
        /// </summary>
        private void RegisterGridBindings()
        {
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "GridBlockWidth",
                () => IsToolActive(m_Grid) ? m_Grid.GetCurrentBlockWidthU() : 12));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "GridBlockLength",
                () => IsToolActive(m_Grid) ? m_Grid.GetCurrentBlockLengthU() : 12));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "GridColumns",
                () => IsToolActive(m_Grid) ? m_Grid.GetCurrentColumns() : 2));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "GridRows",
                () => IsToolActive(m_Grid) ? m_Grid.GetCurrentRows() : 2));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "GridAlternating",
                () => IsToolActive(m_Grid) && m_Grid.GetIsAlternating()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "GridOrientationLeftBottom",
                () => IsToolActive(m_Grid) && m_Grid.GetIsOrientationLeftBottom()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "GridIsOneWaySupported",
                () => IsToolActive(m_Grid) && m_Grid.IsCurrentPrefabValidForOneWayPattern()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "SuppressTrafficLights",
                () => GetEnabledTool() != null && MertToolState.SuppressTrafficLights));

            AddBinding(new TriggerBinding(ModId, "GridBlockWidthUp", () => m_Grid?.QueueBlockWidthChange(+1)));
            AddBinding(new TriggerBinding(ModId, "GridBlockWidthDown", () => m_Grid?.QueueBlockWidthChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetGridBlockWidth", val =>
            {
                m_Grid?.QueueSetBlockWidth(val);
            }));

            AddBinding(new TriggerBinding(ModId, "GridBlockLengthUp", () => m_Grid?.QueueBlockLengthChange(+1)));
            AddBinding(new TriggerBinding(ModId, "GridBlockLengthDown", () => m_Grid?.QueueBlockLengthChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetGridBlockLength", val =>
            {
                m_Grid?.QueueSetBlockLength(val);
            }));

            AddBinding(new TriggerBinding(ModId, "GridColumnsUp", () => m_Grid?.QueueColsChange(+1)));
            AddBinding(new TriggerBinding(ModId, "GridColumnsDown", () => m_Grid?.QueueColsChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetGridColumns", val =>
            {
                m_Grid?.QueueSetColumns(val);
            }));

            AddBinding(new TriggerBinding(ModId, "GridRowsUp", () => m_Grid?.QueueRowsChange(+1)));
            AddBinding(new TriggerBinding(ModId, "GridRowsDown", () => m_Grid?.QueueRowsChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetGridRows", val =>
            {
                m_Grid?.QueueSetRows(val);
            }));

            AddBinding(new TriggerBinding(ModId, "GridToggleAlternating", () => m_Grid?.QueueToggleAlternating()));
            AddBinding(new TriggerBinding(ModId, "GridToggleOrientation", () => m_Grid?.QueueToggleOrientation()));
            AddBinding(new TriggerBinding(ModId, "ToggleSuppressTrafficLights", () =>
            {
                MertToolState.SuppressTrafficLights = !MertToolState.SuppressTrafficLights;
                GetEnabledTool()?.QueuePreviewRebuild();
            }));
        }

        /// <summary>
        /// Registers UI bindings, parallel mirror sync, and triggers for the Quick Span tool.
        /// </summary>
        private void RegisterSpanBindings()
        {
            // Parallel Mirror Bindings (QuickSpan / NetToolSystem sync)
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ParallelActive",
                () => IsToolActive(m_QuickSpan) && m_QuickSpan.IsParallelModeActive()));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "ParallelCount",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetParallelCount() : 0));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "ParallelOffsetUnits",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetParallelOffsetUnits() : 0f));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ParallelSwitchSide",
                () => IsToolActive(m_QuickSpan) && m_QuickSpan.GetParallelSwitchSide()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ParallelPositiveSide",
                () => !IsToolActive(m_QuickSpan) || m_QuickSpan.GetParallelPositiveSide()));

            AddUpdateBinding(new GetterValueBinding<float>(ModId, "AutoMaxSlopePercent",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetAutoMaxSlopePercent() : 20));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "QuickSpanAutoAdjust",
                () => IsToolActive(m_QuickSpan) && m_QuickSpan.GetAutoSlopeEnabled()));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "QuickSpanRamp1Length",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetBuiltRamp1Length() : 50));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "QuickSpanRamp2Length",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetBuiltRamp2Length() : 50));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "QuickSpanRamp2Locked",
                () => IsToolActive(m_QuickSpan) && m_QuickSpan.GetRamp2Locked()));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "QuickSpanRampLengthStepValue",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetRampLengthStepSize() : 8f));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "QuickSpanSpanLength",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetSpanLength() : 48));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "QuickSpanSpanLengthStepValue",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetSpanLengthStepSize() : 8f));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "QuickSpanSpanElevation",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetSpanElevation() : 10f));
            AddBinding(new ValueBinding<float[]>(ModId, "QuickSpanLengthStepArray",
                m_QuickSpan?.m_LengthSteps ?? Array.Empty<float>(), new ArrayWriter<float>()));
            AddUpdateBinding(new GetterValueBinding<float>(ModId, "QuickSpanHeightStepValue",
                () => IsToolActive(m_QuickSpan) ? m_QuickSpan.GetHeightStepSize() : 2.5f));
            AddBinding(new ValueBinding<float[]>(ModId, "QuickSpanHeightStepArray",
                m_QuickSpan?.m_HeightSteps ?? Array.Empty<float>(), new ArrayWriter<float>()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "QuickSpanIsOneWaySupported",
                () => IsToolActive(m_QuickSpan) && m_QuickSpan.IsCurrentPrefabValidForOneWayPattern()));
            AddUpdateBinding(new GetterValueBinding<int>(ModId, "QuickSpanFillMode",
                () => IsToolActive(m_QuickSpan) ? (int)m_QuickSpan.GetFillMode() : 0));

            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "SpanAlternating",
                () => IsToolActive(m_QuickSpan) && m_QuickSpan.GetIsAlternating()));
            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "IsPerpendicularSnapActive",
                () => GetEnabledTool()?.IsPerpendicularSnapEnabled() ?? false));

            AddUpdateBinding(new GetterValueBinding<bool>(ModId, "ShowQuickSpanCtrlWheelHint",
                () => Mod.settings != null && Mod.settings.UseCtrlWheelForSpanLengthAdjustment));

            AddBinding(new TriggerBinding(ModId, "ToggleParallelMode",
                () => GetEnabledTool()?.ToggleParallelModeFromUi()));
            AddBinding(new TriggerBinding<float>(ModId, "SetParallelOffsetStep",
                delta => GetEnabledTool()?.SetParallelOffsetStepFromUi(delta)));
            AddBinding(new TriggerBinding<float>(ModId, "SetQuickSpanMaxSlope", val =>
            {
                m_QuickSpan?.QueueSetMaxSlope(val);
            }));
            AddBinding(new TriggerBinding(ModId, "AutoMaxSlopeDec", () => m_QuickSpan?.QueueAutoMaxSlopeChange(-1)));
            AddBinding(new TriggerBinding(ModId, "AutoMaxSlopeInc", () => m_QuickSpan?.QueueAutoMaxSlopeChange(1)));
            AddBinding(new TriggerBinding(ModId, "QuickSpanToggleAutoAdjust", () => m_QuickSpan?.QueueToggleAutoSlope()));
            AddBinding(new TriggerBinding(ModId, "SpanToggleAlternating", () => m_QuickSpan?.QueueToggleAlternating()));
            AddBinding(new TriggerBinding(ModId, "QuickSpanRamp1Up", () => m_QuickSpan?.QueueRamp1Change(+1)));
            AddBinding(new TriggerBinding(ModId, "QuickSpanRamp1Down", () => m_QuickSpan?.QueueRamp1Change(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetQuickSpanRamp1Length", val =>
            {
                m_QuickSpan?.QueueSetRamp1Length(val);
            }));
            AddBinding(new TriggerBinding(ModId, "QuickSpanRamp2Up", () => m_QuickSpan?.QueueRamp2Change(+1)));
            AddBinding(new TriggerBinding(ModId, "QuickSpanRamp2Down", () => m_QuickSpan?.QueueRamp2Change(-1)));
            AddBinding(new TriggerBinding<int>(ModId, "QuickSpanRampLengthStep", val => m_QuickSpan?.QueueSetRampLengthStep(val)));
            AddBinding(new TriggerBinding<int>(ModId, "QuickSpanSpanLengthStep", val => m_QuickSpan?.QueueSetSpanLengthStep(val)));
            AddBinding(new TriggerBinding<float>(ModId, "SetQuickSpanRamp2Length", val =>
            {
                m_QuickSpan?.QueueSetRamp2Length(val);
            }));
            AddBinding(new TriggerBinding(ModId, "QuickSpanToggleRamp2Lock", () => m_QuickSpan?.QueueToggleRamp2Lock()));
            AddBinding(new TriggerBinding(ModId, "QuickSpanSpanLengthUp", () => m_QuickSpan?.QueueSpanLengthChange(+1)));
            AddBinding(new TriggerBinding(ModId, "QuickSpanSpanLengthDown", () => m_QuickSpan?.QueueSpanLengthChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "SetQuickSpanLength", val =>
            {
                m_QuickSpan?.QueueSetSpanLength(val);
            }));
            AddBinding(new TriggerBinding(ModId, "QuickSpanSpanElevationUp", () => m_QuickSpan?.QueueSpanElevationChange(+1)));
            AddBinding(new TriggerBinding(ModId, "QuickSpanSpanElevationDown", () => m_QuickSpan?.QueueSpanElevationChange(-1)));

            AddBinding(new TriggerBinding<float>(ModId, "SetQuickSpanElevation", val =>
            {
                m_QuickSpan?.QueueSetSpanElevation(val);
            }));
            AddBinding(new TriggerBinding(ModId, "QuickSpanFillModeUp", () => m_QuickSpan?.QueueFillModeChange(+1)));
            AddBinding(new TriggerBinding(ModId, "QuickSpanFillModeDown", () => m_QuickSpan?.QueueFillModeChange(-1)));
            AddBinding(new TriggerBinding<float>(ModId, "QuickSpanHeightStep", val => m_QuickSpan?.QueueSetHeightStep(val)));
            AddBinding(new TriggerBinding(ModId, "TogglePerpendicularSnap", () => GetEnabledTool()?.QueuePerpendicularSnapToggle()));
        }
        #endregion

        #region Hotkeys & Tool Event Handling
        /// <summary>
        /// Evaluates undo, redo, focus pulse, and tool-open hotkeys for the current frame.
        /// </summary>
        private void ProcessHotkeys()
        {
            MertBaseToolSystem activeTool = GetActiveCustomTool();

            if (activeTool != null)
            {
                if (m_UndoToolParameterAction != null && m_UndoToolParameterAction.WasPressedThisFrame())
                    activeTool.UndoToolParameter();

                if (m_RedoToolParameterAction != null && m_RedoToolParameterAction.WasPressedThisFrame())
                    activeTool.RedoToolParameter();

                if (m_FocusLastNumericFieldAction != null && m_FocusLastNumericFieldAction.WasPressedThisFrame())
                    m_FocusPulseBinding.Update(m_FocusPulseBinding.value + 1);

                if (m_FocusLastNumericFieldAction != null && m_FocusLastNumericFieldAction.WasPressedThisFrame())
                    m_FocusPulseBinding.Update(m_FocusPulseBinding.value + 1);
                return;
            }

            if (m_OpenShapeToolAction != null && m_OpenShapeToolAction.WasPressedThisFrame())
                OpenToolFromHotkey(m_Shape?.ToolId);

            if (m_OpenHelixToolAction != null && m_OpenHelixToolAction.WasPressedThisFrame())
                OpenToolFromHotkey(m_Helix?.ToolId);

            if (m_OpenSoftBlockToolAction != null && m_OpenSoftBlockToolAction.WasPressedThisFrame())
                OpenToolFromHotkey(m_SoftBlock?.ToolId);

            if (m_OpenGridToolAction != null && m_OpenGridToolAction.WasPressedThisFrame())
                OpenToolFromHotkey(m_Grid?.ToolId);

            if (m_OpenSpanToolAction != null && m_OpenSpanToolAction.WasPressedThisFrame())
                OpenToolFromHotkey(m_QuickSpan?.ToolId);
        }

        /// <summary>
        /// Enables a proxy input action if it is non-null.
        /// </summary>
        private static void EnableAction(ProxyAction action)
        {
            if (action != null)
                action.shouldBeEnabled = true;
        }

        /// <summary>
        /// Requests disabling all custom tools with the given exit mode.
        /// </summary>
        private void CloseTools(ToolExitMode exitMode)
        {
            m_Shape?.RequestDisable(exitMode);
            m_Helix?.RequestDisable(exitMode);
            m_SoftBlock?.RequestDisable(exitMode);
            m_Grid?.RequestDisable(exitMode);
            m_QuickSpan?.RequestDisable(exitMode);
        }

        /// <summary>
        /// Closes active custom tools when switching to external tools such as Road Builder.
        /// </summary>
        private void OnToolChanged(ToolBaseSystem tool)
        {
            ModRuntime.Log($"[DIAG] frame={UnityEngine.Time.frameCount} tool={tool?.toolID}"); // TEST
            if (IsRoadBuilderTool(tool))
                CloseTools(ToolExitMode.UserSelectionClose);
        }

        /// <summary>
        /// Activates the requested tool from a hotkey if its prefab is valid and it is not already enabled.
        /// </summary>
        private void OpenToolFromHotkey(string toolId)
        {
            if (string.IsNullOrEmpty(toolId))
                return;

            MertBaseToolSystem target = GetToolById(toolId);
            if (target == null || target.ToolEnabled || !target.IsCurrentPrefabValid())
                return;

            target.SetToolState(true);
        }
        #endregion

        #region Tool Lookup & State Queries
        /// <summary>
        /// Returns whether the given tool system is non-null and currently enabled.
        /// </summary>
        private bool IsToolActive(MertBaseToolSystem tool) => tool != null && tool.ToolEnabled;

        /// <summary>
        /// Resolves a custom tool system instance by its tool identifier.
        /// </summary>
        private MertBaseToolSystem GetToolById(string toolId)
        {
            if (m_Shape != null && m_Shape.ToolId == toolId) return m_Shape;
            if (m_Helix != null && m_Helix.ToolId == toolId) return m_Helix;
            if (m_SoftBlock != null && m_SoftBlock.ToolId == toolId) return m_SoftBlock;
            if (m_Grid != null && m_Grid.ToolId == toolId) return m_Grid;
            if (m_QuickSpan != null && m_QuickSpan.ToolId == toolId) return m_QuickSpan;
            return null;
        }

        /// <summary>
        /// Returns the currently enabled custom tool system, if any.
        /// </summary>
        private MertBaseToolSystem GetActiveCustomTool()
        {
            if (IsToolActive(m_Shape)) return m_Shape;
            if (IsToolActive(m_Helix)) return m_Helix;
            if (IsToolActive(m_SoftBlock)) return m_SoftBlock;
            if (IsToolActive(m_Grid)) return m_Grid;
            if (IsToolActive(m_QuickSpan)) return m_QuickSpan;
            return null;
        }

        /// <summary>
        /// Returns the currently enabled tool system for shared UI bindings.
        /// </summary>
        private MertBaseToolSystem GetEnabledTool() => GetActiveCustomTool();

        /// <summary>
        /// Returns the elevation step array for the active tool or the default fallback.
        /// </summary>
        private float[] GetCurrentElevationSteps()
        {
            if (IsToolActive(m_Shape)) return m_Shape.GetElevationStepArray();
            if (IsToolActive(m_Helix)) return m_Helix.GetElevationStepArray();
            if (IsToolActive(m_SoftBlock)) return m_SoftBlock.GetElevationStepArray();
            if (IsToolActive(m_Grid)) return m_Grid.GetElevationStepArray();
            if (IsToolActive(m_QuickSpan)) return m_QuickSpan.GetElevationStepArray();

            return s_DefaultElevationSteps;
        }

        /// <summary>
        /// Checks whether the active tool context and selected prefab permit showing the toolbox.
        /// </summary>
        private bool GetIsToolBoxAllowed()
        {
            bool prefabValid =
                (m_Shape != null && m_Shape.IsCurrentPrefabValid()) ||
                (m_Helix != null && m_Helix.IsCurrentPrefabValid()) ||
                (m_SoftBlock != null && m_SoftBlock.IsCurrentPrefabValid()) ||
                (m_Grid != null && m_Grid.IsCurrentPrefabValid()) ||
                (m_QuickSpan != null && m_QuickSpan.IsCurrentPrefabValid());

            if (!prefabValid)
                return false;

            bool anyToolEnabled = GetEnabledTool() != null;
            bool toolContextValid = m_ToolSystem != null && (m_ToolSystem.activeTool is NetToolSystem || anyToolEnabled);

            return prefabValid && toolContextValid;
        }

        /// <summary>
        /// Checks whether the given tool is Road Builder.
        /// </summary>
        public static bool IsRoadBuilderTool(ToolBaseSystem tool)
        {
            if (tool == null)
                return false;

            return string.Equals(tool.GetType().Name, "RoadBuilderToolSystem", StringComparison.OrdinalIgnoreCase);
        }
        #endregion

        #region Stale Stamp Recovery
        /// <summary>
        /// Releases a leftover runtime stamp after a reload if its backing ECS entity no longer exists.
        /// </summary>
        private void TryReleaseStaleStampAfterReload()
        {
            if (m_ToolSystem == null || MertToolState.HasReleasedStaleObjectToolThisFrame)
                return;

            var objectTool = World.GetExistingSystemManaged<ObjectToolSystem>();
            if (objectTool == null || m_ToolSystem.activeTool != objectTool)
                return;

            PrefabBase currentPrefab;
            try { currentPrefab = objectTool.GetPrefab(); }
            catch { return; }

            if (currentPrefab == null || !MertToolbarHandoffMemory.IsCurrentStamp(currentPrefab))
                return;

            var prefabSystem = World.GetExistingSystemManaged<PrefabSystem>();
            if (prefabSystem == null)
                return;

            Entity stampEntity = prefabSystem.GetEntity(currentPrefab);
            bool entityAlive = stampEntity != Entity.Null && World.EntityManager.Exists(stampEntity);

            if (!entityAlive)
            {
                MertToolState.HasReleasedStaleObjectToolThisFrame = true;
                CloseTools(ToolExitMode.VanillaToolbarClear);
            }
        }
        #endregion

        #region Preset System
        /// <summary>
        /// Refreshes the preset list binding for the active tool and selected road prefab.
        /// </summary>
        private void RefreshPresetListBinding()
        {
            MertBaseToolSystem tool = GetActiveCustomTool();
            NetPrefab prefab = tool?.GetCurrentSelectedNetPrefabForUi();
            if (tool == null || prefab == null)
            {
                m_PresetListBinding?.Update("");
                return;
            }

            List<MertToolPreset> presets = MertToolPresetStorage.LoadPresets(tool.ToolId, prefab.name);
            string value = string.Join(";", presets.Select(p => $"{ToPresetDisplayLabel(p.DisplayName)}|{p.DisplayName}"));
            m_PresetListBinding?.Update(value);
        }

        /// <summary>
        /// Converts a preset display name into a space-separated UI label.
        /// </summary>
        private static string ToPresetDisplayLabel(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "" : value.Replace("_", " ");
        }
        #endregion

        #region Helpers & UI Formatting Utilities
        /// <summary>
        /// Formats the active tool identifier and name for the UI binding.
        /// </summary>
        private string GetActiveToolPipe()
        {
            MertBaseToolSystem active = GetActiveCustomTool();
            return active != null ? $"{active.ToolId}|{active.ToolName}" : "None|None";
        }

        /// <summary>
        /// Builds the pipe-delimited list of tools available for the currently selected prefab.
        /// </summary>
        private string GetToolListPipe()
        {
            NetPrefab current =
                m_Helix?.GetCurrentSelectedNetPrefabForUi() ??
                m_SoftBlock?.GetCurrentSelectedNetPrefabForUi();

            bool isTrackLike = current != null && MertBaseToolSystem.IsTrackLikePrefab(current);
            bool isPierLike = current != null && MertBaseToolSystem.IsPierLikePrefab(current);

            if (isTrackLike)
                return m_SoftBlock != null ? $"{m_SoftBlock.ToolId}|{m_SoftBlock.ToolName}|{m_SoftBlock.ToolId}" : "";

            if (isPierLike)
                return m_Helix != null ? $"{m_Helix.ToolId}|{m_Helix.ToolName}|{m_Helix.ToolId}" : "";

            List<string> parts = new();
            if (m_Shape != null) parts.Add($"{m_Shape.ToolId}|{m_Shape.ToolName}|{m_Shape.ToolId}");
            if (m_Helix != null) parts.Add($"{m_Helix.ToolId}|{m_Helix.ToolName}|{m_Helix.ToolId}");
            if (m_SoftBlock != null) parts.Add($"{m_SoftBlock.ToolId}|{m_SoftBlock.ToolName}|{m_SoftBlock.ToolId}");
            if (m_Grid != null) parts.Add($"{m_Grid.ToolId}|{m_Grid.ToolName}|{m_Grid.ToolId}");
            if (m_QuickSpan != null) parts.Add($"{m_QuickSpan.ToolId}|{m_QuickSpan.ToolName}|{m_QuickSpan.ToolId}");

            return string.Join(";", parts);
        }

        /// <summary>
        /// Pushes the latest available tool list to the UI binding.
        /// </summary>
        private void RefreshToolListBinding()
        {
            m_ToolListBinding?.Update(GetToolListPipe());
        }

        /// <summary>
        /// Builds the status text shown in the toolbox footer for the active tool.
        /// </summary>
        private string GetActionStatusText()
        {
            if (IsToolActive(m_Shape))
            {
                ShapeMetrics m = m_Shape.GetCurrentShapeMetrics();
                return $"Outer: {FormatSmart(m.OuterDimensionUnits)}U ({FormatSmart(m.OuterDimensionMeters)}m) - " +
                       $"Inner: {FormatSmart(m.InnerDimensionUnits)}U ({FormatSmart(m.InnerDiameterMeters)}m)";
            }
            if (IsToolActive(m_Helix))
            {
                return $"Diameter: {FormatSmart(m_Helix.GetCurrentDiameter())}m - " +
                       $"Turns: {FormatSmart(m_Helix.GetCurrentTurns())} - " +
                       $"Clearance: {FormatSmart(m_Helix.GetCurrentClearance())}m";
            }
            if (IsToolActive(m_SoftBlock))
            {
                return $"Width: {FormatSmart(m_SoftBlock.GetCurrentWidth())}m - " +
                       $"Length: {FormatSmart(m_SoftBlock.GetCurrentLength())}m - " +
                       $"Radius: {FormatSmart(m_SoftBlock.GetCurrentBorderRadius())}";
            }
            if (IsToolActive(m_Grid))
            {
                return $"Width: {FormatSmart(m_Grid.GetCurrentBlockWidthU())}U - " +
                       $"Length: {FormatSmart(m_Grid.GetCurrentBlockLengthU())}U - " +
                       $"Rows: {FormatSmart(m_Grid.GetCurrentRows())} - " +
                       $"Columns: {FormatSmart(m_Grid.GetCurrentColumns())}";
            }

            string baseText = $"Overall Length: {FormatSmart(m_QuickSpan.GetOverallLength())}m - " +
                                  $"Span Height: {FormatSmart(m_QuickSpan.GetSpanElevation())}m";

            if (m_QuickSpan.TryGetMeasuredRampSlopePercentages(out float ramp1Pct, out float ramp2Pct))
            {
                return $"{baseText}||" +
                       $"(Ramp 1 Slope: {ramp1Pct.ToString("0.0", CultureInfo.InvariantCulture)}% - " +
                       $"Ramp 2 Slope: {ramp2Pct.ToString("0.0", CultureInfo.InvariantCulture)}%)";
            }
            return string.Empty;
        }

        private static string FormatSmart(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static string FormatSmart(int value) => value.ToString(CultureInfo.InvariantCulture);
        #endregion

    }
}