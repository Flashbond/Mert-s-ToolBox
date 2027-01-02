using Colossal.IO.AssetDatabase;
using Game.Input;
using Game.Modding;
using Game.Settings;
using Game.UI.Widgets;
using MertsToolBox.Systems;
using System;

namespace MertsToolBox.Settings
{
    [FileLocation("ModsSettings/MertsToolBox/MertsToolBox")]
    [SettingsUIKeyboardAction(FocusLastNumericField, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUIKeyboardAction(OpenShapeTool, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUIKeyboardAction(OpenHelixTool, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUIKeyboardAction(OpenSoftBlockTool, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUIKeyboardAction(OpenGridTool, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUIKeyboardAction(OpenSpanTool, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUIKeyboardAction(UndoToolParameter, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUIKeyboardAction(RedoToolParameter, ActionType.Button, usages: new string[] { "Tool" })]
    [SettingsUITabOrder(
        TAB_GENERAL,
        TAB_ROUNDABOUT,
        TAB_HELIX,
        TAB_SOFTBLOCK,
        TAB_GRID,
        TAB_SPAN
    )]
    [SettingsUIGroupOrder(GROUP_KEYBINDS, GROUP_DEFAULTS, GROUP_CONTROLS)]
    public class ToolBoxSettings : ModSetting
    {
        public const string TAB_GENERAL = "General";

        public const string TAB_ROUNDABOUT = "Perfect Shape";
        public const string TAB_HELIX = "Procedural Helix";
        public const string TAB_SOFTBLOCK = "Soft Block";
        public const string TAB_GRID = "Smart Grid";
        public const string TAB_SPAN = "Quick Span";

        public const string GROUP_KEYBINDS = "Key Bindings";
        public const string GROUP_DEFAULTS = "Defaults";
        public const string GROUP_CONTROLS = "Controls";

        public const string FocusLastNumericField = "FocusLastNumericField";
        public const string OpenShapeTool = "OpenShapeTool";
        public const string OpenHelixTool = "OpenHelixTool";
        public const string OpenSoftBlockTool = "OpenSoftBlockTool";
        public const string OpenGridTool = "OpenGridTool";
        public const string OpenSpanTool = "OpenSpanTool";
        public const string UndoToolParameter = "UndoToolParameter";
        public const string RedoToolParameter = "RedoToolParameter";

        private bool m_SuppressCrosswalks = false;
        private bool m_SuppressTrafficLights = false;

        public int m_DefaultSidesIndex = ShapeToolSystem.ShapeDefinitions.Length - 1;
        private int m_DefaultShapeDimension = 96;
        private bool m_UseCtrlWheelForShapeDimensionAdjustment = false;

        private int m_DefaultHelixDiameter = 96;
        private float m_DefaultTurns = 3f;
        private float m_DefaultClearance = 9f;
        private int m_DefaultDirectionIndex = 0;
        private bool m_UseCtrlWheelForHelixTurnAdjustment = false;

        private int m_DefaultSoftBlockWidth = 96;
        private int m_DefaultSoftBlockLength = 192;
        private bool m_DefaultSoftBlockLengthLock = false;
        private float m_DefaultSoftBlockBorderRadius = 5.0f;
        private bool m_DefaultSoftBlockStraightCorners = false;
        private bool m_UseCtrlWheelForSoftBlockBorderRadius = false;

        private int m_DefaultBlockWidthU = 6;
        private int m_DefaultBlockLengthU = 6;
        private int m_DefaultColumns = 2;
        private int m_DefaultRows = 2;

        private bool m_DefaultSpanAutoAdjust = false;
        private float m_DefaultSpanMaximumSlope = 20f;
        private int m_DefaultSpanRampLength = 50;
        private bool m_DefaultSpanLengthLock = false;
        private int m_DefaultSpanSpanLength = 48;
        private float m_DefaultSpanElevation = 10f;
        private int m_DefaultSpanFillMode = (int)SpanFillMode.None;
        private bool m_UseCtrlWheelForSpanLengthAdjustment = false;

        public event Action<int, int> OnToolParametersChanged;
        public event Action OnSuppressCrosswalkChanged;
        public event Action OnSuppressTrafficLightsChanged;
        public ToolBoxSettings(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        // -------------------------
        // General
        // -------------------------
        [SettingsUISection(TAB_GENERAL, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.F2, FocusLastNumericField)]
        public ProxyBinding FocusLastNumericFieldKey { get; set; }

        [SettingsUISection(TAB_GENERAL, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.Z, UndoToolParameter, ctrl: true)]
        public ProxyBinding UndoToolParameterKey { get; set; }

        [SettingsUISection(TAB_GENERAL, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.Y, RedoToolParameter, ctrl: true)]
        public ProxyBinding RedoToolParameterKey { get; set; }

        [SettingsUISection(TAB_GENERAL, GROUP_CONTROLS)]
        public bool SuppressCrosswalks
        {
            get => m_SuppressCrosswalks;
            set
            {
                if (m_SuppressCrosswalks == value) return;

                m_SuppressCrosswalks = value;
                OnSuppressCrosswalkChanged?.Invoke();
            }
        }

        // -------------------------
        // Shape
        // -------------------------
        [SettingsUISection(TAB_ROUNDABOUT, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.P, OpenShapeTool, ctrl: true)]
        public ProxyBinding OpenShapeToolKey { get; set; }

        [SettingsUISection(TAB_ROUNDABOUT, GROUP_DEFAULTS)]
        [SettingsUIDropdown(typeof(ToolBoxSettings), nameof(GetShapeDropdownItems))]
        public int DefaultShapeIndex
        {
            get => ClampShapeIndex(m_DefaultSidesIndex);
            set
            {
                int clamped = ClampShapeIndex(value);
                if (m_DefaultSidesIndex == clamped) return;

                m_DefaultSidesIndex = clamped;
                OnToolParametersChanged?.Invoke(1, 0);
            }
        }

        public static int ClampShapeIndex(int index)
        {
            return Math.Clamp(index, 0, Systems.ShapeToolSystem.ShapeDefinitions.Length - 1);
        }

        public DropdownItem<int>[] GetShapeDropdownItems()
        {
            var defs = Systems.ShapeToolSystem.ShapeDefinitions;
            var items = new DropdownItem<int>[defs.Length];

            for (int i = 0; i < defs.Length; i++)
            {
                items[i] = new DropdownItem<int>
                {
                    value = i,
                    displayName = Game.UI.Localization.LocalizedString.Value(defs[i].Name)
                };
            }

            return items;
        }

        [SettingsUISection(TAB_ROUNDABOUT, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 48, max = 320, step = 2)]
        public int DefaultShapeDimension
        {
            get => m_DefaultShapeDimension;
            set
            {
                int clamped = Math.Clamp(value, 48, 320);
                if (m_DefaultShapeDimension == clamped) return;

                m_DefaultShapeDimension = clamped;
                OnToolParametersChanged?.Invoke(1, 1);
            }
        }

        [SettingsUISection(TAB_ROUNDABOUT, GROUP_CONTROLS)]
        public bool UseCtrlWheelForShapeDimensionAdjustment
        {
            get => m_UseCtrlWheelForShapeDimensionAdjustment;
            set
            {
                if (m_UseCtrlWheelForShapeDimensionAdjustment == value) return;

                m_UseCtrlWheelForShapeDimensionAdjustment = value;
            }
        }

        // -------------------------
        // Helix
        // -------------------------
        [SettingsUISection(TAB_HELIX, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.H, OpenHelixTool, ctrl: true)]
        public ProxyBinding OpenHelixToolKey { get; set; }

        [SettingsUISection(TAB_HELIX, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 48, max = 320, step = 1)]
        public int DefaultHelixDiameter
        {
            get => m_DefaultHelixDiameter;
            set
            {
                int clamped = Math.Clamp(value, 48, 320);
                if (m_DefaultHelixDiameter == clamped) return;

                m_DefaultHelixDiameter = clamped;
                OnToolParametersChanged?.Invoke(2, 0);
            }
        }

        [SettingsUISection(TAB_HELIX, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 1, max = 12, step = 1f)]
        public float DefaultTurns
        {
            get => m_DefaultTurns;
            set
            {
                float clamped = Math.Clamp(value, 1f, 12f);
                if (Math.Abs(m_DefaultTurns - clamped) < 0.0001f) return;

                m_DefaultTurns = clamped;
                OnToolParametersChanged?.Invoke(2, 1);
            }
        }

        [SettingsUISection(TAB_HELIX, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 9, max = 14, step = 1f)]
        public float DefaultClearance
        {
            get => m_DefaultClearance;
            set
            {
                float clamped = Math.Clamp(value, 9f, 14f);
                if (Math.Abs(m_DefaultClearance - clamped) < 0.0001f) return;

                m_DefaultClearance = clamped;
                OnToolParametersChanged?.Invoke(2, 2);
            }
        }

        [SettingsUISection(TAB_HELIX, GROUP_DEFAULTS)]
        [SettingsUIDropdown(typeof(ToolBoxSettings), nameof(GetHelixDirectionDropdownItems))]
        public int DefaultDirection
        {
            get => Math.Clamp(m_DefaultDirectionIndex, 0, 1);
            set
            {
                int clamped = Math.Clamp(value, 0, 1);
                if (m_DefaultDirectionIndex == clamped) return;

                m_DefaultDirectionIndex = clamped;
                OnToolParametersChanged?.Invoke(2, 3);
            }
        }

        public DropdownItem<int>[] GetHelixDirectionDropdownItems()
        {
            return new DropdownItem<int>[]
            {
        new() {
            value = 0,
            displayName = Game.UI.Localization.LocalizedString.Value("Clock-wise")
        },
        new() {
            value = 1,
            displayName = Game.UI.Localization.LocalizedString.Value("Counter-clockwise")
        }
            };
        }

        [SettingsUISection(TAB_HELIX, GROUP_CONTROLS)]
        public bool UseCtrlWheelForHelixTurnAdjustment
        {
            get => m_UseCtrlWheelForHelixTurnAdjustment;
            set
            {
                if (m_UseCtrlWheelForHelixTurnAdjustment == value) return;

                m_UseCtrlWheelForHelixTurnAdjustment = value;
            }
        }

        // -------------------------
        // Soft Block
        // -------------------------
        [SettingsUISection(TAB_SOFTBLOCK, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.B, OpenSoftBlockTool, ctrl: true)]
        public ProxyBinding OpenSoftBlockToolKey { get; set; }

        [SettingsUISection(TAB_SOFTBLOCK, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 48, max = 320, step = 2)]
        public int DefaultSoftBlockWidth
        {
            get => m_DefaultSoftBlockWidth;
            set
            {
                int clamped = Math.Clamp(value, 48, 320);
                if (m_DefaultSoftBlockWidth == clamped) return;

                m_DefaultSoftBlockWidth = clamped;
                OnToolParametersChanged?.Invoke(3, 0);
            }
        }

        [SettingsUISection(TAB_SOFTBLOCK, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 48, max = 320, step = 2)]
        public int DefaultSoftBlockLength
        {
            get => m_DefaultSoftBlockLength;
            set
            {
                int clamped = Math.Clamp(value, 48, 320);
                if (m_DefaultSoftBlockLength == clamped) return;

                m_DefaultSoftBlockLength = clamped;
                OnToolParametersChanged?.Invoke(3, 1);
            }
        }

        [SettingsUISection(TAB_SOFTBLOCK, GROUP_DEFAULTS)]
        public bool DefaultSoftBlockLengthLock
        {
            get => m_DefaultSoftBlockLengthLock;
            set
            {
                if (m_DefaultSoftBlockLengthLock == value) return;

                m_DefaultSoftBlockLengthLock = value;
                OnToolParametersChanged?.Invoke(3, 2);
            }
        }

        [SettingsUISection(TAB_SOFTBLOCK, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 1, max = 10, step = 1f)]
        public float DefaultSoftBlockBorderRadius
        {
            get => m_DefaultSoftBlockBorderRadius;
            set
            {
                float clamped = Math.Clamp(value, 1f, 10f);
                if (m_DefaultSoftBlockBorderRadius == clamped) return;

                m_DefaultSoftBlockBorderRadius = clamped;
                OnToolParametersChanged?.Invoke(3, 3);
            }
        }

        [SettingsUISection(TAB_SOFTBLOCK, GROUP_DEFAULTS)]
        public bool DefaultSoftBlockStraightCorners
        {
            get => m_DefaultSoftBlockStraightCorners;
            set
            {
                if (m_DefaultSoftBlockStraightCorners == value) return;

                m_DefaultSoftBlockStraightCorners = value;
                OnToolParametersChanged?.Invoke(3, 4);
            }
        }

        [SettingsUISection(TAB_SOFTBLOCK, GROUP_CONTROLS)]
        public bool UseCtrlWheelForSoftBlockBorderRadius
        {
            get => m_UseCtrlWheelForSoftBlockBorderRadius;
            set
            {
                if (m_UseCtrlWheelForSoftBlockBorderRadius == value) return;

                m_UseCtrlWheelForSoftBlockBorderRadius = value;
            }
        }

        // -------------------------
        // Grid
        // -------------------------
        [SettingsUISection(TAB_GRID, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.G, OpenGridTool, ctrl: true)]
        public ProxyBinding OpenGridToolKey { get; set; }

        [SettingsUISection(TAB_GRID, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 1, max = 48, step = 1)]
        public int DefaultBlockWidthU
        {
            get => m_DefaultBlockWidthU;
            set
            {
                int clamped = Math.Clamp(value, 1, 48);
                if (m_DefaultBlockWidthU == clamped) return;

                m_DefaultBlockWidthU = clamped;
                OnToolParametersChanged?.Invoke(4, 0);
            }
        }

        [SettingsUISection(TAB_GRID, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 1, max = 48, step = 1)]
        public int DefaultBlockLengthU
        {
            get => m_DefaultBlockLengthU;
            set
            {
                int clamped = Math.Clamp(value, 1, 48);
                if (m_DefaultBlockLengthU == clamped) return;

                m_DefaultBlockLengthU = clamped;
                OnToolParametersChanged?.Invoke(4, 1);
            }
        }

        [SettingsUISection(TAB_GRID, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 1, max = 24, step = 1)]
        public int DefaultColumns
        {
            get => m_DefaultColumns;
            set
            {
                int clamped = Math.Clamp(value, 1, 24);
                if (m_DefaultColumns == clamped) return;

                m_DefaultColumns = clamped;
                OnToolParametersChanged?.Invoke(4, 2);
            }
        }

        [SettingsUISection(TAB_GRID, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 1, max = 24, step = 1)]
        public int DefaultRows
        {
            get => m_DefaultRows;
            set
            {
                int clamped = Math.Clamp(value, 1, 24);
                if (m_DefaultRows == clamped) return;

                m_DefaultRows = clamped;
                OnToolParametersChanged?.Invoke(4, 3);
            }
        }

        [SettingsUISection(TAB_GRID, GROUP_CONTROLS)]
        public bool SuppressTrafficLights
        {
            get => m_SuppressTrafficLights;
            set
            {
                if (m_SuppressTrafficLights == value) return;

                m_SuppressTrafficLights = value;
                OnSuppressTrafficLightsChanged?.Invoke();
            }
        }

        // -------------------------
        // Span
        // -------------------------
        [SettingsUISection(TAB_SPAN, GROUP_KEYBINDS)]
        [SettingsUIKeyboardBinding(BindingKeyboard.Q, OpenSpanTool, ctrl: true)]
        public ProxyBinding OpenSpanToolKey { get; set; }

        [SettingsUISection(TAB_SPAN, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 5, max = 20, step = 1f)]
        public float DefaultSpanMaximumSlope
        {
            get => m_DefaultSpanMaximumSlope;
            set
            {
                float clamped = Math.Clamp(value, 5f, 20f);
                if (m_DefaultSpanMaximumSlope == clamped) return;

                m_DefaultSpanMaximumSlope = clamped;
                OnToolParametersChanged?.Invoke(5, 0);
            }
        }

        [SettingsUISection(TAB_SPAN, GROUP_DEFAULTS)]
        public bool DefaultSpanAutoAdjust
        {
            get => m_DefaultSpanAutoAdjust;
            set
            {
                if (m_DefaultSpanAutoAdjust == value) return;

                m_DefaultSpanAutoAdjust = value;
                OnToolParametersChanged?.Invoke(5, 1);
            }
        }

        [SettingsUISection(TAB_SPAN, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 8, max = 320, step = 2)]
        public int DefaultSpanRampLength
        {
            get => m_DefaultSpanRampLength;
            set
            {
                int clamped = Math.Clamp(value, 8, 320);
                if (Math.Abs(m_DefaultSpanRampLength - clamped) < 0.0001f) return;

                m_DefaultSpanRampLength = clamped;
                OnToolParametersChanged?.Invoke(5, 2);
            }
        }

        [SettingsUISection(TAB_SPAN, GROUP_DEFAULTS)]
        public bool DefaultSpanLengthLock
        {
            get => m_DefaultSpanLengthLock;
            set
            {
                if (m_DefaultSpanLengthLock == value) return;

                m_DefaultSpanLengthLock = value;
                OnToolParametersChanged?.Invoke(5, 3);
            }
        }

        [SettingsUISection(TAB_SPAN, GROUP_DEFAULTS)]
        [SettingsUISlider(min = 8, max = 320, step = 2)]
        public int DefaultSpanSpanLength
        {
            get => m_DefaultSpanSpanLength;
            set
            {
                int clamped = Math.Clamp(value, 8, 320);
                if (Math.Abs(m_DefaultSpanSpanLength - clamped) < 0.0001f) return;

                m_DefaultSpanSpanLength = clamped;
                OnToolParametersChanged?.Invoke(5, 4);
            }
        }

        [SettingsUISection(TAB_SPAN, GROUP_DEFAULTS)]
        [SettingsUISlider(min = -50f, max = 50f, step = 5f)]
        public float DefaultSpanElevation
        {
            get => m_DefaultSpanElevation;
            set
            {
                float clamped = Math.Clamp(value, -50f, 50f);

                if (clamped > -5f && clamped < 5f)
                {
                    if (clamped > m_DefaultSpanElevation)
                        clamped = 5f;
                    else if (clamped < m_DefaultSpanElevation)
                        clamped = -5f;
                    else
                        clamped = m_DefaultSpanElevation >= 0f ? 5f : -5f;
                }

                if (Math.Abs(m_DefaultSpanElevation - clamped) < 0.0001f) return;

                m_DefaultSpanElevation = clamped;
                OnToolParametersChanged?.Invoke(5, 5);
            }
        }

        [SettingsUISection(TAB_SPAN, GROUP_DEFAULTS)]
        [SettingsUIDropdown(typeof(ToolBoxSettings), nameof(GetSpanFillModeDropdownItems))]
        public int DefaultSpanFillMode
        {
            get => Math.Clamp(m_DefaultSpanFillMode, (int)SpanFillMode.None, (int)SpanFillMode.GroundFill);
            set
            {
                int clamped = Math.Clamp(value, (int)SpanFillMode.None, (int)SpanFillMode.GroundFill);
                if (m_DefaultSpanFillMode == clamped) return;

                m_DefaultSpanFillMode = clamped;
                OnToolParametersChanged?.Invoke(5, 6);
            }
        }

        public DropdownItem<int>[] GetSpanFillModeDropdownItems()
        {
            return new DropdownItem<int>[]
            {
                new() {
                    value = (int)SpanFillMode.None,
                    displayName = Game.UI.Localization.LocalizedString.Value("None")
                },
                new() {
                    value = (int)SpanFillMode.Quay,
                    displayName = Game.UI.Localization.LocalizedString.Value("Quay")
                },
                new() {
                    value = (int)SpanFillMode.GroundFill,
                    displayName = Game.UI.Localization.LocalizedString.Value("Ground Fill")
                }
            };
        }

        [SettingsUISection(TAB_SPAN, GROUP_CONTROLS)]
        public bool UseCtrlWheelForSpanLengthAdjustment
        {
            get => m_UseCtrlWheelForSpanLengthAdjustment;
            set
            {
                if (m_UseCtrlWheelForSpanLengthAdjustment == value) return;

                m_UseCtrlWheelForSpanLengthAdjustment = value;
            }
        }


        public override void SetDefaults()
        {
            m_SuppressCrosswalks = false;
            m_SuppressTrafficLights = false;

            m_DefaultSidesIndex = Systems.ShapeToolSystem.ShapeDefinitions.Length - 1;
            m_DefaultShapeDimension = 96;
            m_UseCtrlWheelForShapeDimensionAdjustment = false;

            m_DefaultHelixDiameter = 96;
            m_DefaultTurns = 3f;
            m_DefaultClearance = 9f;
            m_DefaultDirectionIndex = 0;
            m_UseCtrlWheelForHelixTurnAdjustment = false;

            m_DefaultSoftBlockWidth = 96;
            m_DefaultSoftBlockLength = 192;
            m_DefaultSoftBlockLengthLock = false;
            m_DefaultSoftBlockBorderRadius = 5.0f;
            m_DefaultSoftBlockStraightCorners = false;
            m_UseCtrlWheelForSoftBlockBorderRadius = false;

            m_DefaultBlockWidthU = 6;
            m_DefaultBlockLengthU = 6;
            m_DefaultColumns = 2;
            m_DefaultRows = 2;

            m_DefaultSpanAutoAdjust = false;
            m_DefaultSpanMaximumSlope = 20f;
            m_DefaultSpanRampLength = 50;
            m_DefaultSpanLengthLock = false;
            m_DefaultSpanSpanLength = 48;
            m_DefaultSpanElevation = 10f;
            m_DefaultSpanFillMode = (int)SpanFillMode.None;
            m_UseCtrlWheelForSpanLengthAdjustment = false;
        }
    }
}