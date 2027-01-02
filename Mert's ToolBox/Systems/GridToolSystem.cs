using Colossal.Mathematics;
using Game.Prefabs;
using MertsToolBox.Core;
using MertsToolBox.Management;
using MertsToolBox.Utilities.Preset;
using System.Collections.Generic;
using Unity.Mathematics;

namespace MertsToolBox.Systems
{
    public partial class GridToolSystem : MertBaseToolSystem
    {
        #region Fields & Properties
        private int m_CurrentSessionBlockWidthU = -1;
        private int m_CurrentSessionBlockLengthU = -1;
        private int m_CurrentSessionColumns = -1;
        private int m_CurrentSessionRows = -1;
        private bool m_IsAlternating = false;
        private bool m_IsOrientationLeftBottom = false;

        private int m_PendingBlockWidthChange = 0;
        private int m_PendingBlockLengthChange = 0;
        private int m_PendingColsChange = 0;
        private int m_PendingRowsChange = 0;
        private bool m_PendingToggleAlternating = false;
        private bool m_PendingToggleOrientation = false;

        private int? m_PendingSetBlockWidthU = null;
        private int? m_PendingSetBlockLengthU = null;
        private int? m_PendingSetColumns = null;
        private int? m_PendingSetRows = null;

        /// <summary>
        /// Gets the name of the tool.
        /// </summary>
        public override string ToolId => "Grid";
        public override string ToolName => "Smart Grid";

        /// <summary>
        /// Indicates whether this tool requires snap enforcement.
        /// </summary>
        protected override bool RequiresSnapEnforcement => true;
        /// <summary>
        /// Indicates whether this tool requires traffic lights suppression.
        /// </summary>
        protected override bool SupportsTrafficLightSuppression => true;
        #endregion

        #region Preset System
        public override MertToolPreset CreatePresetSnapshot()
        {
            NetPrefab prefab = TryGetCurrentSelectedRoadPrefab();
            string prefabName = prefab?.name ?? "UnknownRoad";

            int blockWidth = GetCurrentBlockWidthU();
            int blockLength = GetCurrentBlockLengthU();
            int columns = GetCurrentColumns();
            int rows = GetCurrentRows();

            return new MertToolPreset
            {
                ToolId = ToolId,
                ToolName = ToolName,
                PrefabName = prefabName,
                DisplayName = SanitizeFileName(
                    $"{ToolId}_{prefabName}_Block{blockWidth}x{blockLength}U_Grid{columns}x{rows}" +
                    $"{(m_IsAlternating ? "_Alternating" : "")}" +
                    $"{(m_IsOrientationLeftBottom ? "_Left-Bottom" : "_Right-Bottom")}" +
                    $"{(MertToolState.SuppressCrosswalks ? "_NoCrosswalks" : "")}"
                ),
                Values = new Dictionary<string, float>
                {
                    ["BlockWidthU"] = blockWidth,
                    ["BlockLengthU"] = blockLength,
                    ["Columns"] = columns,
                    ["Rows"] = rows,
                    ["Alternating"] = m_IsAlternating ? 1f : 0f,
                    ["OrientationLeftBottom"] = m_IsOrientationLeftBottom ? 1f : 0f,
                    ["NoCrosswalks"] = MertToolState.SuppressCrosswalks ? 1f : 0f
                }
            };
        }

        public override void ApplyPresetSnapshot(MertToolPreset preset)
        {
            if (preset?.Values == null)
                return;

            if (preset.Values.TryGetValue("BlockWidthU", out float blockWidth))
                m_CurrentSessionBlockWidthU = math.clamp((int)blockWidth, 1, 24);

            if (preset.Values.TryGetValue("BlockLengthU", out float blockLength))
                m_CurrentSessionBlockLengthU = math.clamp((int)blockLength, 1, 24);

            if (preset.Values.TryGetValue("Columns", out float columns))
                m_CurrentSessionColumns = math.clamp((int)columns, 1, 24);

            if (preset.Values.TryGetValue("Rows", out float rows))
                m_CurrentSessionRows = math.clamp((int)rows, 1, 24);

            if (preset.Values.TryGetValue("Alternating", out float alternating))
                m_IsAlternating = alternating >= 0.5f;

            if (preset.Values.TryGetValue("OrientationLeftBottom", out float orientation))
                m_IsOrientationLeftBottom = orientation >= 0.5f;

            if (preset.Values.TryGetValue("NoCrosswalks", out float noCrosswalks))
                MertToolState.SuppressCrosswalks = noCrosswalks >= 0.5f;

            QueuePreviewRebuild();
        }
        #endregion

        #region Tool State & Lifecycle
        /// <summary>
        /// Called when the tool is activated to handle state cleanup or initialization.
        /// </summary>
        protected override void OnToolActivated()
        {
            _ = GetCurrentBlockWidthU();
            _ = GetCurrentBlockLengthU();
            _ = GetCurrentColumns();
            _ = GetCurrentRows();
        }

        /// <summary>
        /// Called when the tool is deactivated to perform necessary cleanup flags.
        /// </summary>
        protected override void OnToolDeactivated() { }
        #endregion

        #region Input Queuing % State
        protected override void RetrieveParametersFromSettings(int toolIndex, int paramIndex)
        {
            if (toolIndex != 4 || Mod.settings == null)
                return;

            switch (paramIndex)
            {
                case 0:
                    m_CurrentSessionBlockWidthU = Mod.settings.DefaultBlockWidthU;
                    break;

                case 1:
                    m_CurrentSessionBlockLengthU = Mod.settings.DefaultBlockLengthU;
                    break;

                case 2:
                    m_CurrentSessionColumns = Mod.settings.DefaultColumns;
                    break;

                case 3:
                    m_CurrentSessionRows = Mod.settings.DefaultRows;
                    break;
            }

            QueuePreviewRebuild();
        }
        /// <summary>
        /// Queues a change in the block width based on the given direction.
        /// </summary>
        public void QueueBlockWidthChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingBlockWidthChange += direction;
        }

        /// <summary>
        /// Queues a change in the block length based on the given direction.
        /// </summary>
        public void QueueBlockLengthChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingBlockLengthChange += direction;
        }

        /// <summary>
        /// Queues a change in the number of columns based on the given direction.
        /// </summary>
        public void QueueColsChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingColsChange += direction;
        }

        /// <summary>
        /// Queues a change in the number of rows based on the given direction.
        /// </summary>
        public void QueueRowsChange(int direction)
        {
            RegisterUndoForButton();
            m_PendingRowsChange += direction;
        }

        /// <summary>
        /// Queues a toggle action for the alternating one-way road pattern.
        /// </summary>
        public void QueueToggleAlternating()
        {
            if (!IsCurrentPrefabValidForOneWayPattern())
                return;

            RegisterUndoForButton();
            m_PendingToggleAlternating = true;
        }

        /// <summary>
        /// Queues a toggle action for the one-way road orientation.
        /// </summary>
        public void QueueToggleOrientation()
        {
            if (!IsCurrentPrefabValidForOneWayPattern())
                return;

            RegisterUndoForButton();
            m_PendingToggleOrientation = true;
        }

        public void QueueSetBlockWidth(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetBlockWidthU = (int)math.round(value);
        }

        public void QueueSetBlockLength(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetBlockLengthU = (int)math.round(value);
        }

        public void QueueSetColumns(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetColumns = (int)math.round(value);
        }

        public void QueueSetRows(float value)
        {
            if (!float.IsFinite(value))
                return;

            RegisterUndoForButton();
            m_PendingSetRows = (int)math.round(value);
        }

        #endregion

        #region Metrics & State Retrieval
        /// <summary>
        /// Retrieves the current block width in units, applying default settings if uninitialized.
        /// </summary>
        public int GetCurrentBlockWidthU() { if (m_CurrentSessionBlockWidthU < 0) m_CurrentSessionBlockWidthU = Mod.settings != null ? Mod.settings.DefaultBlockWidthU : 6; return m_CurrentSessionBlockWidthU; }

        /// <summary>
        /// Retrieves the current block length in units, applying default settings if uninitialized.
        /// </summary>
        public int GetCurrentBlockLengthU() { if (m_CurrentSessionBlockLengthU < 0) m_CurrentSessionBlockLengthU = Mod.settings != null ? Mod.settings.DefaultBlockLengthU : 6; return m_CurrentSessionBlockLengthU; }

        /// <summary>
        /// Retrieves the current number of columns, applying default settings if uninitialized.
        /// </summary>
        public int GetCurrentColumns() { if (m_CurrentSessionColumns < 0) m_CurrentSessionColumns = Mod.settings != null ? Mod.settings.DefaultColumns : 2; return m_CurrentSessionColumns; }

        /// <summary>
        /// Retrieves the current number of rows, applying default settings if uninitialized.
        /// </summary>
        public int GetCurrentRows() { if (m_CurrentSessionRows < 0) m_CurrentSessionRows = Mod.settings != null ? Mod.settings.DefaultRows : 2; return m_CurrentSessionRows; }

        /// <summary>
        /// Gets a value indicating whether the alternating road pattern is active.
        /// </summary>
        public bool GetIsAlternating() => m_IsAlternating;

        /// <summary>
        /// Gets a value indicating whether the road orientation starts from the left-bottom.
        /// </summary>
        public bool GetIsOrientationLeftBottom() => m_IsOrientationLeftBottom;

        protected override bool ResetOneWaySpecificOptions()
        {
            bool changed = false;

            if (m_IsAlternating)
            {
                m_IsAlternating = false;
                changed = true;
            }

            if (m_IsOrientationLeftBottom)
            {
                m_IsOrientationLeftBottom = false;
                changed = true;
            }

            return changed;
        }
        #endregion

        #region Core Tool Processing
        /// <summary>
        /// Processes user inputs and applies queued changes to the grid tool state.
        /// </summary>
        protected override void ProcessToolInput()
        {
            EnforceOneWayOnlyOptions();

            if (m_PendingSetBlockWidthU.HasValue)
            {
                SetCurrentBlockWidthU(m_PendingSetBlockWidthU.Value);
                m_PendingSetBlockWidthU = null;
                m_PendingBlockWidthChange = 0;
            }

            if (m_PendingSetBlockLengthU.HasValue)
            {
                SetCurrentBlockLengthU(m_PendingSetBlockLengthU.Value);
                m_PendingSetBlockLengthU = null;
                m_PendingBlockLengthChange = 0;
            }

            if (m_PendingSetColumns.HasValue)
            {
                SetCurrentColumns(m_PendingSetColumns.Value);
                m_PendingSetColumns = null;
                m_PendingColsChange = 0;
            }

            if (m_PendingSetRows.HasValue)
            {
                SetCurrentRows(m_PendingSetRows.Value);
                m_PendingSetRows = null;
                m_PendingRowsChange = 0;
            }

            if (m_PendingBlockWidthChange != 0) { ChangeBlockWidth(m_PendingBlockWidthChange); m_PendingBlockWidthChange = 0; }
            if (m_PendingBlockLengthChange != 0) { ChangeBlockLength(m_PendingBlockLengthChange); m_PendingBlockLengthChange = 0; }
            if (m_PendingColsChange != 0) { ChangeCols(m_PendingColsChange); m_PendingColsChange = 0; }
            if (m_PendingRowsChange != 0) { ChangeRows(m_PendingRowsChange); m_PendingRowsChange = 0; }

            if (m_PendingToggleAlternating)
            {
                if (IsCurrentPrefabValidForOneWayPattern()) ToggleAlternating();
                m_PendingToggleAlternating = false;
            }

            if (m_PendingToggleOrientation)
            {
                if (IsCurrentPrefabValidForOneWayPattern()) ToggleOrientation();
                m_PendingToggleOrientation = false;
            }
        }

        // --- PUBLIC CHANGE METHODS---
        public void ChangeBlockWidth(int direction)
        {
            int nextValue = GetCurrentBlockWidthU() + direction;
            SetCurrentBlockWidthU(nextValue);
        }

        public void ChangeBlockLength(int direction)
        {
            int nextValue = GetCurrentBlockLengthU() + direction;
            SetCurrentBlockLengthU(nextValue);
        }

        public void ChangeCols(int direction)
        {
            int nextValue = GetCurrentColumns() + direction;
            SetCurrentColumns(nextValue);
        }

        public void ChangeRows(int direction)
        {
            int nextValue = GetCurrentRows() + direction;
            SetCurrentRows(nextValue);
        }

        public void ToggleAlternating()
        {
            SetIsAlternating(!m_IsAlternating);
        }

        public void ToggleOrientation()
        {
            SetIsOrientationLeftBottom(!m_IsOrientationLeftBottom);
        }

        // --- PRIVATE SETTER METHODS  ---
        private void SetCurrentBlockWidthU(int value)
        {
            int clamped = math.clamp(value, 2, 48);
            if (m_CurrentSessionBlockWidthU == clamped) return;

            m_CurrentSessionBlockWidthU = clamped;
            QueuePreviewRebuild();
        }

        private void SetCurrentBlockLengthU(int value)
        {
            int clamped = math.clamp(value, 2, 48);
            if (m_CurrentSessionBlockLengthU == clamped) return;

            m_CurrentSessionBlockLengthU = clamped;
            QueuePreviewRebuild();
        }

        private void SetCurrentColumns(int value)
        {
            int clamped = math.clamp(value, 1, 24);
            if (m_CurrentSessionColumns == clamped) return;

            m_CurrentSessionColumns = clamped;
            QueuePreviewRebuild();
        }

        private void SetCurrentRows(int value)
        {
            int clamped = math.clamp(value, 1, 24);
            if (m_CurrentSessionRows == clamped) return;

            m_CurrentSessionRows = clamped;
            QueuePreviewRebuild();
        }

        private void SetIsAlternating(bool value)
        {
            if (m_IsAlternating == value) return;

            m_IsAlternating = value;
            QueuePreviewRebuild();
        }

        private void SetIsOrientationLeftBottom(bool value)
        {
            if (m_IsOrientationLeftBottom == value) return;

            m_IsOrientationLeftBottom = value;
            QueuePreviewRebuild();
        }
        #endregion

        #region Geometry Generation
        /// <summary>
        /// Attempts to generate the sub-networks and cells for the grid geometry.
        /// </summary>
        protected override bool TryGenerateGeometry(NetPrefab roadPrefab, out ObjectSubNetInfo[] subNets, out int widthCells, out int depthCells, out float costElevation)
        {
            int blockWidthU = GetCurrentBlockWidthU();
            int blockLengthU = GetCurrentBlockLengthU();
            int columns = GetCurrentColumns();
            int rows = GetCurrentRows();

            float baseElevation = GetCurrentNetToolElevation();

            float stepX = (blockWidthU * 8f) + m_CurrentRoadWidth;
            float stepY = (blockLengthU * 8f) + m_CurrentRoadWidth;

            float originX = -0.5f * columns * stepX;
            float originY = -0.5f * rows * stepY;

            float[] xs = new float[columns + 1];
            float[] ys = new float[rows + 1];

            for (int i = 0; i <= columns; i++)
                xs[i] = originX + (columns - i) * stepX;

            for (int j = 0; j <= rows; j++)
                ys[j] = originY + (rows - j) * stepY;

            List<ObjectSubNetInfo> segmentList = new();
            int GetNodeIndex(int c, int r) => r * (columns + 1) + c;

            // Vertical roads
            for (int i = 0; i <= columns; i++)
            {
                bool isForward = IsVerticalForward(i);

                for (int j = 0; j < rows; j++)
                {
                    float3 p1 = new(xs[i], baseElevation, ys[j]);
                    float3 p2 = new(xs[i], baseElevation, ys[j + 1]);

                    int n1 = GetNodeIndex(i, j);
                    int n2 = GetNodeIndex(i, j + 1);

                    segmentList.Add(CreateStraightSegment(
                        roadPrefab,
                        isForward ? p1 : p2,
                        isForward ? p2 : p1,
                        isForward ? n1 : n2,
                        isForward ? n2 : n1));
                }
            }

            // Horizontal roads
            for (int j = 0; j <= rows; j++)
            {
                bool isForward = IsHorizontalForward(j);

                for (int i = 0; i < columns; i++)
                {
                    float3 p1 = new(xs[i], baseElevation, ys[j]);
                    float3 p2 = new(xs[i + 1], baseElevation, ys[j]);

                    int n1 = GetNodeIndex(i, j);
                    int n2 = GetNodeIndex(i + 1, j);

                    segmentList.Add(CreateStraightSegment(
                        roadPrefab,
                        isForward ? p1 : p2,
                        isForward ? p2 : p1,
                        isForward ? n1 : n2,
                        isForward ? n2 : n1));
                }
            }

            subNets = segmentList.ToArray();
            widthCells = (int)math.ceil((columns * stepX) / 8f);
            depthCells = (int)math.ceil((rows * stepY) / 8f);
            costElevation = baseElevation;

            return true;
        }

        /// <summary>
        /// Creates a straight sub-network segment between two points with proper node indexing.
        /// </summary>
        private ObjectSubNetInfo CreateStraightSegment(NetPrefab prefab, float3 start, float3 end, int startNode, int endNode)
        {
            float3 dir = end - start;

            return new ObjectSubNetInfo
            {
                m_NetPrefab = prefab,
                m_BezierCurve = new Bezier4x3(
                    start,
                    start + dir * (1f / 3f),
                    end - dir * (1f / 3f),
                    end),

                m_NodeIndex = new int2(startNode, endNode),
                m_ParentMesh = new int2(-1, -1),
            };
        }
        #endregion

        #region Helpers
        private bool IsVerticalForward(int column)
        {
            bool forward = true;

            if (m_IsAlternating && column % 2 != 0)
                forward = !forward;

            return forward;
        }

        private bool IsHorizontalForward(int row)
        {
            bool forward = m_IsOrientationLeftBottom;

            if (m_IsAlternating && row % 2 != 0)
                forward = !forward;

            return forward;
        }
        #endregion
    }
}