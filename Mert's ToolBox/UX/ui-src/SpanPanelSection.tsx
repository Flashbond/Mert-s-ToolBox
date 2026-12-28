import React, { useEffect, useState } from "react";
import { trigger, call, bindValue, useValue } from "cs2/api";
import alternatingIcon from "./icons/Alternating.svg";
import crossWalkIcon from "./icons/CrossWalk.svg";
import { formatMeters, formatUnits } from "./utils/Formatters";
import { VanillaResolver } from "./utils/VanilliaResolver";
import { parseActiveTool } from "./utils/ActiveTool";
import { MertListBox } from "./utils/MertListBox";

const ModId = "MertsToolBox";

// --- GLOBAL BINDINGS (C# TO UI) ---
const activeToolMode$ = bindValue<string>(ModId, "ActiveTool", "None|None");
const toolBoxVisible$ = bindValue<boolean>(ModId, "IsToolBoxAllowed", false);

// --- PARALLEL BINDINGS  ---
const parallelActive$ = bindValue<boolean>(ModId, "ParallelActive", false);
const parallelCount$ = bindValue<number>(ModId, "ParallelCount", 0);
const parallelOffsetUnits$ = bindValue<number>(ModId, "ParallelOffsetUnits", 0);
const parallelSwitchSide$ = bindValue<boolean>(ModId, "ParallelSwitchSide", false);

const ramp1Length$ = bindValue<number>(ModId, "QuickSpanRamp1Length");
const ramp2Length$ = bindValue<number>(ModId, "QuickSpanRamp2Length");
const spanLength$ = bindValue<number>(ModId, "QuickSpanSpanLength");
const spanElevation$ = bindValue<number>(ModId, "QuickSpanSpanElevation");
const rampLengthStepValue$ = bindValue<number>(ModId, "QuickSpanRampLengthStepValue");

const spanLengthStepValue$ = bindValue<number>(ModId, "QuickSpanSpanLengthStepValue");
const lengthStepArray$ = bindValue<number[]>(ModId, "QuickSpanLengthStepArray");
const heightStepValue$ = bindValue<number>(ModId, "QuickSpanHeightStepValue");
const heightStepArray$ = bindValue<number[]>(ModId, "QuickSpanHeightStepArray");

const spanAlternating$ = bindValue<boolean>("MertsToolBox", "SpanAlternating");
const isOneWaySupported$ = bindValue<boolean>(ModId, "QuickSpanIsOneWaySupported", false);
const suppressCrosswalks$ = bindValue<boolean>(ModId, "SuppressCrosswalks", false);

const elevationValue$ = bindValue<number>("MertsToolBox", "ElevationValue");
const elevationStepValue$ = bindValue<number>("MertsToolBox", "ElevationStepValue");
const elevationStepArray$ = bindValue<number[]>("MertsToolBox", "ElevationStepArray");

const isSnapGeometryActive$ = bindValue<boolean>("MertsToolBox", "IsSnapGeometryActive");

const presetList$ = bindValue<string>(ModId, "PresetList", "");

// --- REUSABLE VALUE ROW ---
type ValueRowProps = {
    title: string;
    value: number;
    downTrigger: string;
    upTrigger: string;
    stepValue: number;
    stepValues: number[];
    stepTrigger: string;
};

const ValueRow = (props: ValueRowProps) => (
    <VanillaResolver.instance.Section title={props.title}>
        <VanillaResolver.instance.ToolButton
            src="Media/Glyphs/ThickStrokeArrowDown.svg"
            focusKey={VanillaResolver.instance.FOCUS_DISABLED}
            onSelect={() => trigger(ModId, props.downTrigger)}
        />

        <div className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}>
            {formatMeters(props.value)}
        </div>

        <VanillaResolver.instance.ToolButton
            src="Media/Glyphs/ThickStrokeArrowUp.svg"
            focusKey={VanillaResolver.instance.FOCUS_DISABLED}
            onSelect={() => trigger(ModId, props.upTrigger)}
        />

        <VanillaResolver.instance.StepToolButton
            focusKey={VanillaResolver.instance.FOCUS_DISABLED}
            selectedValue={props.stepValue}
            values={props.stepValues}
            tooltip={`${props.stepValue}`}
            onSelect={(val) => trigger(ModId, props.stepTrigger, val)}
        />
    </VanillaResolver.instance.Section>
);

// --- COMPONENT DEFINITION ---
export const SpanPanelSection = () => {

    // --- VISIBILITY & LIFECYCLE ---
    const activeTool = parseActiveTool(useValue(activeToolMode$) as string);
    const isToolBoxAllowed = useValue(toolBoxVisible$) as boolean;
    const rawShow: boolean = isToolBoxAllowed && activeTool.id === "QuickSpan";

    const [delayedShow, setDelayedShow] = useState(false);
    const [presetPanelOpen, setPresetPanelOpen] = useState(false);

    useEffect(() => {
        let timeoutId: ReturnType<typeof setTimeout> | undefined;

        if (rawShow) {
            setDelayedShow(true);
        } else {
            timeoutId = setTimeout(() => {
                setDelayedShow(false);
                setPresetPanelOpen(false);
            }, 150);
        }

        return () => {
            if (timeoutId) clearTimeout(timeoutId);
        };
    }, [rawShow]);
    // --- SpanPanelSection()  useValue ---
    const parallelActive = useValue(parallelActive$) as boolean;
    const parallelCount = useValue(parallelCount$) as number;
    const parallelOffsetUnits = useValue(parallelOffsetUnits$) as number;
    const parallelSwitchSide = useValue(parallelSwitchSide$) as boolean;

    // --- DATA BINDING EVALUATION ---
    const ramp1Length = useValue(ramp1Length$) as number;
    const ramp2Length = useValue(ramp2Length$) as number;
    const spanLength = useValue(spanLength$) as number;
    const spanElevation = useValue(spanElevation$) as number;
    const rampLengthStepValue = useValue(rampLengthStepValue$) as number;

    const spanLengthStepValue = useValue(spanLengthStepValue$) as number;
    const lengthStepValues = useValue(lengthStepArray$) as number[];
    const heightStepValue = useValue(heightStepValue$) as number;
    const heightStepValues = useValue(heightStepArray$) as number[];

    const isAlternating = useValue(spanAlternating$) as boolean;
    const isOneWaySupported = useValue(isOneWaySupported$) as boolean;
    const suppressCrosswalks = useValue(suppressCrosswalks$) as boolean;

    const elevationValue = useValue(elevationValue$) as number;
    const elevationStepValue = useValue(elevationStepValue$) as number;
    const elevationStepValues = useValue(elevationStepArray$) as number[];

    const isSnapGeometryActive = useValue(isSnapGeometryActive$) as boolean;

    const presetListRaw = useValue(presetList$) as string;

    type PresetListItem = {
        label: string;
        value: string;
    };

    const presetList: PresetListItem[] = (presetListRaw || "")
        .split(";")
        .map((item) => item.trim())
        .filter((item) => item.length > 0)
        .map((item) => {
            const [label, value] = item.split("|");

            return {
                label: label?.trim() ?? item,
                value: value?.trim() ?? label?.trim() ?? item,
            };
        });

    // --- RENDER ---
    if (!delayedShow) return null;

    const rampLengthStep = { stepValue: rampLengthStepValue, stepValues: lengthStepValues, stepTrigger: "QuickSpanRampLengthStep" };
    const spanLengthStep = { stepValue: spanLengthStepValue, stepValues: lengthStepValues, stepTrigger: "QuickSpanSpanLengthStep" };
    const heightStep = { stepValue: heightStepValue, stepValues: heightStepValues, stepTrigger: "QuickSpanHeightStep" };

    return (
        <div
            className={`span-panel-container`}
            onMouseDown={(e) => { e.stopPropagation(); }}
            onContextMenu={(e) => { e.stopPropagation(); }}
            style={{ display: "flex", flexDirection: "column" }}
        >
            <div className={'panel-header'} style={{
                fontSize: "1.1em",
                fontWeight: 600,
                padding: "2rem 10rem"
            }}>{activeTool.name}</div>

            {/* PARALLEL ROW (Aktif toggle + offset step + switch side) */}
            <VanillaResolver.instance.Section title="Parallel Mode">
                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Net Tool/ParallelMinus.svg"
                    disabled={!parallelActive}
                    tooltip="Decrease Parallel Offset (1U)"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "SetParallelOffsetStep", -1)}
                />

                <div className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}>
                    {formatUnits(parallelOffsetUnits)}
                </div>

                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Net Tool/ParallelPlus.svg"
                    disabled={!parallelActive}
                    tooltip="Increase Parallel Offset (+1U)"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "SetParallelOffsetStep", 1)}
                />

                <VanillaResolver.instance.ToolButton
                    src="Media/Game/Icons/ParallelFlipSide.svg"
                    selected={parallelSwitchSide}
                    disabled={!parallelActive}
                    tooltip={parallelSwitchSide ? "Switch Side: ON" : "Switch Side: OFF"}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "ToggleParallelSwitchSide")}
                />

                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Net Tool/Parallel.svg"
                    selected={parallelActive}
                    tooltip={parallelActive ? `Parallel ON (x${parallelCount})` : "Parallel OFF"}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "ToggleParallelMode")}
                />
            </VanillaResolver.instance.Section>

            <VanillaResolver.instance.Section title="Pattern">
                <VanillaResolver.instance.ToolButton
                    src={alternatingIcon}
                    selected={isAlternating}
                    disabled={!isOneWaySupported}
                    tooltip={
                        !isOneWaySupported
                            ? "REQUIRES ONE-WAY PARALLEL ROADS"
                            : (isAlternating ? "Parallel road directions alternate" : "Parallel roads head the same direction")
                    }
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "SpanToggleAlternating")}
                />
            </VanillaResolver.instance.Section>

            <ValueRow
                title="Ramp 1 Length"
                value={ramp1Length}
                downTrigger="QuickSpanRamp1Down"
                upTrigger="QuickSpanRamp1Up"
                {...rampLengthStep}
            />

            <ValueRow
                title="Ramp 2 Length"
                value={ramp2Length}
                downTrigger="QuickSpanRamp2Down"
                upTrigger="QuickSpanRamp2Up"
                {...rampLengthStep}
            />

            <ValueRow
                title="Span Length"
                value={spanLength}
                downTrigger="QuickSpanSpanLengthDown"
                upTrigger="QuickSpanSpanLengthUp"
                {...spanLengthStep}
            />

            <ValueRow
                title="Span Elevation"
                value={spanElevation}
                downTrigger="QuickSpanSpanElevationDown"
                upTrigger="QuickSpanSpanElevationUp"
                {...heightStep}
            />

            <VanillaResolver.instance.Section title="Remove Crosswalks">
                <VanillaResolver.instance.ToolButton
                    src={crossWalkIcon}
                    selected={suppressCrosswalks}
                    tooltip={suppressCrosswalks ? "Crosswalks are removed" : "Crosswalks are allowed"}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "ToggleSuppressCrosswalks")}
                />
            </VanillaResolver.instance.Section>

            {/* ELEVATION ROW */}
            <VanillaResolver.instance.Section title="Elevation">
                <VanillaResolver.instance.ToolButton
                    src="Media/Glyphs/ThickStrokeArrowDown.svg"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ElevationDown")}
                />

                <div className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}>
                    {formatMeters(elevationValue)}
                </div>

                <VanillaResolver.instance.ToolButton
                    src="Media/Glyphs/ThickStrokeArrowUp.svg"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ElevationUp")}
                />

                <VanillaResolver.instance.StepToolButton
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    tooltip={`${elevationStepValue}`}
                    values={elevationStepValues}
                    selectedValue={elevationStepValue}
                    onSelect={(val) => {
                        trigger("MertsToolBox", "ElevationStep", val);
                    }}
                />
            </VanillaResolver.instance.Section>

            {/* SNAP ROW */}
            <VanillaResolver.instance.Section title="Snap">
                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Snap Options/ExistingGeometry.svg"
                    selected={isSnapGeometryActive}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ToggleSnap")}
                    tooltip={`Snap to existing geometry`}
                />
            </VanillaResolver.instance.Section>

            <MertListBox
                items={presetList.map(p => p.label)}
                isOpen={presetPanelOpen}
                onToggleOpen={() => {
                    setPresetPanelOpen(!presetPanelOpen);
                    if (!presetPanelOpen) trigger(ModId, "RefreshPresetList");
                }}
                onSave={async () => {
                    const success = await call<boolean>(ModId, "SavePreset", activeTool.id);
                    if (success) {
                        trigger(ModId, "RefreshPresetList");
                    }
                    return success;
                }}
                onSelect={(presetLabel) => {
                    const preset = presetList.find(p => p.label === presetLabel);
                    if (!preset) return;

                    trigger(ModId, "LoadPreset", preset.value);
                    setPresetPanelOpen(false);
                }}
                onDelete={(presetLabel) => {
                    const preset = presetList.find(p => p.label === presetLabel);
                    if (!preset) return;

                    trigger(ModId, "DeletePreset", preset.value);
                }}
            />
        </div>
    );
};
