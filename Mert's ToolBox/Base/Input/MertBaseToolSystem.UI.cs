using Game.Prefabs;
using MertsToolBox.Management;
using Unity.Entities;

namespace MertsToolBox
{
    public abstract partial class MertBaseToolSystem
    {
        #region Tool Session Variables
        protected float m_CurrentRoadWidth = 8f;
        #endregion

        #region UI State Management
        /// <summary>
        /// Enables or disables the tool state, triggering context captures, activations, or graceful exits accordingly.
        /// </summary>
        public virtual void SetToolState(bool isEnabled)
        {
            if (ToolEnabled == isEnabled) return;

            ToolEnabled = isEnabled;

            if (isEnabled)
            {
                MertToolState.ActiveTool = this;
                DisableVanillaElevation();

                CaptureLaunchRestoreContext();

                NetPrefab currentRoad = TryGetCurrentSelectedRoadPrefab();
                m_CurrentRoadWidth = currentRoad != null ? GetOrCreateRoadWidth(currentRoad) : 8f;

                ClearUndoHistory();

                OnToolActivated();
                PrimeAndShowPreviewOnEnable();
            }
        }

        /// <summary>
        /// Requests the active tool to disable and executes a graceful exit using the specified mode.
        /// </summary>
        public virtual void RequestDisable(ToolExitMode exitMode)
        {
            if (!ToolEnabled) return;

            OnToolDeactivated();
            ExecuteGracefulExit(exitMode);
        }

        private bool m_IsRefreshingRoad;

        /// <summary>
        /// Araç açık kalarak bu yola geçilebilir mi? Yol aynı sekmede olmalı ve araca uymalı.
        /// </summary>
        public bool CanHostRoad(NetPrefab road)
        {
            if (road == null || !IsStandardRoadPrefab(road))
                return false;

            // Farklı sekme veya kategorideki bir yol seçilirse araç kapanır.
            Entity currentTab = ResolveCategoryFromRoadPrefab(MertToolState.LaunchRoadPrefab);
            if (currentTab == Entity.Null || ResolveCategoryFromRoadPrefab(road) != currentTab)
                return false;

            if (IsTrackLikePrefab(road))
                return ToolId == "SoftBlock";

            if (IsPierLikePrefab(road))
                return ToolId == "Helix";

            return true;
        }

        /// <summary>
        /// Vanilla yeni yolu seçtikten sonra mührü o yolla yeniden kurar.
        /// </summary>
        public void RefreshAfterRoadChange()
        {
            if (!ToolEnabled || m_IsRefreshingRoad)
                return;

            NetPrefab road = TryGetCurrentSelectedRoadPrefab();

            if (!IsCurrentPrefabValid() || !CanHostRoad(road))
            {
                RequestDisable(ToolExitMode.VanillaToolbarClear);
                return;
            }

            try
            {
                m_IsRefreshingRoad = true;

                CaptureLaunchRestoreContext();
                m_CurrentRoadWidth = GetOrCreateRoadWidth(road);
                PrimeAndShowPreviewOnEnable();
            }
            finally
            {
                m_IsRefreshingRoad = false;
            }
        }
        #endregion
    }
}