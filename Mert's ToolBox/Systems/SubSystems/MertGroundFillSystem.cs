using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using MertsToolBox.Management;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace MertsToolBox.Systems
{
    /// <summary>
    /// Quay / Ground Fill: zeroes the elevation of ramp and entry-tail courses (treating the road as "on ground"),
    /// leaving the span untouched. Does not modify terrain directly; the game does so when placing the fill.
    ///
    /// Classification uses horizontal distance only (road assumed flat): terrain height or slope does not affect it.
    /// Registration: updateSystem.UpdateBefore&lt;MertGroundFillSystem&gt;(SystemUpdatePhase.Modification1);
    /// </summary>
    public partial class MertGroundFillSystem : GameSystemBase
    {
        #region Constants & Types
        private const float k_Joint = 0.5f;   // distance threshold for treating two points as shared (m)

        // Ramp-span joint node: true = ground both sides of the joint, false = leave untouched (legacy behavior).
        private static readonly bool k_GroundAtJoint = true;

        /// <summary>Free endpoint of a course chain. IsStart: course 'a' end (Ramp 1 side).</summary>
        private struct FreeEnd
        {
            public float2 Position;
            public bool IsStart;
        }
        #endregion

        #region Fields & State
        private ToolSystem m_ToolSystem;
        private ObjectToolSystem m_ObjectToolSystem;
        private EntityQuery m_CourseQuery;
        private readonly List<Entity> m_Courses = new();
        private readonly List<Bezier4x3> m_Curves = new();
        private readonly List<FreeEnd> m_Ends = new();
        private readonly List<Entity> m_SpanCourses = new();
        private readonly List<float2> m_RampPoints = new();
        #endregion

        #region Lifecycle Methods
        /// <summary>
        /// Resolves tool systems and creates the updated NetCourse query required for execution.
        /// </summary>
        protected override void OnCreate()
        {
            base.OnCreate();
            m_ToolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            m_ObjectToolSystem = World.GetOrCreateSystemManaged<ObjectToolSystem>();
            m_CourseQuery = GetEntityQuery(
                ComponentType.ReadOnly<CreationDefinition>(),
                ComponentType.ReadWrite<NetCourse>(),
                ComponentType.ReadOnly<Updated>());
            RequireForUpdate(m_CourseQuery);
        }

        /// <summary>
        /// Zeroes elevations on ramp courses and optionally grounds shared ramp-span joints during active Span previews.
        /// </summary>
        protected override void OnUpdate()
        {
            if (!(MertToolState.ActiveTool is SpanToolSystem quickSpan) || !quickSpan.ToolEnabled)
                return;

            // No Fill: do not touch anything.
            if (quickSpan.GetFillMode() == SpanFillMode.None)
                return;

            if (m_ToolSystem.activeTool != m_ObjectToolSystem)
                return;

            CollectCourses();
            CollectFreeEnds();
            if (m_Ends.Count == 0)
                return;

            float ramp1 = quickSpan.GetBuiltRamp1Length();
            float span = quickSpan.GetSpanLength();
            float total = ramp1 + span + quickSpan.GetBuiltRamp2Length();

            int ramps = 0, spans = 0;
            m_SpanCourses.Clear();
            m_RampPoints.Clear();
            for (int i = 0; i < m_Courses.Count; i++)
            {
                float2 middle = MathUtils.Position(m_Curves[i], 0.5f).xz;

                float nearest = float.MaxValue;
                bool isStart = true;
                foreach (FreeEnd end in m_Ends)
                {
                    float d = math.distance(middle, end.Position);
                    if (d < nearest)
                    {
                        nearest = d;
                        isStart = end.IsStart;
                    }
                }

                float fromStart = isStart ? nearest : total - nearest;
                if (fromStart > ramp1 && fromStart < ramp1 + span)
                {
                    m_SpanCourses.Add(m_Courses[i]);
                    spans++;
                    continue;
                }

                NetCourse course = EntityManager.GetComponentData<NetCourse>(m_Courses[i]);
                course.m_Elevation = default;
                course.m_StartPosition.m_Elevation = default;
                course.m_EndPosition.m_Elevation = default;
                EntityManager.SetComponentData(m_Courses[i], course);
                m_RampPoints.Add(m_Curves[i].a.xz);
                m_RampPoints.Add(m_Curves[i].d.xz);
                ramps++;
            }

            if (k_GroundAtJoint)
                GroundSharedJoints();
        }
        #endregion

        #region Course Collection & Classification
        /// <summary>
        /// Collects new road courses created by the tool (excluding split/connection courses for existing roads).
        /// </summary>
        private void CollectCourses()
        {
            m_Courses.Clear();
            m_Curves.Clear();

            using NativeArray<Entity> entities = m_CourseQuery.ToEntityArray(Allocator.Temp);
            foreach (Entity entity in entities)
            {
                CreationDefinition def = EntityManager.GetComponentData<CreationDefinition>(entity);
                if (def.m_Original != Entity.Null || def.m_Prefab == Entity.Null
                    || !EntityManager.HasComponent<NetGeometryData>(def.m_Prefab))
                    continue;

                m_Courses.Add(entity);
                m_Curves.Add(EntityManager.GetComponentData<NetCourse>(entity).m_Curve);
            }
        }

        /// <summary>
        /// Collects course endpoints that are not shared with any other course.
        /// </summary>
        private void CollectFreeEnds()
        {
            m_Ends.Clear();
            for (int i = 0; i < m_Curves.Count; i++)
            {
                AddIfFree(m_Curves[i].a.xz, i, true);
                AddIfFree(m_Curves[i].d.xz, i, false);
            }
        }
        #endregion

        #region Joint Grounding & Helpers
        /// <summary>
        /// If two courses supply different elevations at a shared node, the game picks one and the ramp on that
        /// side stays elevated. Zeroes the span course endpoint shared with a ramp without touching its body.
        /// </summary>
        private void GroundSharedJoints()
        {
            foreach (Entity entity in m_SpanCourses)
            {
                NetCourse course = EntityManager.GetComponentData<NetCourse>(entity);
                bool changed = false;

                if (TouchesRamp(course.m_Curve.a.xz))
                {
                    course.m_StartPosition.m_Elevation = default;
                    changed = true;
                }

                if (TouchesRamp(course.m_Curve.d.xz))
                {
                    course.m_EndPosition.m_Elevation = default;
                    changed = true;
                }

                if (changed)
                    EntityManager.SetComponentData(entity, course);
            }
        }

        /// <summary>
        /// Appends a course endpoint to the free-end list if no other course lies within joint distance.
        /// </summary>
        private void AddIfFree(float2 p, int self, bool isStart)
        {
            for (int i = 0; i < m_Curves.Count; i++)
            {
                if (i != self
                    && (math.distance(p, m_Curves[i].a.xz) < k_Joint || math.distance(p, m_Curves[i].d.xz) < k_Joint))
                    return;
            }

            m_Ends.Add(new FreeEnd { Position = p, IsStart = isStart });
        }

        /// <summary>
        /// Returns whether a 2D point lies within joint distance of any recorded ramp endpoint.
        /// </summary>
        private bool TouchesRamp(float2 p)
        {
            foreach (float2 q in m_RampPoints)
            {
                if (math.distance(p, q) < k_Joint)
                    return true;
            }

            return false;
        }
        #endregion
    }
}