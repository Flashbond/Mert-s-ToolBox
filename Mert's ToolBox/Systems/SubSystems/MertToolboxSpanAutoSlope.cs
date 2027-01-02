using Colossal.Mathematics;
using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using MertsToolBox.Core;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace MertsToolBox.Systems
{
    /// <summary>
    /// Auto Adjust Slope. The game's check (Game.Net.ValidationHelpers.ValidateEdge) inspects each road segment separately:
    /// if elevation delta / horizontal length > m_MaxSlopeSteepness + 0.0005, it reports "Slope too steep".
    /// Here the same measurement is performed on terrain per segment and the corresponding ramp is extended.
    /// </summary>
    public partial class SpanToolSystem
    {
        #region Constants & Types
        private const int k_AutoStep = 2;
        private const int k_AutoMaxRamp = 500;
        private const float k_SlopeMargin = 0.002f;

        private struct SlopeResult
        {
            public float Ramp1;
            public float Span;
            public float Ramp2;
        }
        #endregion

        #region Fields & State
        private bool? m_AutoSlope;
        private int m_AutoRamp1 = 0;
        private int m_AutoRamp2 = 0;
        private float m_PredictedSlope = 0f;
        private float m_LastRamp1Slope = float.NaN;
        private float m_LastRamp2Slope = float.NaN;
        private float m_AutoMaxSlopePercent = float.NaN;
        private TerrainSystem m_AutoTerrain;
        #endregion

        #region Input Queuing & State
        /// <summary>
        /// Toggles automatic slope adjustment, baking active auto ramp lengths when turning it off.
        /// </summary>
        public void QueueToggleAutoSlope()
        {
            RegisterUndoForButton();

            if (m_AutoSlope.Value)
            {
                int finalRamp1 = ClampLength(GetBuiltRamp1Length());
                int finalRamp2 = ClampLength(GetBuiltRamp2Length());

                m_CurrentSessionRamp1Length = finalRamp1;
                m_CurrentSessionRamp2Length = GetRamp2Locked() ? finalRamp1 : finalRamp2;

                m_AutoRamp1 = 0;
                m_AutoRamp2 = 0;
                m_LastRamp1Slope = float.NaN;
                m_LastRamp2Slope = float.NaN;
                m_AutoSlope = false;
                m_KeepRampLengths = true;
            }
            else
            {
                m_KeepRampLengths = false;
                m_AutoSlope = true;
            }

            QueuePreviewRebuild();
        }

        /// <summary>
        /// Queues a delta change to the target maximum slope percentage and refreshes the preview.
        /// </summary>
        public void QueueAutoMaxSlopeChange(float delta)
        {
            RegisterUndoForButton();
            float next = math.clamp(m_AutoMaxSlopePercent + delta, 5f, 20f);
            if (next == m_AutoMaxSlopePercent)
                return;

            m_AutoMaxSlopePercent = next;

            QueuePreviewRebuild();
        }

        /// <summary>
        /// Sets the target maximum slope percentage within allowed bounds.
        /// </summary>
        public void SetAutoMaxSlopePercent(float percent)
        {
            if (!float.IsFinite(percent))
                return;

            float next = math.clamp(percent, 5f, 20f);
            if (math.abs(next - m_AutoMaxSlopePercent) < 0.001f)
                return;

            m_AutoMaxSlopePercent = next;
        }
        #endregion

        #region Metrics & Data Retrieval
        /// <summary>
        /// Actual ramp lengths used in geometry generation and the UI panel.
        /// </summary>
        public int GetBuiltRamp1Length() => GetAutoSlopeEnabled() && m_AutoRamp1 > 0 ? m_AutoRamp1 : GetRamp1Length();

        /// <summary>
        /// Actual Ramp 2 length used in geometry generation and the UI panel.
        /// </summary>
        public int GetBuiltRamp2Length() => GetAutoSlopeEnabled() && m_AutoRamp2 > 0 ? m_AutoRamp2 : GetRamp2Length();

        /// <summary>
        /// Returns whether automatic slope adjustment is enabled, lazily reading mod settings when available.
        /// </summary>
        public bool GetAutoSlopeEnabled()
        {
            if (m_AutoSlope.HasValue)
                return m_AutoSlope.Value;

            if (Mod.settings != null)
            {
                m_AutoSlope = Mod.settings.DefaultSpanAutoAdjust;
                return m_AutoSlope.Value;
            }

            return true;
        }

        /// <summary>
        /// Returns whether automatic slope adjustment is currently enabled.
        /// </summary>
        public bool IsAutoSlopeEnabled() => GetAutoSlopeEnabled();

        /// <summary>
        /// Returns the configured maximum auto-slope percentage, falling back to mod settings.
        /// </summary>
        public float GetAutoMaxSlopePercent()
        {

            if (float.IsNaN(m_AutoMaxSlopePercent))
                m_AutoMaxSlopePercent = Mod.settings != null ? Mod.settings.DefaultSpanMaximumSlope : 20f;

            return m_AutoMaxSlopePercent;
        }
        #endregion

        #region Core Tool Processing
        /// <summary>
        /// Measures current ramp slopes and updates automatic ramp extensions when enabled.
        /// </summary>
        private void UpdateAutoSlope()
        {
            if (!TryGetStampPose(out float3 position, out quaternion rotation))
                return;

            NetPrefab road = TryGetCurrentSelectedRoadPrefab();
            if (road == null)
                return;

            m_AutoTerrain ??= World.GetOrCreateSystemManaged<TerrainSystem>();
            TerrainHeightData terrain = m_AutoTerrain.GetHeightData(false);

            int built1 = GetBuiltRamp1Length();
            int built2 = GetBuiltRamp2Length();

            SlopeResult current = Measure(road, ref terrain, position, rotation, built1, built2);
            m_LastRamp1Slope = current.Ramp1;
            m_LastRamp2Slope = current.Ramp2;

            if (!m_AutoSlope.Value)
                return;

            if (m_PendingCreateShape)
                return;

            float targetSlope = m_AutoMaxSlopePercent / 100f;
            float limit = math.min(GetMaxSlope(road), targetSlope) - k_SlopeMargin;

            bool solved = SolveRampLengths(road, ref terrain, position, rotation, limit,
                out int solved1, out int solved2, out SlopeResult result);

            int targetAuto1 = solved ? solved1 : 0;
            int targetAuto2 = solved ? solved2 : 0;

            if (GetRamp2Locked())
            {
                int shared = math.max(targetAuto1, targetAuto2);
                targetAuto1 = shared;
                targetAuto2 = shared;
            }

            // Hysteresis: do not retract when current auto lengths are within limit and delta is small.
            if (current.Ramp1 <= limit && current.Ramp2 <= limit &&
                math.abs(m_AutoRamp1 - targetAuto1) <= k_AutoStep &&
                math.abs(m_AutoRamp2 - targetAuto2) <= k_AutoStep)
            {
                return;
            }

            if (targetAuto1 == m_AutoRamp1 && targetAuto2 == m_AutoRamp2)
                return;

            m_AutoRamp1 = targetAuto1;
            m_AutoRamp2 = targetAuto2;
            m_PredictedSlope = math.max(result.Ramp1, math.max(result.Span, result.Ramp2));
            ModRuntime.Warn($"current.Ramp1: {current.Ramp1}, current.Ramp2: {current.Ramp2}, solved1: {solved1}, solved2: {solved2}, m_AutoRamp1: {m_AutoRamp1}, m_AutoRamp2: {m_AutoRamp2}");
            QueuePreviewRebuild();
        }

        /// <summary>
        /// Starts from minimum ramp lengths and steps up any ramp exceeding the slope limit.
        /// Falls back to user session lengths if no solution exists within the maximum ramp bound.
        /// </summary>
        private bool SolveRampLengths(NetPrefab road, ref TerrainHeightData terrain, float3 position, quaternion rotation,
            float limit, out int ramp1, out int ramp2, out SlopeResult result)
        {
            ramp1 = GetMinRampLength();
            ramp2 = GetMinRampLength();

            while (true)
            {
                result = Measure(road, ref terrain, position, rotation, ramp1, ramp2);

                bool steep1 = result.Ramp1 > limit;
                bool steep2 = result.Ramp2 > limit;

                if (!steep1 && !steep2)
                    return true;

                if (GetRamp2Locked())
                    steep1 = steep2 = true;

                if ((steep1 && ramp1 >= k_AutoMaxRamp) || (steep2 && ramp2 >= k_AutoMaxRamp))
                    break;

                if (steep1) ramp1 = math.min(ramp1 + k_AutoStep, k_AutoMaxRamp);
                if (steep2) ramp2 = math.min(ramp2 + k_AutoStep, k_AutoMaxRamp);
            }

            ramp1 = GetRamp1Length();
            ramp2 = GetRamp2Length();
            result = Measure(road, ref terrain, position, rotation, ramp1, ramp2);
            return false;
        }
        #endregion

        #region Helpers
        /// <summary>
        /// Reads the stamp's world position and rotation from the active object tool control points.
        /// </summary>
        private bool TryGetStampPose(out float3 position, out quaternion rotation)
        {
            position = default;
            rotation = quaternion.identity;

            if (m_ObjectToolSystem == null || m_ToolSystem?.activeTool != m_ObjectToolSystem
                || m_ObjectToolSystem.mode != ObjectToolSystem.Mode.Stamp)
                return false;

            NativeList<ControlPoint> points = m_ObjectToolSystem.GetControlPoints(out JobHandle dependencies);
            dependencies.Complete();

            if (!points.IsCreated || points.Length == 0)
                return false;

            position = points[0].m_Position;
            rotation = points[0].m_Rotation;
            return true;
        }

        /// <summary>
        /// Measures the steepest segment in each section for the given ramp lengths. The game snaps
        /// stamp segment endpoints to underlying terrain and adds local elevation on top.
        /// </summary>
        private SlopeResult Measure(NetPrefab road, ref TerrainHeightData terrain, float3 position, quaternion rotation,
            int ramp1, int ramp2)
        {
            List<Bezier4x3> curves = BuildSpanCurves(ramp1, ramp2, out int ramp1Curves, out int ramp2Curves);

            int copies = 1 + math.max(0, GetParallelCount());
            float roadWidth = m_CurrentRoadWidth > 0f ? m_CurrentRoadWidth : EstimateRoadWidth(road);
            float offset = (math.abs(GetParallelOffsetUnits()) * 8f + roadWidth) * (GetParallelPositiveSide() ? 1f : -1f);

            SlopeResult result = default;

            for (int copy = 0; copy < copies; copy++)
            {
                float3 shift = new(copy * offset, 0f, 0f);

                for (int i = 0; i < curves.Count; i++)
                {
                    Bezier4x3 curve = curves[i];
                    float3 a = position + math.mul(rotation, new float3(curve.a.x, 0f, curve.a.z) + shift);
                    float3 d = position + math.mul(rotation, new float3(curve.d.x, 0f, curve.d.z) + shift);

                    float ay = TerrainUtils.SampleHeight(ref terrain, a) + curve.a.y;
                    float dy = TerrainUtils.SampleHeight(ref terrain, d) + curve.d.y;
                    float slope = math.abs(dy - ay) / math.max(0.1f, math.distance(a.xz, d.xz));

                    if (i < ramp1Curves) result.Ramp1 = math.max(result.Ramp1, slope);
                    else if (i >= curves.Count - ramp2Curves) result.Ramp2 = math.max(result.Ramp2, slope);
                    else result.Span = math.max(result.Span, slope);
                }
            }

            return result;
        }
        #endregion
    }
}