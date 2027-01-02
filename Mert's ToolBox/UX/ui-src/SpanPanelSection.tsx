import React, { useEffect, useState } from "react";
import { trigger, call, bindValue, useValue } from "cs2/api";
import autoIcon from "./icons/Auto.svg";
import linkLockIcon from "./icons/Lock.svg";
import alternatingIcon from "./icons/Alternating.svg";
import crossWalkIcon from "./icons/CrossWalk.svg";
import { formatUnits } from "./utils/Formatters";
import { VanillaResolver } from "./utils/VanilliaResolver";
import { parseActiveTool } from "./utils/ActiveTool";
import { MertListBox } from "./utils/MertListBox";
import { ValueRow } from "./utils/ValueRow";

const ModId = "MertsToolBox";

// --- GLOBAL BINDINGS (C# TO UI) ---
const activeToolMode$ = bindValue<string>(ModId, "ActiveTool", "None|None");
const toolBoxVisible$ = bindValue<boolean>(ModId, "IsToolBoxAllowed", false);

// --- PARALLEL BINDINGS  ---
const parallelActive$ = bindValue<boolean>(ModId, "ParallelActive", false);
const parallelCount$ = bindValue<number>(ModId, "ParallelCount", 0);
const parallelOffsetUnits$ = bindValue<number>(ModId, "ParallelOffsetUnits", 0);
const parallelSwitchSide$ = bindValue<boolean>(ModId, "ParallelSwitchSide", false);

const quickSpanAutoAdjust$ = bindValue<boolean>(ModId, "QuickSpanAutoAdjust", false);
const autoMaxSlope$ = bindValue<number>(ModId, "AutoMaxSlopePercent", 20);
const ramp1Length$ = bindValue<number>(ModId, "QuickSpanRamp1Length", 50);
const ramp2Length$ = bindValue<number>(ModId, "QuickSpanRamp2Length", 50);
const ramp2Locked$ = bindValue<boolean>(ModId, "QuickSpanRamp2Locked", false);
const rampLengthStepValue$ = bindValue<number>(ModId, "QuickSpanRampLengthStepValue", 8);

const spanLength$ = bindValue<number>(ModId, "QuickSpanSpanLength", 48);
const spanLengthStepValue$ = bindValue<number>(ModId, "QuickSpanSpanLengthStepValue", 8);
const lengthStepArray$ = bindValue<number[]>(ModId, "QuickSpanLengthStepArray", []);

const spanElevation$ = bindValue<number>(ModId, "QuickSpanSpanElevation", 10);
const heightStepValue$ = bindValue<number>(ModId, "QuickSpanHeightStepValue", 2.5);
const heightStepArray$ = bindValue<number[]>(ModId, "QuickSpanHeightStepArray", []);

const spanAlternating$ = bindValue<boolean>(ModId, "SpanAlternating", false);
const isOneWaySupported$ = bindValue<boolean>(ModId, "QuickSpanIsOneWaySupported", false);
const suppressCrosswalks$ = bindValue<boolean>(ModId, "SuppressCrosswalks", false);

const elevationValue$ = bindValue<number>(ModId, "ElevationValue", 0);
const elevationStepValue$ = bindValue<number>(ModId, "ElevationStepValue", 10);
const elevationStepArray$ = bindValue<number[]>(ModId, "ElevationStepArray", []);

const isSnapGeometryActive$ = bindValue<boolean>(ModId, "IsSnapGeometryActive", false);
const isPerpSnapActive$ = bindValue<boolean>(ModId, "IsPerpendicularSnapActive", false);

const presetList$ = bindValue<string>(ModId, "PresetList", "");

// Sira C# tarafindaki SpanFillMode enum'u ile ayni olmali.
const fillModeNames = ["No Fill", "Quay", "Ground Fill"];
const fillMode$ = bindValue<number>(ModId, "QuickSpanFillMode", 0);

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

    // --- SpanPanelSection() useValue ---
    const parallelActive = useValue(parallelActive$) as boolean;
    const parallelCount = useValue(parallelCount$) as number;
    const parallelOffsetUnits = useValue(parallelOffsetUnits$) as number;
    const parallelSwitchSide = useValue(parallelSwitchSide$) as boolean;

    // --- DATA BINDING EVALUATION ---
    const autoAdjustActive = useValue(quickSpanAutoAdjust$) as boolean;
    const autoMaxSlope = useValue(autoMaxSlope$) as number;
    const ramp1Length = useValue(ramp1Length$) as number;
    const ramp2Length = useValue(ramp2Length$) as number;
    const ramp2Locked = useValue(ramp2Locked$) as boolean;
    const rampLengthStepValue = useValue(rampLengthStepValue$) as number;

    const spanLength = useValue(spanLength$) as number;
    const spanLengthStepValue = useValue(spanLengthStepValue$) as number;
    const lengthStepValues = useValue(lengthStepArray$) as number[];
    const heightStepValue = useValue(heightStepValue$) as number;
    const heightStepValues = useValue(heightStepArray$) as number[];
    const spanElevation = useValue(spanElevation$) as number;

    const fillMode = useValue(fillMode$) as number;
    const isAlternating = useValue(spanAlternating$) as boolean;
    const isOneWaySupported = useValue(isOneWaySupported$) as boolean;
    const suppressCrosswalks = useValue(suppressCrosswalks$) as boolean;

    const elevationValue = useValue(elevationValue$) as number;
    const elevationStepValue = useValue(elevationStepValue$) as number;
    const elevationStepValues = useValue(elevationStepArray$) as number[];

    const isSnapGeometryActive = useValue(isSnapGeometryActive$) as boolean;
    const isPerpSnapActive = useValue(isPerpSnapActive$) as boolean;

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

    const effectiveRamp2Value = ramp2Locked ? ramp1Length : ramp2Length;

    return (
        <div
            className="span-panel-container"
            onMouseDown={(e) => { e.stopPropagation(); }}
            onContextMenu={(e) => { e.stopPropagation(); }}
            style={{ display: "flex", flexDirection: "column" }}
        >
            <div className="panel-header" style={{
                fontSize: "1.1em",
                fontWeight: 600,
                padding: "2rem 10rem"
            }}>{activeTool.name}</div>

            {/* PARALLEL ROW */}
            <VanillaResolver.instance.Section title="Parallel Mode">
                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Net Tool/ParallelMinus.svg"
                    disabled={!parallelActive || parallelOffsetUnits <= 0.25}
                    tooltip="Decrease parallel offset"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "SetParallelOffsetStep", -1)}
                />

                <div className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}>
                    {formatUnits(parallelOffsetUnits)}
                </div>

                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Net Tool/ParallelPlus.svg"
                    disabled={!parallelActive || parallelOffsetUnits >= 12}
                    tooltip="Increase parallel offset"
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
                    onSelect={() => trigger(ModId, "SpanToggleAlternating")}
                />
            </VanillaResolver.instance.Section>

            <ValueRow
                title="Auto Adjust (Max. Slope)"
                value={autoMaxSlope}
                downTrigger="AutoMaxSlopeDec"
                upTrigger="AutoMaxSlopeInc"
                setTrigger="SetQuickSpanMaxSlope"
                formatMode="percent"
                disabled={!autoAdjustActive}
                stepSlot={
                    <VanillaResolver.instance.ToolButton
                        src={autoIcon}
                        selected={autoAdjustActive}
                        tooltip={autoAdjustActive ? "Auto Adjust Slope: ON" : "Auto Adjust Slope: OFF"}
                        focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                        onSelect={() => trigger(ModId, "QuickSpanToggleAutoAdjust")}
                    />
                }
            />

            <ValueRow
                title="Ramp 1 Length"
                value={ramp1Length}
                downTrigger="QuickSpanRamp1Down"
                upTrigger="QuickSpanRamp1Up"
                setTrigger="SetQuickSpanRamp1Length"
                stepValue={rampLengthStepValue}
                stepValues={lengthStepValues}
                stepTrigger="QuickSpanRampLengthStep"
                formatMode="meters"
            />

            <ValueRow
                title="Ramp 2 Length"
                value={effectiveRamp2Value}
                downTrigger="QuickSpanRamp2Down"
                upTrigger="QuickSpanRamp2Up"
                setTrigger="SetQuickSpanRamp2Length"
                stepValue={rampLengthStepValue}
                stepValues={lengthStepValues}
                stepTrigger="QuickSpanRampLengthStep"
                formatMode="meters"
                disabled={ramp2Locked}
                stepSlot={
                    <VanillaResolver.instance.ToolButton
                        src={linkLockIcon}
                        selected={ramp2Locked}
                        focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                        onSelect={() => trigger(ModId, "QuickSpanToggleRamp2Lock")}
                        tooltip={ramp2Locked ? "Locked to Ramp 1 value" : "Locks to Ramp 1 value"}
                    />
                }
            />

            <ValueRow
                title="Span Length"
                value={spanLength}
                downTrigger="QuickSpanSpanLengthDown"
                upTrigger="QuickSpanSpanLengthUp"
                setTrigger="SetQuickSpanSpanLength"
                stepValue={spanLengthStepValue}
                stepValues={lengthStepValues}
                stepTrigger="QuickSpanSpanLengthStep"
                formatMode="meters"
            />

            <ValueRow
                title="Span Elevation"
                value={spanElevation}
                downTrigger="QuickSpanSpanElevationDown"
                upTrigger="QuickSpanSpanElevationUp"
                setTrigger="SetQuickSpanSpanElevation"
                stepValue={heightStepValue}
                stepValues={heightStepValues}
                stepTrigger="QuickSpanHeightStep"
                formatMode="meters"
            />

            {/* FILL ROW */}
            <VanillaResolver.instance.Section title="Fill">
                <VanillaResolver.instance.ToolButton
                    src="Media/Glyphs/ThickStrokeArrowDown.svg"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    disabled={fillMode === 0}
                    onSelect={() => trigger(ModId, "QuickSpanFillModeDown")}
                />

                <div className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]} style={{ width: "99rem" }}>
                    {fillModeNames[fillMode] ?? fillModeNames[0]}
                </div>

                <VanillaResolver.instance.ToolButton
                    src="Media/Glyphs/ThickStrokeArrowUp.svg"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    disabled={fillMode === fillModeNames.length - 1}
                    onSelect={() => trigger(ModId, "QuickSpanFillModeUp")}
                />
            </VanillaResolver.instance.Section>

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
            <ValueRow
                title="Elevation"
                value={elevationValue}
                downTrigger="ElevationDown"
                upTrigger="ElevationUp"
                setTrigger="SetElevation"
                stepValue={elevationStepValue}
                stepValues={elevationStepValues}
                stepTrigger="ElevationStep"
                formatMode="meters"
            />

            {/* SNAP ROW */}
            <VanillaResolver.instance.Section title="Snap">
                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Snap Options/StraightDirection.svg"
                    selected={isPerpSnapActive}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "TogglePerpendicularSnap")}
                    tooltip="Snap 90° perpendicular passing road"
                />

                <VanillaResolver.instance.ToolButton
                    src="Media/Tools/Snap Options/ExistingGeometry.svg"
                    selected={isSnapGeometryActive}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger(ModId, "ToggleSnap")}
                    tooltip="Snap to existing geometry"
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