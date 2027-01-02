using System;
using Game.Prefabs;
using Unity.Entities;

namespace MertsToolBox.Management
{
    internal static class MertToolbarHandoffMemory
    {
        #region State Queries
        /// <summary>
        /// Returns whether any custom toolbox tool is currently open and enabled.
        /// </summary>
        public static bool IsAnyCustomToolOpen()
        {
            MertBaseToolSystem tool = MertToolState.ActiveTool;
            return tool != null && tool.ToolEnabled;
        }

        /// <summary>
        /// Returns whether the given prefab matches the shared runtime stamp name.
        /// </summary>
        public static bool IsCurrentStamp(PrefabBase prefab)
        {
            if (prefab == null || string.IsNullOrEmpty(prefab.name)) return false;

            return string.Equals(prefab.name, "MertsToolBox_RuntimeStamp", StringComparison.Ordinal);
        }

        /// <summary>
        /// Resolves an asset entity to a road net prefab if supported.
        /// </summary>
        public static bool IsSupportedNetPrefab(
            Entity assetEntity,
            out NetPrefab netPrefab)
        {
            netPrefab = null;

            if (!TryResolvePrefab(assetEntity, out var prefab))
                return false;

            if (prefab is not NetPrefab net)
                return false;

            netPrefab = net;
            return true;
        }
        #endregion

        #region Prefab & Entity Resolution
        /// <summary>
        /// Attempts to resolve the prefab asset associated with an ECS entity.
        /// </summary>
        public static bool TryResolvePrefab(
            Entity entity,
            out PrefabBase prefab)
        {
            prefab = null;

            if (entity == Entity.Null)
                return false;

            var prefabSystem = GetPrefabSystem();
            if (prefabSystem == null)
                return false;

            return prefabSystem.TryGetPrefab(entity, out prefab);
        }

        /// <summary>
        /// Attempts to resolve the ECS entity backing a road net prefab.
        /// </summary>
        public static bool TryResolveEntity(
            NetPrefab prefab,
            out Entity entity)
        {
            entity = Entity.Null;

            if (prefab == null)
                return false;

            var prefabSystem = GetPrefabSystem();
            if (prefabSystem == null)
                return false;

            entity = prefabSystem.GetEntity(prefab);
            return entity != Entity.Null;
        }

        /// <summary>
        /// Retrieves the active PrefabSystem from the default game world, if available.
        /// </summary>
        private static PrefabSystem GetPrefabSystem()
        {
            return World.DefaultGameObjectInjectionWorld?
                .GetExistingSystemManaged<PrefabSystem>();
        }
        #endregion
    }
}