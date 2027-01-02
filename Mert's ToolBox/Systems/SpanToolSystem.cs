using Colossal.Mathematics;
using Game.Prefabs;
using Game.Tools;
using MertsToolBox.Core;
using MertsToolBox.Management;
using MertsToolBox.Utilities.Preset;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace MertsToolBox.Systems
{
    /// <summary>Determines how the terrain beneath ramps and entry tails is filled.</summary>
    public enum SpanFillMode
    {
        None = 0,
        Quay = 1,
        GroundFill = 2
    }

    public partial class SpanToolSystem : MertBaseToolSystem
    {
        #region Constants & Types
        private const int k_MinSectionLength = 8;
        private const int k_MaxSectionLength = 2000;
        private const int k_MaxSegmentLength = 80;
        private const float k_MaxHeight = 50f;

        private const float k_NarrowRoadWidth = 8f;
        private const float k_NarrowRoadSlope = 0.30f;
        private const float k_WideRoadSlope = 0.20f;

        private const int k_MinRampLength = 16;
        private const float k_MinStraightLength = 8f;
        private const float k_FallbackRoadWidth = 8f;

        private const System.Reflection.BindingFlags k_Reflection =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

        /// <summary>
        /// Configuration for one ramp end. Heights are measured in meters relative to the ground (tool elevation).
        /// TailTipHeight : height of the outer tail tip touching the road.
        /// RampEndHeight : height of the lower ramp end (where it meets the tail).
        ///                 float.NaN = automatic (tail blends smoothly into the ramp).
        ///                 When there is no tail, the road end sits directly at this height.
        /// TailLengthPerRoadWidth : tail length = road width * this value. 0 = no tail.
        /// </summary>
        private readonly struct EndProfile
        {
            public readonly float TailTipHeight;
            public readonly float RampEndHeight;
            public readonly float TailLengthPerRoadWidth;

            public EndProfile(float tailTipHeight, float rampEndHeight, float tailLengthPerRoadWidth)
            {
                TailTipHeight = tailTipHeight;
                RampEndHeight = rampEndHeight;
                TailLengthPerRoadWidth = tailLengthPerRoadWidth;
            }
        }
        #endregion

        #region Fields & Properties
        // ---------------- CALIBRATION ----------------
        private static readonly EndProfile s_OverpassEnd = new(
            tailTipHeight: 0f,
            rampEndHeight: 1f,
            tailLengthPerRoadWidth: 1.5f);

        private static readonly EndProfile s_UnderpassEnd = new(
            tailTipHeight: 0f,
            rampEndHeight: -1.5f,
            tailLengthPerRoadWidth: 1.5f);
        // --------------------------------------------------

        public readonly float[] m_LengthSteps = new float[] { 16, 8, 4, 2 };
        private int m_CurrentRampLengthStepIndex = 1;
        private int m_CurrentSpanLengthStepIndex = 1;

        public readonly float[] m_HeightSteps = new float[] { 10f, 5f, 2.5f, 1.25f };
        private int m_CurrentHeightStepIndex = 1;

        private int m_CurrentSessionRamp1Length = -1;
        private int m_CurrentSessionRamp2Length = -1;
        private int m_CurrentSessionSpanLength = -1;
        private float m_CurrentSessionSpanElevation = float.NaN;

        private bool? m_Ramp2Locked;
        private bool m_PendingToggleRamp2Lock = false;

        private int m_PendingRamp1Change = 0;
        private int m_PendingRamp2Change = 0;
        private int m_PendingSpanLengthChange = 0;
        private int m_PendingSpanElevationChange = 0;

        private float? m_PendingSetMaxSlope = null;
        private int? m_PendingSetRamp1Length = null;
        private int? m_PendingSetRamp2Length = null;
        private int? m_PendingSetSpanLength = null;
        private float? m_PendingSetSpanElevation = null;

        private int m_TargetRampLengthStep = -1;
        private int m_TargetSpanLengthStep = -1;
        private float m_TargetHeightStep = -1f;

        private bool m_IsAlternating = false;
        private bool m_PendingToggleAlternating = false;

        private PrefabSystem m_SlopePrefabSystem;

        private SpanFillMode? m_FillMode = null;
        private int m_PendingFillModeChange = 0;
        private float m_SpanLocalY = 0f;
        private bool m_HasSpanLevel = false;
        private bool m_KeepRampLengths = false;

        private static bool? s_SpanSnapGeometryOverride;

        private static readonly System.Reflection.FieldInfo s_LastRaycastField =
            typeof(ObjectToolSystem).GetField("m_LastRaycastPoint", k_Reflection);
        private static readonly System.Reflection.FieldInfo s_RotationField =
            typeof(ObjectToolSystem).GetField("m_Rotation", k_Reflection);

        private bool m_PerpendicularSnapEnabled = false;
        private bool m_HasPerpYawLock = false;
        private float m_LockedPerpYawRad = 0f;
        private Entity m_LastPerpTargetEdge = Entity.Null;

        public override string ToolId => "QuickSpan";
        public override string ToolName => "Quick Span";
        protected override bool RequiresSnapEnforcement => true;
        protected override bool DefaultSnapEnabledOnActivate => false;
        protected override bool SupportsFlatten => false;
        #endregion

        #region Tool State & Lifecycle
        /// <summary>
        /// Hydrates cached tool settings and queues an initial preview rebuild when activated.
        /// </summary>
        protected override void OnToolActivated()
        {
            _ = GetAutoSlopeEnabled();
            _ = GetAutoMaxSlopePercent();
            _ = GetRamp1Length();
            _ = GetRamp2Locked();
            _ = GetRamp2Length();
            _ = GetSpanLength();
            _ = GetSpanElevation();
            _ = GetFillMode();

            QueuePreviewRebuild();
        }

        /// <summary>
        /// Resets perpendicular snap locks and measured ramp slopes when deactivated.
        /// </summary>
        protected override void OnToolDeactivated()
        {
            m_HasPerpYawLock = false;
            m_LastPerpTargetEdge = Entity.Null;
            m_LastRamp1Slope = float.NaN;
            m_LastRamp2Slope = float.NaN;
        }
        #endregion

        #region Preset System
        /// <summary>
        /// Captures the active span configuration and metadata into a preset snapshot.
        /// </summary>
        public override MertToolPreset CreatePresetSnapshot()
        {
            NetPrefab prefab = TryGetCurrentSelectedRoadPrefab();
            string prefabName = prefab?.name ?? "UnknownRoad";

            return new MertToolPreset
            {
                ToolId = ToolId,
                ToolName = ToolName,
                PrefabName = prefabName,

                DisplayName = SanitizeFileName(
                    $"{ToolId}_{prefabName}_R1-{m_CurrentSessionRamp1Length:0}m_Span{m_CurrentSessionSpanLength:0}m_R2-{m_CurrentSessionRamp2Length:0}m" +
                    $"_H{m_CurrentSessionSpanElevation:0.0}m" +
                    $"{(m_IsAlternating ? "_Alternating" : "")}" +
                    $"{(GetFillMode() != SpanFillMode.None ? "_" + m_FillMode : "")}" +
                    $"{(MertToolState.SuppressCrosswalks ? "_NoCrosswalks" : "")}"
                ),

                Values = new Dictionary<string, float>
                {
                    ["Ramp1Length"] = m_CurrentSessionRamp1Length,
                    ["Ramp2Length"] = m_CurrentSessionRamp2Length,
                    ["SpanLength"] = m_CurrentSessionSpanLength,
                    ["SpanElevation"] = m_CurrentSessionSpanElevation,
                    ["Alternating"] = m_IsAlternating ? 1f : 0f,
                    ["FillMode"] = (float)GetFillMode(),
                    ["NoCrosswalks"] = MertToolState.SuppressCrosswalks ? 1f : 0f
                }
            };
        }

        /// <summary>
        /// Applies a saved preset snapshot to the current session state and rebuilds the preview.
        /// </summary>
        public override void ApplyPresetSnapshot(MertToolPreset preset)
        {
            if (preset?.Values == null)
                return;

            // Elevations first: minimum ramp lengths depend on these.
            if (preset.Values.TryGetValue("SpanElevation", out float spanElevation))
                SetSpanElevation(spanElevation);

            if (preset.Values.TryGetValue("Ramp1Length", out float ramp1))
                SetRamp1Length((int)ramp1);

            if (preset.Values.TryGetValue("Ramp2Length", out float ramp2))
                SetRamp2Length((int)ramp2);

            if (preset.Values.TryGetValue("SpanLength", out float spanLength))
                SetSpanLength((int)spanLength);

            if (preset.Values.TryGetValue("Alternating", out float alternating))
                SetIsAlternating(alternating >= 0.5f);

            SpanFillMode fillMode = preset.Values.TryGetValue("FillMode", out float rawFillMode)
                ? (SpanFillMode)math.clamp((int)rawFillMode, 0, 2)
                : SpanFillMode.None;
            SetFillMode(fillMode);

            if (preset.Values.TryGetValue("NoCrosswalks", out float noCrosswalks))
                MertToolState.SuppressCrosswalks = noCrosswalks >= 0.5f;

            m_KeepRampLengths = true;

            EnforceRampLengths(GetMaxSlope(TryGetCurrentSelectedRoadPrefab()));
            QueuePreviewRebuild();
        }
        #endregion

        #region Input Queuing & State
        /// <summary>
        /// Synchronizes a single tool parameter from mod settings and queues a preview rebuild.
        /// </summary>
        protected override void RetrieveParametersFromSettings(int toolIndex, int paramIndex)
        {
            if (toolIndex != 5 || Mod.settings == null)
                return;

            bool needsSlopeEnforce = false;

            switch (paramIndex)
            {
                case 0:
                    SetAutoMaxSlopePercent(math.clamp(Mod.settings.DefaultSpanMaximumSlope, 5f, 20f));
                    needsSlopeEnforce = true;
                    break;

                case 1:
                    m_AutoSlope = Mod.settings.DefaultSpanAutoAdjust;
                    needsSlopeEnforce = true;
                    break;

                case 2:
                    int ramp = ClampLength(Mod.settings.DefaultSpanRampLength);
                    m_KeepRampLengths = false;
                    m_CurrentSessionRamp1Length = ramp;

                    if (GetRamp2Locked())
                        m_CurrentSessionRamp2Length = ramp;

                    needsSlopeEnforce = true;
                    break;

                case 3:
                    m_Ramp2Locked = Mod.settings.DefaultSpanLengthLock;
                    if (GetRamp2Locked())
                        m_CurrentSessionRamp2Length = GetRamp1Length();

                    needsSlopeEnforce = true;
                    break;

                case 4:
                    SetSpanLength(Mod.settings.DefaultSpanSpanLength);
                    break;

                case 5:
                    SetSpanElevation(Mod.settings.DefaultSpanElevation);
                    needsSlopeEnforce = true;
                    break;

                case 6:
                    SetFillMode((SpanFillMode)math.clamp(Mod.settings.DefaultSpanFillMode, 0, 2));
                    break;
            }

            if (needsSlopeEnforce)
                EnforceRampLengths(GetMaxSlope(TryGetCurrentSelectedRoadPrefab()));

            QueuePreviewRebuild();
        }

        /// <summary>
        /// Queues a relative adjustment to Ramp 1 length.
        /// </summary>
        public void QueueRamp1Change(int direction)
        {
            RegisterUndoForButton();
            m_PendingRamp1Change += direction;
        }

        /// <summary>
        /// Queues a relative adjustment to Ramp 2 length when unlocked.
        /// </summary>
        public void QueueRamp2Change(int direction)
        {
            if (GetRamp2Locked()) return;

            RegisterUndoForButton();
            m_PendingRamp2Change += direction;
        }

        /// <summary>
        /// Queues a toggle for locking Ramp 2 length to Ramp 1.
        /// </summary>
        public void QueueToggleRamp2Lock()
        {
            RegisterUndoForButton();
            m_PendingToggleRamp2Lock = true;
        }

        /// <summary>
        /// Queues a relative adjustment to the middle span length.
        /// </summary>
        public void QueueSpanLengthChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingSpanLengthChange += direction;
        }

        /// <summary>
        /// Queues a relative adjustment to the span elevation.
        /// </summary>
        public void QueueSpanElevationChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingSpanElevationChange += direction;
        }

        /// <summary>
        /// Queues a relative adjustment to the span fill mode.
        /// </summary>
        public void QueueFillModeChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingFillModeChange += direction;
        }

        /// <summary>
        /// Queues an explicit maximum auto-slope percentage.
        /// </summary>
        public void QueueSetMaxSlope(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetMaxSlope = math.clamp(value, 5f, 20f);
        }

        /// <summary>
        /// Queues an explicit length for Ramp 1.
        /// </summary>
        public void QueueSetRamp1Length(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetRamp1Length = ClampLength((int)math.round(value));
        }

        /// <summary>
        /// Queues an explicit length for Ramp 2 when unlocked.
        /// </summary>
        public void QueueSetRamp2Length(float value)
        {
            if (GetRamp2Locked() || !float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetRamp2Length = ClampLength((int)math.round(value));
        }

        /// <summary>
        /// Queues an explicit length for the middle span.
        /// </summary>
        public void QueueSetSpanLength(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetSpanLength = ClampLength((int)math.round(value));
        }

        /// <summary>
        /// Queues an explicit elevation for the span.
        /// </summary>
        public void QueueSetSpanElevation(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetSpanElevation = math.clamp(value, -k_MaxHeight, k_MaxHeight);
        }

        /// <summary>
        /// Queues a target step size for ramp length adjustments.
        /// </summary>
        public void QueueSetRampLengthStep(int value) => m_TargetRampLengthStep = value;

        /// <summary>
        /// Queues a target step size for span length adjustments.
        /// </summary>
        public void QueueSetSpanLengthStep(int value) => m_TargetSpanLengthStep = value;

        /// <summary>
        /// Queues a target step size for elevation adjustments.
        /// </summary>
        public void QueueSetHeightStep(float value) => m_TargetHeightStep = value;

        /// <summary>
        /// Queues toggling alternating one-way directions across parallel copies.
        /// </summary>
        public void QueueToggleAlternating()
        {
            if (!IsCurrentPrefabValidForOneWayPattern() || !IsParallelModeActive())
                return;

            RegisterUndoForButton();
            m_PendingToggleAlternating = true;
        }

        /// <summary>
        /// Queues toggling perpendicular snap alignment for the stamp.
        /// </summary>
        public override void QueuePerpendicularSnapToggle()
        {
            m_PerpendicularSnapEnabled = !m_PerpendicularSnapEnabled;
            if (!m_PerpendicularSnapEnabled)
                m_HasPerpYawLock = false;
        }

        /// <summary>
        /// Toggles the geometry snap override and refreshes the preview if active.
        /// </summary>
        public override void ToggleSnap()
        {
            bool current = s_SpanSnapGeometryOverride ?? false;
            s_SpanSnapGeometryOverride = !current;

            if (ToolEnabled)
                QueuePreviewRebuild();
        }

        /// <summary>
        /// Toggles alternating one-way direction state and refreshes the preview.
        /// </summary>
        public void ToggleAlternating()
        {
            SetIsAlternating(!m_IsAlternating);
        }
        #endregion

        #region Metrics & Data Retrieval
        /// <summary>
        /// Returns whether the geometry snap override is active.
        /// </summary>
        public override bool IsSnapGeometryEnabled() => s_SpanSnapGeometryOverride ?? false;

        /// <summary>
        /// Returns whether perpendicular snap alignment is active.
        /// </summary>
        public override bool IsPerpendicularSnapEnabled() => m_PerpendicularSnapEnabled;

        /// <summary>
        /// Returns whether Ramp 2 length is locked to Ramp 1.
        /// </summary>
        public bool GetRamp2Locked()
        {
            if (!m_Ramp2Locked.HasValue)
                m_Ramp2Locked = Mod.settings != null ? Mod.settings.DefaultSpanLengthLock : true;

            return m_Ramp2Locked.Value;
        }

        /// <summary>
        /// Returns the active fill mode, forcing None when in underpass mode.
        /// </summary>
        public SpanFillMode GetFillMode()
        {
            if (GetSpanElevation() < 0f)
                return SpanFillMode.None;

            if (!m_FillMode.HasValue && Mod.settings != null)
            {
                m_FillMode = (SpanFillMode)math.clamp(
                    Mod.settings.DefaultSpanFillMode,
                    (int)SpanFillMode.None,
                    (int)SpanFillMode.GroundFill
                );
            }

            return m_FillMode ?? SpanFillMode.None;
        }

        /// <summary>
        /// Returns the current session length for Ramp 1.
        /// </summary>
        public int GetRamp1Length()
        {
            if (m_CurrentSessionRamp1Length < 0f)
                m_CurrentSessionRamp1Length = Mod.settings != null ? Mod.settings.DefaultSpanRampLength : 50;
            return m_CurrentSessionRamp1Length;
        }

        /// <summary>
        /// Returns the current session length for Ramp 2, mirroring Ramp 1 when locked.
        /// </summary>
        public int GetRamp2Length()
        {
            if (m_CurrentSessionRamp2Length < 0f)
                m_CurrentSessionRamp2Length = Mod.settings != null ? Mod.settings.DefaultSpanRampLength : 50;

            if (GetRamp2Locked())
                m_CurrentSessionRamp2Length = GetRamp1Length();

            return m_CurrentSessionRamp2Length;
        }

        /// <summary>
        /// Returns the current session length for the middle span.
        /// </summary>
        public int GetSpanLength()
        {
            if (m_CurrentSessionSpanLength < 0f)
                m_CurrentSessionSpanLength = Mod.settings != null ? Mod.settings.DefaultSpanSpanLength : 48;
            return m_CurrentSessionSpanLength;
        }

        /// <summary>
        /// Returns the current session elevation for the span.
        /// </summary>
        public float GetSpanElevation()
        {
            if (float.IsNaN(m_CurrentSessionSpanElevation))
                m_CurrentSessionSpanElevation = Mod.settings != null ? Mod.settings.DefaultSpanElevation : 10f;

            return m_CurrentSessionSpanElevation;
        }

        /// <summary>
        /// Returns the total length across built ramps and the middle span.
        /// </summary>
        public float GetOverallLength() => GetBuiltRamp1Length() + GetSpanLength() + GetBuiltRamp2Length();

        /// <summary>
        /// Returns the active step size for ramp length adjustments.
        /// </summary>
        public float GetRampLengthStepSize() => GetCurrentStepValue(m_CurrentRampLengthStepIndex, m_LengthSteps);

        /// <summary>
        /// Returns the active step size for span length adjustments.
        /// </summary>
        public float GetSpanLengthStepSize() => GetCurrentStepValue(m_CurrentSpanLengthStepIndex, m_LengthSteps);

        /// <summary>
        /// Returns the active step size for elevation adjustments.
        /// </summary>
        public float GetHeightStepSize() => GetCurrentStepValue(m_CurrentHeightStepIndex, m_HeightSteps);

        /// <summary>
        /// Returns whether alternating one-way directions are enabled.
        /// </summary>
        public bool GetIsAlternating() => m_IsAlternating;

        /// <summary>
        /// Returns the last measured ramp slopes as percentages if available.
        /// </summary>
        public bool TryGetMeasuredRampSlopePercentages(out float ramp1Percent, out float ramp2Percent)
        {
            if (float.IsNaN(m_LastRamp1Slope) || float.IsNaN(m_LastRamp2Slope))
            {
                ramp1Percent = 0f;
                ramp2Percent = 0f;
                return false;
            }

            ramp1Percent = m_LastRamp1Slope * 100f;
            ramp2Percent = m_LastRamp2Slope * 100f;
            return true;
        }

        /// <summary>
        /// Builds the object tool snap mask for the span tool.
        /// </summary>
        protected override Snap GetObjectToolSnapMask()
        {
            Snap mask = Snap.NetArea;

            bool geometrySnapEnabled = s_SpanSnapGeometryOverride ?? false;
            if (geometrySnapEnabled)
                mask |= Snap.ExistingGeometry;

            return mask;
        }

        /// <summary>
        /// Quay: applies retaining wall flags only to ramp and entry tail curves.
        /// </summary>
        protected override CompositionFlags GetExtraSubNetUpgrades(Bezier4x3 localCurve)
        {
            CompositionFlags flags = default;

            if (GetFillMode() != SpanFillMode.Quay)
                return flags;

            bool isSpan = m_HasSpanLevel
                && math.abs(localCurve.a.y - localCurve.d.y) < 0.2f
                && math.abs(localCurve.a.y - m_SpanLocalY) < 0.5f;

            if (!isSpan)
            {
                flags.m_Left = CompositionFlags.Side.Raised;
                flags.m_Right = CompositionFlags.Side.Raised;
            }

            return flags;
        }

        /// <summary>
        /// Reads the selected road's actual maximum slope in-game (0.20 = 20%).
        /// </summary>
        private float GetMaxSlope(NetPrefab prefab)
        {
            if (prefab != null)
            {
                m_SlopePrefabSystem ??= World.GetOrCreateSystemManaged<PrefabSystem>();

                if (m_SlopePrefabSystem.TryGetEntity(prefab, out var entity) &&
                    EntityManager.HasComponent<NetGeometryData>(entity))
                {
                    float slope = EntityManager.GetComponentData<NetGeometryData>(entity).m_MaxSlopeSteepness;
                    if (slope > 0.001f)
                        return slope;
                }
            }

            return m_CurrentRoadWidth > 0f && m_CurrentRoadWidth <= k_NarrowRoadWidth
                ? k_NarrowRoadSlope
                : k_WideRoadSlope;
        }

        /// <summary>
        /// Returns whether the current elevation represents an overpass profile.
        /// </summary>
        private bool IsOverpass() => GetSpanElevation() >= -0.5f;

        /// <summary>
        /// Returns the active end profile based on current span elevation.
        /// </summary>
        private EndProfile GetEndProfile() => IsOverpass() ? s_OverpassEnd : s_UnderpassEnd;

        /// <summary>
        /// Returns the active road width in meters with a fallback default.
        /// </summary>
        private float GetRoadWidthMeters() => m_CurrentRoadWidth > 0f ? m_CurrentRoadWidth : k_FallbackRoadWidth;

        /// <summary>
        /// Calculates the clamped entry/exit tail length from road width.
        /// </summary>
        private float GetTailLength() => math.clamp(
            GetRoadWidthMeters() * GetEndProfile().TailLengthPerRoadWidth, 0f, k_MaxSegmentLength);

        /// <summary>
        /// Calculates the minimum allowed ramp length including tail and straight sections.
        /// </summary>
        private int GetMinRampLength() => math.max(
            k_MinRampLength, (int)math.ceil(GetTailLength() + k_MinStraightLength));

        /// <summary>
        /// Underpass: prevents an end height from dropping deeper than the span elevation.
        /// </summary>
        private float ClampEndHeight(float height) =>
            IsOverpass() ? height : math.max(height, GetSpanElevation());

        /// <summary>
        /// Returns the clamped height of the outer tail tip.
        /// </summary>
        private float GetTailTipHeight() => ClampEndHeight(GetEndProfile().TailTipHeight);

        /// <summary>
        /// Returns the clamped height where the ramp meets the tail or terminates.
        /// </summary>
        private float GetRampEndHeight()
        {
            float height = GetEndProfile().RampEndHeight;
            return ClampEndHeight(float.IsNaN(height) ? GetEndProfile().TailTipHeight : height);
        }

        /// <summary>
        /// Calculates the shortest ramp length on flat ground that satisfies the slope limit.
        /// </summary>
        private int GetFlatGroundRampLength(float maxSlope)
        {
            EndProfile profile = GetEndProfile();
            float tail = GetTailLength();
            bool smoothTail = tail > 0f && float.IsNaN(profile.RampEndHeight);

            // With an automatic tail, slope starts at the outer tip and requires half the tail as extra length;
            // with a fixed ramp end height, slope starts at that joint and the full tail is extra length.
            float from = smoothTail ? GetTailTipHeight() : GetRampEndHeight();
            float extra = smoothTail ? tail * 0.5f : tail;

            return (int)math.ceil(math.abs(GetSpanElevation() - from) / maxSlope + extra - 0.001f);
        }
        #endregion

        #region Core Tool Processing
        /// <summary>
        /// Applies queued inputs, updates step/lock/elevation state, and runs auto-slope evaluation.
        /// </summary>
        protected override void ProcessToolInput()
        {
            EnforceOneWayOnlyOptions();

            if (PollParallelStateChanged())
            {
                MarkRuntimeStampChanged();
                QueuePreviewRebuild();
            }

            bool needsSlopeEnforce = false;
            float rampStep = GetRampLengthStepSize();
            float spanStep = GetSpanLengthStepSize();
            float heightStep = GetHeightStepSize();

            if (m_PendingSetMaxSlope.HasValue)
            {
                SetAutoMaxSlopePercent(m_PendingSetMaxSlope.Value);
                m_PendingSetMaxSlope = null;
            }

            if (m_PendingSetRamp1Length.HasValue)
            {
                SetRamp1Length(m_PendingSetRamp1Length.Value);
                m_PendingSetRamp1Length = null;
                m_PendingRamp1Change = 0;

                if (GetRamp2Locked())
                {
                    m_PendingRamp2Change = 0;
                    m_PendingSetRamp2Length = null;
                }

                needsSlopeEnforce = true;
            }

            if (m_PendingSetRamp2Length.HasValue)
            {
                if (!GetRamp2Locked())
                {
                    SetRamp2Length(m_PendingSetRamp2Length.Value);
                    m_PendingRamp2Change = 0;
                }

                m_PendingSetRamp2Length = null;
                needsSlopeEnforce = true;
            }

            if (m_PendingSetSpanLength.HasValue)
            {
                SetSpanLength(m_PendingSetSpanLength.Value);
                m_PendingSetSpanLength = null;
                m_PendingSpanLengthChange = 0;
            }

            if (m_PendingSetSpanElevation.HasValue)
            {
                SetSpanElevation(m_PendingSetSpanElevation.Value);
                m_PendingSetSpanElevation = null;
                m_PendingSpanElevationChange = 0;
                needsSlopeEnforce = true;
            }

            if (m_PendingToggleRamp2Lock)
            {
                m_Ramp2Locked = !GetRamp2Locked();
                if (m_Ramp2Locked.Value)
                    SetRamp2Length(GetRamp1Length());

                m_PendingToggleRamp2Lock = false;
                m_PendingRamp2Change = 0;
                m_PendingSetRamp2Length = null;
                needsSlopeEnforce = true;
            }

            if (m_PendingToggleAlternating)
            {
                if (IsCurrentPrefabValidForOneWayPattern()) ToggleAlternating();
                m_PendingToggleAlternating = false;
            }

            if (m_TargetRampLengthStep > 0f)
            {
                m_CurrentRampLengthStepIndex = GetIndexFromValue(m_TargetRampLengthStep, m_LengthSteps, m_CurrentRampLengthStepIndex);
                m_TargetRampLengthStep = -1;
            }

            if (m_TargetSpanLengthStep > 0f)
            {
                m_CurrentSpanLengthStepIndex = GetIndexFromValue(m_TargetSpanLengthStep, m_LengthSteps, m_CurrentSpanLengthStepIndex);
                m_TargetSpanLengthStep = -1;
            }

            if (m_TargetHeightStep > 0f)
            {
                m_CurrentHeightStepIndex = GetIndexFromValue(m_TargetHeightStep, m_HeightSteps, m_CurrentHeightStepIndex);
                m_TargetHeightStep = -1f;
            }

            if (Mod.settings != null &&
                Mod.settings.UseCtrlWheelForSpanLengthAdjustment &&
                Keyboard.current != null &&
                Keyboard.current.ctrlKey.isPressed)
            {
                int scrollDir = GetScrollDirection();
                if (scrollDir != 0)
                {
                    RegisterUndoForWheel();
                    SetSpanLength(GetSpanLength() + scrollDir);
                }
            }

            if (m_PendingFillModeChange != 0)
            {
                var next = (SpanFillMode)math.clamp((int)GetFillMode() + m_PendingFillModeChange, 0, 2);
                m_PendingFillModeChange = 0;
                SetFillMode(next);
            }

            if (m_PendingSpanElevationChange != 0)
            {
                ApplyPendingHeight(GetSpanElevation(), m_PendingSpanElevationChange, heightStep, SetSpanElevation);
                m_PendingSpanElevationChange = 0;
                needsSlopeEnforce = true;
            }

            if (m_PendingRamp1Change != 0)
            {
                ApplyPendingLength(GetRamp1Length(), m_PendingRamp1Change, rampStep, SetRamp1Length);
                m_PendingRamp1Change = 0;
                needsSlopeEnforce = true;
            }

            if (GetRamp2Locked())
            {
                m_PendingRamp2Change = 0;
            }
            else if (m_PendingRamp2Change != 0)
            {
                ApplyPendingLength(GetRamp2Length(), m_PendingRamp2Change, rampStep, SetRamp2Length);
                m_PendingRamp2Change = 0;
                needsSlopeEnforce = true;
            }

            if (m_PendingSpanLengthChange != 0)
            {
                ApplyPendingLength(GetSpanLength(), m_PendingSpanLengthChange, spanStep, SetSpanLength);
                m_PendingSpanLengthChange = 0;
            }

            if (needsSlopeEnforce)
            {
                EnforceRampLengths(GetMaxSlope(TryGetCurrentSelectedRoadPrefab()));
                QueuePreviewRebuild();
            }

            UpdateAutoSlope();
        }

        /// <summary>
        /// Raises ramps to the minimum required length without shrinking longer session values.
        /// After auto slope is turned off (or a preset is applied) only the geometric minimum applies.
        /// </summary>
        private void EnforceRampLengths(float maxSlope)
        {
            int required = GetMinRampLength();

            if (!m_KeepRampLengths)
                required = math.max(required, GetFlatGroundRampLength(maxSlope));

            m_CurrentSessionRamp1Length = math.max(GetRamp1Length(), required);

            if (GetRamp2Locked())
                m_CurrentSessionRamp2Length = m_CurrentSessionRamp1Length;
            else
                m_CurrentSessionRamp2Length = math.max(GetRamp2Length(), required);
        }

        /// <summary>
        /// Updates Ramp 1 length and mirrors it to Ramp 2 when locked.
        /// </summary>
        private void SetRamp1Length(int length)
        {
            int clamped = ClampLength(length);
            bool changed = m_CurrentSessionRamp1Length != clamped;
            m_CurrentSessionRamp1Length = clamped;

            if (GetRamp2Locked() && m_CurrentSessionRamp2Length != clamped)
            {
                m_CurrentSessionRamp2Length = clamped;
                changed = true;
            }

            if (changed)
                QueuePreviewRebuild();
        }

        /// <summary>
        /// Updates Ramp 2 length when unlocked.
        /// </summary>
        private void SetRamp2Length(int length)
        {
            if (GetRamp2Locked())
                return;

            int clamped = ClampLength(length);
            if (m_CurrentSessionRamp2Length == clamped)
                return;

            m_CurrentSessionRamp2Length = clamped;
            QueuePreviewRebuild();
        }

        /// <summary>
        /// Updates the middle span length.
        /// </summary>
        private void SetSpanLength(int length)
        {
            int clamped = ClampLength(length);
            if (m_CurrentSessionSpanLength == clamped)
                return;

            m_CurrentSessionSpanLength = clamped;
            QueuePreviewRebuild();
        }

        /// <summary>
        /// Updates the span elevation and clears preset ramp-length preservation.
        /// </summary>
        private void SetSpanElevation(float elevation)
        {
            float clamped = math.clamp(elevation, -k_MaxHeight, k_MaxHeight);
            if (math.abs(m_CurrentSessionSpanElevation - clamped) < 0.0001f && !float.IsNaN(m_CurrentSessionSpanElevation))
                return;

            m_KeepRampLengths = false;

            m_CurrentSessionSpanElevation = clamped;
            QueuePreviewRebuild();
        }

        /// <summary>
        /// Updates the cached span fill mode.
        /// </summary>
        private void SetFillMode(SpanFillMode mode)
        {
            if (m_FillMode == mode)
                return;

            m_FillMode = mode;
            QueuePreviewRebuild();
        }

        /// <summary>
        /// Updates whether alternating one-way directions are enabled.
        /// </summary>
        private void SetIsAlternating(bool value)
        {
            if (m_IsAlternating == value) return;

            m_IsAlternating = value;
            QueuePreviewRebuild();
        }
        #endregion

        #region Geometry Generation
        /// <summary>
        /// Generates the stamp sub-networks, grid footprint, and elevation cost for the current span settings.
        /// </summary>
        protected override bool TryGenerateGeometry(NetPrefab roadPrefab, out ObjectSubNetInfo[] subNets, out int widthCells, out int depthCells, out float costElevation)
        {
            subNets = null;
            widthCells = depthCells = 0;
            costElevation = 0f;

            if (roadPrefab == null)
                return false;

            /// <summary>
            /// If the road changed, the slope limit may have changed as well.
            /// </summary>
            EnforceRampLengths(GetMaxSlope(roadPrefab));

            float totalLength = GetOverallLength();
            float baseElevation = GetCurrentNetToolElevation();
            float elevation = GetSpanElevation();
            m_SpanLocalY = baseElevation + elevation;
            m_HasSpanLevel = math.abs(elevation - GetTailTipHeight()) > 0.5f;

            List<Bezier4x3> curves = BuildSpanCurves(GetBuiltRamp1Length(), GetBuiltRamp2Length(), out _, out _);


            int parallelCount = GetParallelCount();
            float roadWidth = m_CurrentRoadWidth > 0f ? m_CurrentRoadWidth : EstimateRoadWidth(roadPrefab);
            float parallelOffsetMeters = math.abs(GetParallelOffsetUnits()) * 8f + roadWidth;
            bool positiveSide = GetParallelPositiveSide();

            subNets = BuildSubNetsWithParallel(
                roadPrefab,
                curves,
                parallelCount,
                parallelOffsetMeters,
                positiveSide
            );

            float parallelSpanX = parallelCount > 0
                ? parallelCount * parallelOffsetMeters
                : 0f;

            widthCells = math.max(1, (int)math.ceil((m_CurrentRoadWidth + parallelSpanX) / 8f));
            depthCells = math.max(1, (int)math.ceil(totalLength / 8f));
            costElevation = math.abs(m_CurrentSessionSpanElevation) + math.abs(m_CurrentSessionSpanElevation);
            return true;
        }

        /// <summary>
        /// Builds local-space Bezier curves for Ramp 1, the span, and Ramp 2 including entry/exit tails.
        /// Shared by both geometry generation and slope measurement.
        /// </summary>
        private List<Bezier4x3> BuildSpanCurves(int ramp1, int ramp2, out int ramp1Curves, out int ramp2Curves)
        {
            float baseElevation = GetCurrentNetToolElevation();
            float spanY = baseElevation + GetSpanElevation();
            float totalLength = ramp1 + GetSpanLength() + ramp2;
            float startZ = -totalLength * 0.5f;
            float endZ = startZ + totalLength;

            ResolveEnd(ramp1, out float tail1, out float tip1, out float joint1, out float slope1);
            ResolveEnd(ramp2, out float tail2, out float tip2, out float joint2, out float slope2);

            float3 spanStart = new(0f, spanY, startZ + ramp1);
            float3 spanEnd = new(0f, spanY, spanStart.z + GetSpanLength());
            float3 rampFoot1 = new(0f, baseElevation + joint1, startZ + tail1);
            float3 rampFoot2 = new(0f, baseElevation + joint2, endZ - tail2);

            List<Bezier4x3> curves = new();

            // Ramp 1: outer tip to span. Tail starts flat and transitions into the ramp slope.
            if (tail1 > 0f)
            {
                float3 tip = new(0f, baseElevation + tip1, startZ);
                float3 flat = new(0f, 0f, tail1 / 3f);
                float3 sloped = new(0f, slope1 * tail1 / 3f, tail1 / 3f);
                curves.Add(new Bezier4x3(tip, tip + flat, rampFoot1 - sloped, rampFoot1));
            }

            AddStraightSection(curves, rampFoot1, spanStart);
            ramp1Curves = curves.Count;

            AddStraightSection(curves, spanStart, spanEnd);
            int ramp2From = curves.Count;

            // Ramp 2: mirror of Ramp 1.
            AddStraightSection(curves, spanEnd, rampFoot2);

            if (tail2 > 0f)
            {
                float3 tip = new(0f, baseElevation + tip2, endZ);
                float3 flat = new(0f, 0f, tail2 / 3f);
                float3 sloped = new(0f, -slope2 * tail2 / 3f, tail2 / 3f);
                curves.Add(new Bezier4x3(rampFoot2, rampFoot2 + sloped, tip - flat, tip));
            }

            ramp2Curves = curves.Count - ramp2From;
            return curves;
        }

        /// <summary>
        /// Replicates the base curve set across parallel copies, optionally alternating one-way directions.
        /// </summary>
        private ObjectSubNetInfo[] BuildSubNetsWithParallel(
            NetPrefab roadPrefab,
            List<Bezier4x3> curves,
            int parallelCount,
            float offsetMeters,
            bool positiveSide)
        {
            int baseCount = curves.Count;
            int copies = parallelCount > 0 ? 1 + parallelCount : 1;
            ObjectSubNetInfo[] result = new ObjectSubNetInfo[baseCount * copies];

            bool applyAlternating =
                copies > 1 &&
                m_IsAlternating &&
                IsCurrentPrefabValidForOneWayPattern();

            float sign = positiveSide ? 1f : -1f;
            int nodeStride = baseCount + 1;
            int writeIndex = 0;

            for (int copy = 0; copy < copies; copy++)
            {
                float lateralOffset = copy == 0 ? 0f : sign * copy * offsetMeters;
                float3 shift = new(lateralOffset, 0f, 0f);
                int nodeBase = copy * nodeStride;

                // Primary copy (copy == 0) stays forward; odd parallel copies reverse direction.
                bool reverseCopy = applyAlternating && (copy % 2 != 0);

                for (int i = 0; i < baseCount; i++)
                {
                    Bezier4x3 curve = curves[i];
                    curve = new Bezier4x3(
                        curve.a + shift,
                        curve.b + shift,
                        curve.c + shift,
                        curve.d + shift
                    );

                    int2 nodes = new(nodeBase + i, nodeBase + i + 1);
                    int target = i;

                    if (reverseCopy)
                    {
                        curve = new Bezier4x3(curve.d, curve.c, curve.b, curve.a);
                        nodes = nodes.yx;
                        target = baseCount - 1 - i;
                    }

                    result[writeIndex + target] = new ObjectSubNetInfo
                    {
                        m_NetPrefab = roadPrefab,
                        m_BezierCurve = curve,
                        m_NodeIndex = nodes,
                        m_ParentMesh = new int2(-1, -1)
                    };
                }

                writeIndex += baseCount;
            }

            return result;
        }

        /// <summary>
        /// Perpendicular Snap: aligns the stamp's local +Z axis perpendicular to the road under the cursor.
        /// Centering on the road is handled by the game's snap; only rotation is written here.
        /// </summary>
        protected override void ApplyPerpendicularSnapIfEnabled()
        {
            if (!ToolEnabled || !m_PerpendicularSnapEnabled || m_ObjectToolSystem == null)
                return;

            if (m_ToolSystem?.activeTool != m_ObjectToolSystem || m_ObjectToolSystem.mode != ObjectToolSystem.Mode.Stamp)
                return;

            try
            {
                if (s_LastRaycastField?.GetValue(m_ObjectToolSystem) is not ControlPoint lastCp
                    || s_RotationField?.GetValue(m_ObjectToolSystem) is not object rotationRef)
                    return;

                var valueProperty = rotationRef.GetType().GetProperty("Value");
                object rotation = valueProperty?.GetValue(rotationRef);
                var quaternionField = rotation?.GetType().GetField("m_Rotation", k_Reflection);
                if (quaternionField == null)
                    return;

                quaternion current = (quaternion)quaternionField.GetValue(rotation);

                // Reference: last locked direction while on the same road (avoids 180-degree flips),
                // or the visible stamp direction when switching to a new road.
                float3 reference = math.mul(current, new float3(0f, 0f, 1f));
                if (!TryResolvePerpTarget(lastCp, reference, out Entity edge, out float t))
                    return;

                if (m_HasPerpYawLock && edge == m_LastPerpTargetEdge)
                    reference = new float3(math.sin(m_LockedPerpYawRad), 0f, math.cos(m_LockedPerpYawRad));

                if (!TryGetPerpendicular(edge, t, out float3 direction))
                    return;

                if (math.dot(reference.xz, direction.xz) < 0f)
                    direction = -direction;

                m_LockedPerpYawRad = math.atan2(direction.x, direction.z);
                m_LastPerpTargetEdge = edge;
                m_HasPerpYawLock = true;

                quaternion target = quaternion.LookRotationSafe(direction, math.up());

                // Skip mutation if already perpendicular.
                if (math.abs(math.dot(current.value, target.value)) > 0.99999f)
                    return;

                EntityManager.CompleteAllTrackedJobs();

                quaternionField.SetValue(rotation, target);
                rotation.GetType().GetField("m_IsAligned", k_Reflection)?.SetValue(rotation, true);
                valueProperty.SetValue(rotationRef, rotation);

                // The game only refreshes the preview if the new raycast point differs from m_LastRaycastPoint
                // (ControlPoint.Equals also compares rotation). Writing the target angle here would make them
                // match and block updates until the mouse moves; write a default rotation to force refresh,
                // which the game overwrites on the next update.
                lastCp.m_Rotation = default;
                s_LastRaycastField.SetValue(m_ObjectToolSystem, lastCp);
            }
            catch { }
        }
        #endregion

        #region Helpers
        /// <summary>
        /// Resolves tail length, tip height, ramp joint height, and slope for a single ramp end.
        /// </summary>
        private void ResolveEnd(int ramp, out float tail, out float tip, out float joint, out float slope)
        {
            float elevation = GetSpanElevation();

            // Shorten the tail on very short ramps so a straight section always remains.
            tail = math.max(0f, math.min(GetTailLength(), ramp - k_MinStraightLength));

            if (tail > 0f && float.IsNaN(GetEndProfile().RampEndHeight))
            {
                tip = GetTailTipHeight();
                slope = (elevation - tip) / (ramp - tail * 0.5f);
                joint = tip + slope * tail * 0.5f;
                return;
            }

            joint = GetRampEndHeight();
            tip = tail > 0f ? GetTailTipHeight() : joint;
            slope = (elevation - joint) / (ramp - tail);
        }

        /// <summary>
        /// Adds a straight section with a constant slope, splitting it into equal pieces if necessary.
        /// </summary>
        private static void AddStraightSection(List<Bezier4x3> curves, float3 from, float3 to)
        {
            int pieces = math.max(1, (int)math.ceil(math.distance(from.xz, to.xz) / k_MaxSegmentLength));

            for (int i = 0; i < pieces; i++)
            {
                float3 a = math.lerp(from, to, i / (float)pieces);
                float3 d = math.lerp(from, to, (i + 1) / (float)pieces);

                /// <summary>
                /// Control points at 1/3 and 2/3: slope stays constant along the section.
                /// </summary>
                curves.Add(new Bezier4x3(a, math.lerp(a, d, 1f / 3f), math.lerp(a, d, 2f / 3f), d));
            }
        }

        /// <summary>
        /// Applies a pending elevation step while skipping the (-5m, 5m) deadzone.
        /// </summary>
        private static void ApplyPendingHeight(float currentValue, int pending, float step, System.Action<float> setter)
        {
            if (pending == 0)
                return;

            float aligned = StepAligned(currentValue, step, pending);

            if (aligned > -5f && aligned < 5f)
                aligned = pending > 0 ? 5f : -5f;

            setter(math.clamp(aligned, -k_MaxHeight, k_MaxHeight));
        }

        /// <summary>
        /// Applies a pending integer length step to the target setter.
        /// </summary>
        private static void ApplyPendingLength(int currentValue, int pending, float step, System.Action<int> setter)
        {
            if (pending == 0)
                return;

            float aligned = StepAligned(currentValue, step, pending);
            setter((int)math.round(aligned));
        }

        /// <summary>
        /// Advances the value aligned to multiples of the step; also works with negative values.
        /// </summary>
        private static float StepAligned(float value, float step, int direction)
        {
            float q = value / step;
            float aligned = direction > 0 ? math.floor(q + 0.001f) : math.ceil(q - 0.001f);
            return (aligned + direction) * step;
        }

        /// <summary>
        /// Clamps a section length to the allowed minimum and maximum bounds.
        /// </summary>
        private static int ClampLength(int length)
        {
            return math.clamp(length, k_MinSectionLength, k_MaxSectionLength);
        }

        /// <summary>
        /// Finds the road edge and curve position under the cursor, picking the least-turning branch at junctions.
        /// </summary>
        private bool TryResolvePerpTarget(ControlPoint point, float3 reference, out Entity edge, out float t)
        {
            edge = Entity.Null;
            t = math.clamp(point.m_CurvePosition, 0f, 1f);
            Entity current = point.m_OriginalEntity;

            if (current == Entity.Null || !EntityManager.Exists(current))
                return false;

            if (EntityManager.HasBuffer<Game.Net.ConnectedEdge>(current))
            {
                var connected = EntityManager.GetBuffer<Game.Net.ConnectedEdge>(current, true);
                float best = -1f;

                for (int i = 0; i < connected.Length; i++)
                {
                    Entity candidate = connected[i].m_Edge;
                    if (!EntityManager.HasComponent<Game.Net.Edge>(candidate))
                        continue;

                    var ends = EntityManager.GetComponentData<Game.Net.Edge>(candidate);
                    if (ends.m_Start != current && ends.m_End != current)
                        continue;

                    float end = ends.m_Start == current ? 0f : 1f;
                    if (!TryGetPerpendicular(candidate, end, out float3 direction))
                        continue;

                    float score = math.abs(math.dot(reference.xz, direction.xz));
                    if (score > best)
                    {
                        best = score;
                        edge = candidate;
                        t = end;
                    }
                }

                return edge != Entity.Null;
            }

            for (int hop = 0; hop < 4; hop++)
            {
                if (EntityManager.HasComponent<Game.Net.Curve>(current))
                {
                    edge = current;
                    return true;
                }

                if (!EntityManager.HasComponent<Game.Common.Owner>(current))
                    break;

                current = EntityManager.GetComponentData<Game.Common.Owner>(current).m_Owner;
            }

            return false;
        }

        /// <summary>
        /// Computes the horizontal perpendicular unit vector of an edge at curve position t.
        /// </summary>
        private bool TryGetPerpendicular(Entity edge, float t, out float3 direction)
        {
            direction = default;

            if (!EntityManager.HasComponent<Game.Net.Curve>(edge))
                return false;

            var curve = EntityManager.GetComponentData<Game.Net.Curve>(edge);
            float3 tangent = MathUtils.Tangent(curve.m_Bezier, t);
            direction = math.normalizesafe(new float3(-tangent.z, 0f, tangent.x));
            return math.lengthsq(direction) > 0.0001f;
        }
        #endregion
    }
}