using Game.Tools;
using MertsToolBox.Management;

namespace MertsToolBox
{
    public abstract partial class MertBaseToolSystem
    {
        #region Fields & State
        protected bool m_HasStoredSnapMask;
        protected Snap m_StoredSnapMask;
        #endregion

        #region State Retrieval
        /// <summary>
        /// Gets a value indicating whether geometry snapping is currently enabled.
        /// </summary>
        public virtual bool IsSnapGeometryEnabled() => MertToolState.SnapGeometryEnabled;

        /// <summary>
        /// Controls whether geometry snapping starts enabled when this tool activates.
        /// </summary>
        protected virtual bool DefaultSnapEnabledOnActivate => true;

        public virtual bool IsPerpendicularSnapEnabled() => false;
        public virtual void QueuePerpendicularSnapToggle() { }
        #endregion

        #region Input Queuing & Toggling
        public void QueueSnapToggle() => ToggleSnap();

        public virtual void ToggleSnap()
        {
            MertToolState.SnapGeometryEnabled = !MertToolState.SnapGeometryEnabled;

            if (OverridesObjectToolSnapMask)
                ApplySnapMaskToActiveTool();

            if (ToolEnabled)
                QueuePreviewRebuild();
        }
        #endregion

        #region Mask Computation & Application
        protected virtual Snap GetObjectToolSnapMask()
        {
            return GetGlobalUserSnapMask();
        }

        private Snap GetGlobalUserSnapMask()
        {
            return MertToolState.BuildGlobalSnapMask();
        }

        private void ApplySnapMaskToActiveTool()
        {
            if (m_ToolSystem?.activeTool == null)
                return;

            Snap targetSnap = GetObjectToolSnapMask();

            if (m_ToolSystem.activeTool == m_ObjectToolSystem)
            {
                Snap zoneBit = m_NetToolSystem != null
                    ? (m_NetToolSystem.selectedSnap & Snap.ShowZones)
                    : Snap.None;

                m_ObjectToolSystem.selectedSnap = (targetSnap & ~Snap.ShowZones) | zoneBit;
            }
            else
            {
                m_ToolSystem.activeTool.selectedSnap = targetSnap;
            }
        }

        protected virtual void ApplyPerpendicularSnapIfEnabled() { }
        #endregion
    }
}