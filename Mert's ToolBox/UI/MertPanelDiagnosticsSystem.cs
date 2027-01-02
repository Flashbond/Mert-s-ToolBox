using Colossal.UI.Binding;
using Game.Tools;
using Game.UI;
using MertsToolBox.Core;
using System;
using System.Linq;

namespace MertsToolBox.UI
{
    /// <summary>Writes the UI's tool options panel report to the mod log, with the active tool and loaded mods.</summary>
    public partial class MertPanelDiagnosticsSystem : UISystemBase
    {
        private static readonly string[] s_IgnoredPrefixes =
        {
            "System", "Unity", "Colossal", "Game", "Mono", "mscorlib", "netstandard", "cohtml", "Newtonsoft"
        };

        private bool m_ModListLogged;

        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(new TriggerBinding<string>("MertsToolBox", "PanelDiag", Report));
        }

        private void Report(string panel)
        {
            try
            {
                if (!m_ModListLogged)
                {
                    m_ModListLogged = true;
                    string mods = string.Join(", ", AppDomain.CurrentDomain.GetAssemblies()
                        .Select(a => a.GetName().Name)
                        .Where(n => !s_IgnoredPrefixes.Any(p => n.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                        .OrderBy(n => n));
                    ModRuntime.Log($"[DIAG] Assemblies: {mods}"); // Diagnostics
                }

                ToolSystem toolSystem = World.GetExistingSystemManaged<ToolSystem>();
                ToolBaseSystem tool = toolSystem?.activeTool;
                ModRuntime.Log($"[DIAG] Panel: activeTool={tool?.toolID} prefab={tool?.GetPrefab()?.name}\n{panel}"); // Diagnostics
            }
            catch (Exception e)
            {
                ModRuntime.Warn($"[DIAG] Panel report failed: {e.Message}");
            }
        }
    }
}
