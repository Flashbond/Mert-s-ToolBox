using Colossal;
using System.Collections.Generic;

namespace MertsToolBox.Settings
{
    public class LocaleEN : IDictionarySource
    {
        private readonly ToolBoxSettings m_Settings;

        public LocaleEN(ToolBoxSettings settings)
        {
            m_Settings = settings;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(
            IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                { m_Settings.GetSettingsLocaleID(), "Mert's ToolBox" },

                // --- Tabs ---
                { m_Settings.GetOptionTabLocaleID(ToolBoxSettings.TAB_GENERAL), "Key Bindings" },
                { m_Settings.GetOptionTabLocaleID(ToolBoxSettings.TAB_ROUNDABOUT), "Perfect Shape" },
                { m_Settings.GetOptionTabLocaleID(ToolBoxSettings.TAB_HELIX), "Procedural Helix" },
                { m_Settings.GetOptionTabLocaleID(ToolBoxSettings.TAB_SOFTBLOCK), "Soft Block" },
                { m_Settings.GetOptionTabLocaleID(ToolBoxSettings.TAB_GRID), "Smart Grid" },
                { m_Settings.GetOptionTabLocaleID(ToolBoxSettings.TAB_SPAN), "Quick Span" },

                // --- Groups ---
                { m_Settings.GetOptionGroupLocaleID(ToolBoxSettings.GROUP_KEYBINDS), "Global Shortcuts" },
                { m_Settings.GetOptionGroupLocaleID(ToolBoxSettings.GROUP_DEFAULTS), "Defaults" },
                { m_Settings.GetOptionGroupLocaleID(ToolBoxSettings.GROUP_CONTROLS), "Controls" },

                // --- Key Bindings Map (Genel Başlık) ---
                { m_Settings.GetBindingMapLocaleID(), "Toolbox Controls" },

                // --- Individual Key Bindings ---
                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.FocusLastNumericField), "Enter Last Numeric Field" },
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.FocusLastNumericFieldKey)), "Enter Last Numeric Field" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.FocusLastNumericFieldKey)), "Re-enters the last edited numeric input field in the active tool panel." },

                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.UndoToolParameter), "Undo Parameter Change" },
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.UndoToolParameterKey)), "Undo Parameter Change" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.UndoToolParameterKey)), "Reverts the last adjustment made to the active tool's parameters." },

                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.RedoToolParameter), "Redo Parameter Change" },                
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.RedoToolParameterKey)), "Redo Parameter Change" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.RedoToolParameterKey)), "Restores the previously undone parameter adjustment." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.SuppressCrosswalks)), "Remove Crosswalks (Zebra Crossing for British :)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.SuppressCrosswalks)), "Sets crosswalks (zebra crossings) removal as the default behavior in active tools." },

                // -------------------------
                // Shape
                // -------------------------
                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.OpenShapeTool), "Open Perfect Shape" },
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.OpenShapeToolKey)), "Open Perfect Shape" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.OpenShapeToolKey)), "Toggles the Perfect Shape tool on or off." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultShapeDimension)), "Default Shape Dimension (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultShapeDimension)), "Sets the starting dimension used when the Shape tool is opened." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultShapeIndex)), "Default Shape" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultShapeIndex)), "Sets the default shape selected when opening Perfect Shape." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForShapeDimensionAdjustment)), "Use Ctrl+Wheel for precise Dimension adjustment" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForShapeDimensionAdjustment)), "Allows the Shape tool dimension to be adjusted with Ctrl+Mouse Wheel. Recommended to turn this off if it conflicts with another binding." },

                // -------------------------
                // Helix
                // -------------------------
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultHelixDiameter)), "Default Helix Diameter (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultHelixDiameter)), "Sets the starting diameter used when the Helix tool is opened." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultTurns)), "Default Turns" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultTurns)), "Sets the default number of full turns used by the Helix tool." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultClearance)), "Default Clearance (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultClearance)), "Sets the default vertical clearance between Helix levels." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultDirection)), "Default Helix Winding Direction" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultDirection)), "Sets the default winding direction of Helix." },

                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.OpenHelixTool), "Open Procedural Helix" },
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.OpenHelixToolKey)), "Open Procedural Helix" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.OpenHelixToolKey)), "Toggles the Procedural Helix tool on or off." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForHelixTurnAdjustment)), "Use Ctrl+Wheel for precise Turn adjustment" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForHelixTurnAdjustment)), "Allows the Helix tool turns to be adjusted with Ctrl+Mouse Wheel. Recommended to turn this off if it conflicts with another binding." },

                // -------------------------
                // Soft Block
                // -------------------------
                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.OpenSoftBlockTool), "Open Soft Block" },
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.OpenSoftBlockToolKey)), "Open Soft Block" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.OpenSoftBlockToolKey)), "Toggles the Soft Block tool on or off." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockWidth)), "Default Shape Width (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockWidth)), "Sets the starting width used when the Soft Block tool is opened." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockLength)), "Default Shape Length (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockLength)), "Sets the starting length used when the Soft Block tool is opened." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockLengthLock)), "Default Length Lock" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockLengthLock)), "Locks length parameter value to width value." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockBorderRadius)), "Default Border Radius (R)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockBorderRadius)), "Sets the border radius when the Soft Block tool is opened." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockStraightCorners)), "Default Straight Corners" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSoftBlockStraightCorners)), "Enables straight corners by default." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForSoftBlockBorderRadius)), "Use Ctrl+Wheel for precise Border Radius adjustment" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForSoftBlockBorderRadius)), "Allows the Soft Block border radius to be adjusted with Ctrl+Mouse Wheel. Recommended to turn this off if it conflicts with another binding." },

                // -------------------------
                // Grid
                // -------------------------
                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.OpenGridTool), "Open Smart Grid" },
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.OpenGridToolKey)), "Open Smart Grid" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.OpenGridToolKey)), "Toggles the Smart Grid tool on or off." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultBlockWidthU)), "Default Block Width (U)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultBlockWidthU)), "Sets the default block width used by the Grid tool, measured in cell units." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultBlockLengthU)), "Default Block Depth (U)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultBlockLengthU)), "Sets the default block depth used by the Grid tool, measured in cell units." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultColumns)), "Default Columns" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultColumns)), "Sets the default number of columns used by the Grid tool." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultRows)), "Default Rows" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultRows)), "Sets the default number of rows used by the Grid tool." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.SuppressTrafficLights)), "Remove Traffic Lights" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.SuppressTrafficLights)), "Sets traffic lights removal as the default behavior in Grid tool." },

                // -------------------------
                // Quick Span
                // -------------------------
                { m_Settings.GetBindingKeyLocaleID(ToolBoxSettings.OpenSpanTool), "Open Quick Span" },
                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.OpenSpanToolKey)), "Open Quick Span" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.OpenSpanToolKey)), "Toggles the Quick Span tool on or off." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSpanMaximumSlope)), "Default Maximum Slope (%)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSpanMaximumSlope)), "Sets the maximum allowed inclination for Auto Adjust mode." },

                 { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSpanAutoAdjust)), "Default Auto Adjust Mode" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSpanAutoAdjust)), "Automatically adjusts ramp lengths to stay within the maximum slope limit for the current elevation and terrain." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSpanRampLength)), "Default Ramp Length (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSpanRampLength)), "Sets the default length used for both entry and exit ramps in Quick Span." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSpanLengthLock)), "Default Length Lock" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSpanLengthLock)), "Locks the length of Ramp 2 to Ramp 1 value." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSpanSpanLength)), "Default Span Length (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSpanSpanLength)), "Sets the default elevated deck/span length used by Quick Span." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSpanElevation)), "Default Span Height (m)" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSpanElevation)), "Sets the default elevation offset used by Quick Span." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.DefaultSpanFillMode)), "Default Fill Mode" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.DefaultSpanFillMode)), "Sets the default fill behavior under Quick Span ramps." },

                { m_Settings.GetOptionLabelLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForSpanLengthAdjustment)), "Use Ctrl+Wheel for precise Span Length adjustment" },
                { m_Settings.GetOptionDescLocaleID(nameof(ToolBoxSettings.UseCtrlWheelForSpanLengthAdjustment)), "Allows the Quick Span length to be adjusted with Ctrl+Mouse Wheel. Recommended to turn this off if it conflicts with another binding." },
            };
        }

        public void Unload()
        {
        }
    }
}