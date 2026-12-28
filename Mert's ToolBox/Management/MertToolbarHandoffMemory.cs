using System;
using Game.Prefabs;
using Unity.Entities;

namespace MertsToolBox.Management
{
    internal static class MertToolbarHandoffMemory
    {
        public static bool IsAnyCustomToolOpen()
        {
            MertBaseToolSystem tool = MertToolState.ActiveTool;
            return tool != null && tool.ToolEnabled;
        }

        public static bool IsCurrentStamp(PrefabBase prefab)
        {
            if (prefab == null || string.IsNullOrEmpty(prefab.name)) return false;

            return string.Equals(prefab.name, "MertsToolBox_RuntimeStamp", StringComparison.Ordinal);
        }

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

        private static PrefabSystem GetPrefabSystem()
        {
            return World.DefaultGameObjectInjectionWorld?
                .GetExistingSystemManaged<PrefabSystem>();
        }

    }
}