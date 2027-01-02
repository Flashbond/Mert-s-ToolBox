import React, { useEffect, useState } from "react";
import { trigger, call, bindValue, useValue } from "cs2/api";
import linkLockIcon from "./icons/Lock.svg";
import StraightIcon from "./icons/StraightCorner.svg";
import directionIcon from "./icons/Direction.svg";
import crossWalkIcon from "./icons/CrossWalk.svg";
import flattenIcon from "./icons/Flatten.svg";
import { MertSlider } from "./utils/MertSlider";
import { VanillaResolver } from "./utils/VanilliaResolver";
import { parseActiveTool } from "./utils/ActiveTool";
import { MertListBox } from './utils/MertListBox';
import { ValueRow } from "./utils/ValueRow";

// --- GLOBAL BINDINGS (C# TO UI) ---
const activeToolMode$ = bindValue<string>("MertsToolBox", "ActiveTool", "None|None");
const toolBoxVisible$ = bindValue<boolean>("MertsToolBox", "IsToolBoxAllowed", false);

const softBlockWidth$ = bindValue<number>("MertsToolBox", "SoftBlockWidth", 96);
const softBlockStepValue$ = bindValue<number>("MertsToolBox", "SoftBlockStepValue", 8);
const softBlockStepArray$ = bindValue<number[]>("MertsToolBox", "SoftBlockStepArray", []);

const softBlockLength$ = bindValue<number>("MertsToolBox", "SoftBlockLength", 192);
const softBlockLengthLocked$ = bindValue<boolean>("MertsToolBox", "SoftBlockLengthLocked", false);

const borderRadius$ = bindValue<number>("MertsToolBox", "GetBorderRadius", 5);

const softBlockStraightCorners$ = bindValue<boolean>("MertsToolBox", "SoftBlockStraightCorners", false);
const softBlockStraightCornersSupported$ = bindValue<boolean>("MertsToolBox", "SoftBlockStraightCornersSupported", true);
const softBlockIsClockwise$ = bindValue<boolean>("MertsToolBox", "MainDirectionState", false);
const softBlockIsOneWaySupported$ = bindValue<boolean>("MertsToolBox", "SoftBlockIsOneWaySupported", false);
const suppressCrosswalks$ = bindValue<boolean>("MertsToolBox", "SuppressCrosswalks", false);

const elevationValue$ = bindValue<number>("MertsToolBox", "ElevationValue", 0);
const elevationStepValue$ = bindValue<number>("MertsToolBox", "ElevationStepValue", 10);
const elevationStepArray$ = bindValue<number[]>("MertsToolBox", "ElevationStepArray", []);

const isSnapGeometryActive$ = bindValue<boolean>("MertsToolBox", "IsSnapGeometryActive", false);
const isFlattenActive$ = bindValue<boolean>("MertsToolBox", "IsFlattenActive", false);

const presetList$ = bindValue<string>("MertsToolBox", "PresetList", "");

// --- COMPONENT DEFINITION ---
export const SoftBlockPanelSection = () => {

    // --- VISIBILITY & LIFECYCLE ---
    const activeToolRaw = useValue(activeToolMode$) as string;
    const activeTool = parseActiveTool(activeToolRaw);

    const isToolBoxAllowed = useValue(toolBoxVisible$) as boolean;
    const rawShow: boolean = isToolBoxAllowed && activeTool.id === "SoftBlock";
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
    const width = useValue(softBlockWidth$) as number;
    const stepValue = useValue(softBlockStepValue$) as number;
    const stepValues = useValue(softBlockStepArray$) as number[];

    const length = useValue(softBlockLength$) as number;
    const lengthLocked = useValue(softBlockLengthLocked$) as boolean;

    const borderRadius = useValue(borderRadius$) as number;

    const straightCorners = useValue(softBlockStraightCorners$) as boolean;
    const straightCornersSupported = useValue(softBlockStraightCornersSupported$) as boolean;
    const isClockwise = useValue(softBlockIsClockwise$) as boolean;
    const isOneWaySupported = useValue(softBlockIsOneWaySupported$) as boolean;
    const suppressCrosswalks = useValue(suppressCrosswalks$) as boolean;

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
    const effectiveLengthValue = lengthLocked ? width : length;
    if (!delayedShow) return null;

    return (
        <div
            className={`softblock-panel-container`}
            onMouseDown={(e) => { e.stopPropagation(); }}
            onContextMenu={(e) => { e.stopPropagation(); }}
            style={{ display: "flex", flexDirection: "column" }}
        >
            <div className={'panel-header'} style={{
                fontSize: "1.1em",
                fontWeight: 600,
                padding: "2rem 10rem"
            }}>{activeTool.name}</div>

            {/* WIDTH ROW */}
            <ValueRow
                title="Width"
                value={width}
                downTrigger="SoftBlockWidthDown"
                upTrigger="SoftBlockWidthUp"
                setTrigger="SetSoftBlockWidth"
                stepValue={stepValue}
                stepValues={stepValues}
                stepTrigger="SoftBlockWidthStep"
                formatMode="meters"
            />

            {/* LENGTH ROW */}
            <ValueRow
                title="Length"
                value={effectiveLengthValue}
                downTrigger="SoftBlockLengthDown"
                upTrigger="SoftBlockLengthUp"
                setTrigger="SetSoftBlockLength"
                formatMode="meters"
                disabled={lengthLocked}
                stepSlot={
                    <VanillaResolver.instance.ToolButton
                        src={linkLockIcon}
                        selected={lengthLocked}
                        focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                        onSelect={() => trigger("MertsToolBox", "SoftBlockToggleLengthLock")}
                        tooltip={lengthLocked ? "Locked to Width value" : "Locks to Width value"}
                    />
                }
            />

            {/* BORDER RADIUS ROW */}
            <VanillaResolver.instance.Section title="Border Radius">
                <MertSlider
                    min={1}
                    max={10}
                    step={0.1}
                    value={borderRadius}
                    setTrigger="SetSoftBlockBorderRadius"
                    onDragStart={() => {
                        trigger("MertsToolBox", "BeginBorderRadiusDrag");
                    }}
                    onDragEnd={() => {
                        trigger("MertsToolBox", "EndBorderRadiusDrag");
                    }}
                    onChange={(newVal) => {
                        trigger("MertsToolBox", "SetBorderRadius", newVal);
                    }}
                    formatValue={(v) => v.toFixed(1)}
                />
            </VanillaResolver.instance.Section>

            <VanillaResolver.instance.Section title="Straight Corners">
                <VanillaResolver.instance.ToolButton
                    src={StraightIcon}
                    selected={straightCorners}
                    disabled={!straightCornersSupported}
                    tooltip={straightCornersSupported ? "Straighten  corners" : "Not supported for tracks"}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "SoftBlockToggleStraightCorners")}
                />
            </VanillaResolver.instance.Section>

            <VanillaResolver.instance.Section title="Traffic Direction">
                <VanillaResolver.instance.ToolButton
                    src={directionIcon}
                    selected={!isClockwise}
                    disabled={!isOneWaySupported}
                    tooltip={
                        !isOneWaySupported
                            ? "REQUIRES ONE-WAY ROAD"
                            : (!isClockwise ? "Counter-Clockwise Direction" : "Clockwise Direction")
                    }
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ToggleMainDirection")}
                />
            </VanillaResolver.instance.Section>

            <VanillaResolver.instance.Section title="Remove Crosswalks">
                <VanillaResolver.instance.ToolButton
                    src={crossWalkIcon}
                    selected={suppressCrosswalks}
                    tooltip={suppressCrosswalks ? "Crosswalks are removed" : "Crosswalks are allowed"}
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    onSelect={() => trigger("MertsToolBox", "ToggleSuppressCrosswalks")}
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
                    tooltip={`Snap to existing geometry`}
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