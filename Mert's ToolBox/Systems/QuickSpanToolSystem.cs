using Colossal.Mathematics;
using Game.Prefabs;
using Game.Tools;
using MertsToolBox.Core;
using MertsToolBox.Management;
using MertsToolBox.Utilities.Preset;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace MertsToolBox.Systems
{
    public partial class QuickSpanToolSystem : MertBaseToolSystem
    {
        #region Fields & Properties
        private const float k_MinSectionLength = 8f;
        private const float k_MaxSectionLength = 2000f;
        private const float k_MaxSegmentLength = 80f;
        private const float k_MaxHeight = 50f;

        private const float k_NarrowRoadWidth = 8f;
        private const float k_NarrowRoadSlope = 0.30f;
        private const float k_WideRoadSlope = 0.20f;
        private const float k_EaseLength = 8f;
        private readonly float m_EndLiftOffset = 1f;

        public readonly float[] m_LengthSteps = new float[] { 16, 8, 4, 2 };
        private int m_CurrentRampLengthStepIndex = 1;
        private int m_CurrentSpanLengthStepIndex = 1;

        public readonly float[] m_HeightSteps = new float[] { 10f, 5f, 2.5f, 1.25f };
        private int m_CurrentHeightStepIndex = 1;

        private float m_CurrentSessionRamp1Length = -1f;
        private float m_CurrentSessionRamp2Length = -1f;
        private float m_CurrentSessionSpanLength = -1f;
        private float m_CurrentSessionSpanElevation = float.NaN; // negatif değer geçerli, -1 "boş" anlamına gelemez

        private int m_PendingRamp1Change = 0;
        private int m_PendingRamp2Change = 0;
        private int m_PendingSpanLengthChange = 0;
        private int m_PendingSpanElevationChange = 0;
        private float m_TargetRampLengthStep = -1f;
        private float m_TargetSpanLengthStep = -1f;
        private float m_TargetHeightStep = -1f;

        private float m_PendingWheelElevationDelta = 0f;

        private bool m_IsAlternating = false;
        private bool m_PendingToggleAlternating = false;

        private PrefabSystem m_SlopePrefabSystem;

        public override string ToolId => "QuickSpan";
        public override string ToolName => "Quick Span";

        protected override bool RequiresSnapEnforcement => true;
        protected override bool SupportsFlatten => false;

        protected override Snap GetObjectToolSnapMask()
        {
            return Snap.ExistingGeometry | Snap.NetArea;
        }
        #endregion

        #region Preset System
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
                    $"{(MertToolState.SuppressCrosswalks ? "_NoCrosswalks" : "")}"
                ),

                Values = new Dictionary<string, float>
                {
                    ["Ramp1Length"] = m_CurrentSessionRamp1Length,
                    ["Ramp2Length"] = m_CurrentSessionRamp2Length,
                    ["SpanLength"] = m_CurrentSessionSpanLength,
                    ["SpanElevation"] = m_CurrentSessionSpanElevation,
                    ["Alternating"] = m_IsAlternating ? 1f : 0f,
                    ["NoCrosswalks"] = MertToolState.SuppressCrosswalks ? 1f : 0f
                }
            };
        }

        public override void ApplyPresetSnapshot(MertToolPreset preset)
        {
            if (preset?.Values == null)
                return;

            /// <summary>
            /// Elevations first: minimum ramp lengths depend on these.
            /// </summary>
            if (preset.Values.TryGetValue("SpanElevation", out float spanElevation))
                m_CurrentSessionSpanElevation = math.clamp(spanElevation, -k_MaxHeight, k_MaxHeight);

            if (preset.Values.TryGetValue("Ramp1Length", out float ramp1))
                m_CurrentSessionRamp1Length = ClampLength(ramp1);

            if (preset.Values.TryGetValue("Ramp2Length", out float ramp2))
                m_CurrentSessionRamp2Length = ClampLength(ramp2);

            if (preset.Values.TryGetValue("SpanLength", out float spanLength))
                m_CurrentSessionSpanLength = ClampLength(spanLength);

            if (preset.Values.TryGetValue("Alternating", out float alternating))
                m_IsAlternating = alternating >= 0.5f;

            if (preset.Values.TryGetValue("NoCrosswalks", out float noCrosswalks))
                MertToolState.SuppressCrosswalks = noCrosswalks >= 0.5f;

            EnforceRampLengths(GetMaxSlope(TryGetCurrentSelectedRoadPrefab()));
            QueuePreviewRebuild();
        }
        #endregion

        #region Input Queuing & State
        /// <summary>
        /// You will fill this part in.
        /// </summary>
        protected override void RetrieveParametersFromSettings(int toolIndex, int paramIndex)
        {
            if (toolIndex != 5 || Mod.settings == null)
                return;

            switch (paramIndex)
            {
                case 1:
                    float ramp = ClampLength(Mod.settings.DefaultQuickSpanRampLength);
                    m_CurrentSessionRamp1Length = ramp;
                    m_CurrentSessionRamp2Length = ramp;
                    break;

                case 2:
                    m_CurrentSessionSpanLength = ClampLength(Mod.settings.DefaultQuickSpanSpanLength);
                    break;

                case 3:
                    m_CurrentSessionSpanElevation = math.clamp(Mod.settings.DefaultQuickSpanElevation, -k_MaxHeight, k_MaxHeight);
                    break;
            }

            EnforceRampLengths(GetMaxSlope(TryGetCurrentSelectedRoadPrefab()));
            QueuePreviewRebuild();
        }

        public void QueueRamp1Change(int direction)
        {
            RegisterUndoForButton();
            m_PendingRamp1Change += direction;
        }

        public void QueueRamp2Change(int direction)
        {
            RegisterUndoForButton();
            m_PendingRamp2Change += direction;
        }

        public void QueueSpanLengthChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingSpanLengthChange += direction;
        }

        public void QueueSpanElevationChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingSpanElevationChange += direction;
        }

        public void QueueSetRampLengthStep(float value) => m_TargetRampLengthStep = value;
        public void QueueSetSpanLengthStep(float value) => m_TargetSpanLengthStep = value;
        public void QueueSetHeightStep(float value) => m_TargetHeightStep = value;

        public void QueueToggleAlternating()
        {
            if (!IsCurrentPrefabValidForOneWayPattern() || !IsParallelModeActive())
                return;

            RegisterUndoForButton();
            m_PendingToggleAlternating = true;
        }
        #endregion

        #region Metrics & Data Retrieval
        public float GetRamp1Length()
        {
            if (m_CurrentSessionRamp1Length < 0f)
                m_CurrentSessionRamp1Length = Mod.settings != null ? Mod.settings.DefaultQuickSpanRampLength : 50f;
            return m_CurrentSessionRamp1Length;
        }

        public float GetRamp2Length()
        {
            if (m_CurrentSessionRamp2Length < 0f)
                m_CurrentSessionRamp2Length = Mod.settings != null ? Mod.settings.DefaultQuickSpanRampLength : 50f;
            return m_CurrentSessionRamp2Length;
        }

        public float GetSpanLength()
        {
            if (m_CurrentSessionSpanLength < 0f)
                m_CurrentSessionSpanLength = Mod.settings != null ? Mod.settings.DefaultQuickSpanSpanLength : 48f;
            return m_CurrentSessionSpanLength;
        }

        public float GetSpanElevation()
        {
            if (float.IsNaN(m_CurrentSessionSpanElevation))
                m_CurrentSessionSpanElevation = Mod.settings != null ? Mod.settings.DefaultQuickSpanElevation : 10f;

            return m_CurrentSessionSpanElevation;
        }

        public float GetOverallLength() => m_CurrentSessionRamp1Length + m_CurrentSessionSpanLength + m_CurrentSessionRamp2Length;

        public float GetRampLengthStepSize() => GetCurrentStepValue(m_CurrentRampLengthStepIndex, m_LengthSteps);
        public float GetSpanLengthStepSize() => GetCurrentStepValue(m_CurrentSpanLengthStepIndex, m_LengthSteps);
        public float GetHeightStepSize() => GetCurrentStepValue(m_CurrentHeightStepIndex, m_HeightSteps);

        public bool GetIsAlternating() => m_IsAlternating;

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

        private static float GetRequiredRampLength(float heightDifference, float maxSlope)
        {
            float required = math.ceil(math.abs(heightDifference) / maxSlope + k_EaseLength * 0.5f - 0.001f);
            return math.max(k_EaseLength * 2f, required);
        }

        private static float ClampLength(float length)
        {
            return math.clamp(length, k_MinSectionLength, k_MaxSectionLength);
        }

        /// <summary>
        /// Raises the ramp to the minimum length if it is too short. Leaves longer ramps untouched.
        /// </summary>
        private void EnforceRampLengths(float maxSlope)
        {
            // Uclar m_EndLiftOffset kadar yukarida: negatif yukseklikte gercek fark daha buyuk.
            float elevation = GetSpanElevation();
            float difference = math.max(math.abs(elevation), math.abs(elevation - m_EndLiftOffset));
            float required = GetRequiredRampLength(difference, maxSlope);

            m_CurrentSessionRamp1Length = math.max(GetRamp1Length(), required);
            m_CurrentSessionRamp2Length = math.max(GetRamp2Length(), required);
        }
        #endregion

        #region Tool State & Lifecycle
        protected override void OnToolActivated()
        {
        }

        protected override void OnToolDeactivated()
        {
            if (m_ObjectToolSystem != null)
                m_ObjectToolSystem.selectedSnap = MertToolState.BuildGlobalSnapMask();
        }
        #endregion

        #region Core Tool Processing
        protected override void ProcessToolInput()
        {
            EnforceOneWayOnlyOptions();

            if (PollParallelStateChanged())
            {
                MarkRuntimeStampChanged();
                QueuePreviewRebuild();
            }

            if (m_PendingToggleAlternating)
            {
                if (IsCurrentPrefabValidForOneWayPattern()) ToggleAlternating();
                m_PendingToggleAlternating = false;
            }

            if (m_TargetRampLengthStep > 0f)
            {
                m_CurrentRampLengthStepIndex = GetIndexFromValue(m_TargetRampLengthStep, m_LengthSteps, m_CurrentRampLengthStepIndex);
                m_TargetRampLengthStep = -1f;
            }

            if (m_TargetSpanLengthStep > 0f)
            {
                m_CurrentSpanLengthStepIndex = GetIndexFromValue(m_TargetSpanLengthStep, m_LengthSteps, m_CurrentSpanLengthStepIndex);
                m_TargetSpanLengthStep = -1f;
            }

            if (m_TargetHeightStep > 0f)
            {
                m_CurrentHeightStepIndex = GetIndexFromValue(m_TargetHeightStep, m_HeightSteps, m_CurrentHeightStepIndex);
                m_TargetHeightStep = -1f;
            }

            // Ctrl + Mouse Wheel -> Span Elevation sabit 1m ince ayari
            if (Mod.settings != null &&
                Mod.settings.UseCtrlWheelForQuickSpanElevationAdjustment &&
                Keyboard.current != null &&
                Keyboard.current.ctrlKey.isPressed)
            {
                int scrollDir = GetScrollDirection();
                if (scrollDir != 0)
                {
                    RegisterUndoForWheel();
                    m_PendingWheelElevationDelta += scrollDir * 1f;
                }
            }

            bool changed = false;
            float rampStep = GetRampLengthStepSize();
            float spanStep = GetSpanLengthStepSize();
            float heightStep = GetHeightStepSize();

            if (math.abs(m_PendingWheelElevationDelta) > 0.0001f)
            {
                m_CurrentSessionSpanElevation = math.clamp(m_CurrentSessionSpanElevation + m_PendingWheelElevationDelta, -k_MaxHeight, k_MaxHeight);
                m_PendingWheelElevationDelta = 0f;
                changed = true;
            }

            /// <summary>
            /// Elevations first, then lengths.
            /// </summary>
            changed |= ApplyPendingHeight(ref m_CurrentSessionSpanElevation, ref m_PendingSpanElevationChange, heightStep);
            changed |= ApplyPendingLength(ref m_CurrentSessionRamp1Length, ref m_PendingRamp1Change, rampStep);
            changed |= ApplyPendingLength(ref m_CurrentSessionRamp2Length, ref m_PendingRamp2Change, rampStep);
            changed |= ApplyPendingLength(ref m_CurrentSessionSpanLength, ref m_PendingSpanLengthChange, spanStep);

            if (changed)
            {
                EnforceRampLengths(GetMaxSlope(TryGetCurrentSelectedRoadPrefab()));
                QueuePreviewRebuild();
            }
        }

        public void ToggleAlternating()
        {
            SetIsAlternating(!m_IsAlternating);
        }

        private static bool ApplyPendingHeight(ref float value, ref int pending, float step)
        {
            if (pending == 0)
                return false;

            value = math.clamp(StepAligned(value, step, pending), -k_MaxHeight, k_MaxHeight);
            pending = 0;
            return true;
        }

        private static bool ApplyPendingLength(ref float value, ref int pending, float step)
        {
            if (pending == 0)
                return false;

            value = ClampLength(StepAligned(value, step, pending));
            pending = 0;
            return true;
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

        private void SetIsAlternating(bool value)
        {
            if (m_IsAlternating == value) return;

            m_IsAlternating = value;
            QueuePreviewRebuild();
        }
        #endregion

        #region Geometry Generation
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

            float startZ = -totalLength * 0.5f;
            float liftY = math.max(0f, m_EndLiftOffset);

            float3 start = new(0f, baseElevation + liftY, startZ);
            float3 spanStart = new(0f, baseElevation + m_CurrentSessionSpanElevation, startZ + m_CurrentSessionRamp1Length);
            float3 spanEnd = new(0f, baseElevation + m_CurrentSessionSpanElevation, spanStart.z + m_CurrentSessionSpanLength);
            float3 end = new(0f, baseElevation + liftY, startZ + totalLength);

            List<Bezier4x3> curves = new();
            float slope1 = (spanStart.y - start.y) / (m_CurrentSessionRamp1Length - k_EaseLength * 0.5f);
            float slope2 = (end.y - spanEnd.y) / (m_CurrentSessionRamp2Length - k_EaseLength * 0.5f);

            float3 easeInEnd = new(0f, start.y + slope1 * k_EaseLength * 0.5f, start.z + k_EaseLength);
            float3 easeOutStart = new(0f, end.y - slope2 * k_EaseLength * 0.5f, end.z - k_EaseLength);

            float3 handle = new(0f, 0f, k_EaseLength / 3f);
            float3 rise1 = new(0f, slope1 * k_EaseLength / 3f, k_EaseLength / 3f);
            float3 rise2 = new(0f, slope2 * k_EaseLength / 3f, k_EaseLength / 3f);

            curves.Add(new Bezier4x3(start, start + handle, easeInEnd - rise1, easeInEnd));
            AddStraightSection(curves, easeInEnd, spanStart);
            AddStraightSection(curves, spanStart, spanEnd);
            AddStraightSection(curves, spanEnd, easeOutStart);
            curves.Add(new Bezier4x3(easeOutStart, easeOutStart + rise2, end - handle, end));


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

                // Tek kopya (copy == 0) duz, paralel kopyalar (copy % 2 != 0) ters yon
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
        #endregion
    }
}