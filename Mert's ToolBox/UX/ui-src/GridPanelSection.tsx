import React, { useEffect, useState } from "react";
import { trigger, call, bindValue, useValue } from "cs2/api";
import crossWalkIcon from "./icons/CrossWalk.svg";
import alternatingIcon from "./icons/Alternating.svg";
import orientationIcon from "./icons/Orientation.svg";
import trafficLightIcon from "./icons/TrafficLight.svg";
import flattenIcon from "./icons/Flatten.svg";
import { VanillaResolver } from "./utils/VanilliaResolver";
import { parseActiveTool } from "./utils/ActiveTool";
import { MertListBox } from './utils/MertListBox';
import { ValueRow } from "./utils/ValueRow";

// --- GLOBAL BINDINGS (C# TO UI) ---
const activeToolMode$ = bindValue<string>("MertsToolBox", "ActiveTool", "None|None");
const toolBoxVisible$ = bindValue<boolean>("MertsToolBox", "IsToolBoxAllowed", false);

const gridBlockWidth$ = bindValue<number>("MertsToolBox", "GridBlockWidth", 12);
const gridBlockLength$ = bindValue<number>("MertsToolBox", "GridBlockLength", 12);
const gridColumns$ = bindValue<number>("MertsToolBox", "GridColumns", 2);
const gridRows$ = bindValue<number>("MertsToolBox", "GridRows", 2);

const gridIsOneWaySupported$ = bindValue<boolean>("MertsToolBox", "GridIsOneWaySupported", false);
const gridAlternating$ = bindValue<boolean>("MertsToolBox", "GridAlternating", false);
const gridOrientationLeftBottom$ = bindValue<boolean>("MertsToolBox", "GridOrientationLeftBottom", false);

const suppressCrosswalks$ = bindValue<boolean>("MertsToolBox", "SuppressCrosswalks", false);
const suppressTrafficLights$ = bindValue<boolean>("MertsToolBox", "SuppressTrafficLights", false);
const elevationValue$ = bindValue<number>("MertsToolBox", "ElevationValue", 0);
const elevationStepValue$ = bindValue<number>("MertsToolBox", "ElevationStepValue", 10);
const elevationStepArray$ = bindValue<number[]>("MertsToolBox", "ElevationStepArray", []);

const isSnapGeometryActive$ = bindValue<boolean>("MertsToolBox", "IsSnapGeometryActive", false);
const isFlattenActive$ = bindValue<boolean>("MertsToolBox", "IsFlattenActive", false);

const presetList$ = bindValue<string>("MertsToolBox", "PresetList", "");

// --- COMPONENT DEFINITION ---
export const GridPanelSection = () => {

    // --- VISIBILITY & LIFECYCLE ---
    const activeToolRaw = useValue(activeToolMode$) as string;
    const activeTool = parseActiveTool(activeToolRaw);

    const isToolBoxAllowed = useValue(toolBoxVisible$) as boolean;
    const rawShow: boolean = isToolBoxAllowed && activeTool.id === "Grid";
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

    // --- DATA BINDING EVALUATION ---
    const blockWidth = useValue(gridBlockWidth$) as number;
    const blockLength = useValue(gridBlockLength$) as number;
    const columns = useValue(gridColumns$) as number;
    const rows = useValue(gridRows$) as number;

    const isAlternating = useValue(gridAlternating$) as boolean;
    const isOrientationLeftBottom = useValue(gridOrientationLeftBottom$) as boolean;
    const isOneWaySupported = useValue(gridIsOneWaySupported$) as boolean;

    const suppressCrosswalks = useValue(suppressCrosswalks$) as boolean;
    const suppressTrafficLights = useValue(suppressTrafficLights$) as boolean;
    const elevationValue = useValue(elevationValue$) as number;
    const elevationStepValue = useValue(elevationStepValue$) as number;
    const elevationStepValues = useValue(elevationStepArray$) as number[];

    const isSnapGeometryActive = useValue(isSnapGeometryActive$) as boolean;
    const isFlattenActive = useValue(isFlattenActive$) as boolean;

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

    return (
        <div
            className={`grid-panel-container`}
            onMouseDown={(e) => { e.stopPropagation(); }}
            onContextMenu={(e) => { e.stopPropagation(); }}
            style={{ display: "flex", flexDirection: "column" }}
        >
            <div className={'panel-header'} style={{
                fontSize: "1.1em",
                fontWeight: 600,
                padding: "2rem 10rem"
            }}>{activeTool.name}</div>

            {/* BLOCK WIDTH ROW */}
            <ValueRow
                title="Block Width"
                value={blockWidth}
                downTrigger="GridBlockWidthDown"
                upTrigger="GridBlockWidthUp"
                setTrigger="SetGridBlockWidth"
                stepValue={0}
                stepValues={[]}
                stepTrigger=""
                formatMode="units"
            />

            {/* BLOCK DEPTH ROW */}
            <ValueRow
                title="Block Length"
                value={blockLength}
                downTrigger="GridBlockLengthDown"
                upTrigger="GridBlockLengthUp"
                setTrigger="SetGridBlockLength"
                stepValue={0}
                stepValues={[]}
                stepTrigger=""
                formatMode="units"
            />

            {/* COLUMNS ROW */}
            <ValueRow
                title="Columns"
                value={columns}
                downTrigger="GridColumnsDown"
                upTrigger="GridColumnsUp"
                setTrigger="SetGridColumns"
                stepValue={0}
                stepValues={[]}
                stepTrigger=""
                formatMode="raw"
            />

            {/* ROWS ROW */}
            <ValueRow
                title="Rows"
                value={rows}
                downTrigger="GridRowsDown"
                upTrigger="GridRowsUp"
                setTrigger="SetGridRows"
                stepValue={0}
                stepValues={[]}
                stepTrigger=""
                formatMode="raw"
            />

            {/* ONE-WAY PATTERN ROW */}
            <VanillaResolver.instance.Section title="Pattern">
                <VanillaResolver.instance.ToolButton
                    src={alternatingIcon}
                    selected={isAlternating}
                    disabled={!isOneWaySupported}
                    tooltip={
                        !isOneWaySupported
                            ? "REQUIRES ONE-WAY ROAD"
                            : (isAlternating ? "Parallel road directions alternate" : "Parallel roads head the same direction")
                    }
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "GridToggleAlternating")}
                />
                <VanillaResolver.instance.ToolButton
                    src={orientationIcon}
                    selected={isOrientationLeftBottom}
                    disabled={!isOneWaySupported}
                    tooltip={
                        !isOneWaySupported
                            ? "REQUIRES ONE-WAY ROAD"
                            : (isOrientationLeftBottom ? "Road order starts with left to bottom" : "Road order starts with right to bottom")
                    }
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "GridToggleOrientation")}
                />
            </VanillaResolver.instance.Section>

            <VanillaResolver.instance.Section title="Remove Traffic Signs">
                <VanillaResolver.instance.ToolButton
                    src={crossWalkIcon}
                    selected={suppressCrosswalks}
                    tooltip={suppressCrosswalks ? "Crosswalks are removed" : "Crosswalks are allowed"}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ToggleSuppressCrosswalks")}
                />
                <VanillaResolver.instance.ToolButton
                    src={trafficLightIcon}
                    selected={suppressTrafficLights}
                    tooltip={suppressTrafficLights ? "Traffic Lights are removed" : "Traffic Lights are allowed"}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ToggleSuppressTrafficLights")}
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
                    src="Media/Tools/Snap Options/ExistingGeometry.svg"
                    selected={isSnapGeometryActive}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ToggleSnap")}
                    tooltip="Snap to existing geometry"
                />
            </VanillaResolver.instance.Section>

            {/* FLATTEN ROW */}
            <VanillaResolver.instance.Section title="Flatten">
                <VanillaResolver.instance.ToolButton
                    src={flattenIcon}
                    selected={isFlattenActive}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ToggleFlattenGeometry")}
                    tooltip={isFlattenActive ? "Shape stays flat; ignores terrain" : "Shape follows terrain"}
                />
            </VanillaResolver.instance.Section>

            {/* MERT LISTBOX (KLASİK) */}
            <MertListBox
                items={presetList.map(p => p.label)}
                isOpen={presetPanelOpen}
                onToggleOpen={() => {
                    setPresetPanelOpen(!presetPanelOpen);
                    if (!presetPanelOpen) trigger("MertsToolBox", "RefreshPresetList");
                }}
                onSave={async () => {
                    const success = await call<boolean>("MertsToolBox", "SavePreset", activeTool.id);
                    if (success) {
                        trigger("MertsToolBox", "RefreshPresetList");
                    }
                    return success;
                }}
                onSelect={(presetLabel) => {
                    const preset = presetList.find(p => p.label === presetLabel);
                    if (!preset) return;

                    trigger("MertsToolBox", "LoadPreset", preset.value);
                    setPresetPanelOpen(false);
                }}
                onDelete={(presetLabel) => {
                    const preset = presetList.find(p => p.label === presetLabel);
                    if (!preset) return;

                    trigger("MertsToolBox", "DeletePreset", preset.value);
                }}
            />
        </div>
    );
};