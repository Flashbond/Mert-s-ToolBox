import React, { useEffect, useState } from "react";
import { trigger, call, bindValue, useValue } from "cs2/api";
import directionIcon from "./icons/Direction.svg";
import crossWalkIcon from "./icons/CrossWalk.svg";
import flattenIcon from "./icons/Flatten.svg";
import { formatSmart } from "./utils/Formatters";
import { VanillaResolver } from "./utils/VanilliaResolver";
import { parseActiveTool } from "./utils/ActiveTool";
import { MertListBox } from "./utils/MertListBox";
import { ValueRow } from "./utils/ValueRow";

const activeToolMode$ = bindValue<string>("MertsToolBox", "ActiveTool", "None|None");
const toolBoxVisible$ = bindValue<boolean>("MertsToolBox", "IsToolBoxAllowed", false);

// Shape bindings
const shapeNames$ = bindValue<string[]>("MertsToolBox", "ShapeNamesArray", []);
const shapeCurrentIndex$ = bindValue<number>("MertsToolBox", "ShapeCurrentIndex", 0);
const shapeMaxIndex$ = bindValue<number>("MertsToolBox", "ShapeMaxIndex", 0);

// Dimension Bindings
const shapeDimension$ = bindValue<number>("MertsToolBox", "ShapeDimension", 96);
const shapeDimensionStepValue$ = bindValue<number>("MertsToolBox", "ShapeDimensionStepValue", 8);
const shapeDimensionStepArray$ = bindValue<number[]>("MertsToolBox", "ShapeDimensionStepArray", []);
const shapeIsClockwise$ = bindValue<boolean>("MertsToolBox", "MainDirectionState", false);
const shapeIsOneWaySupported$ = bindValue<boolean>("MertsToolBox", "ShapeIsOneWaySupported", false);
const suppressCrosswalks$ = bindValue<boolean>("MertsToolBox", "SuppressCrosswalks", false);

const elevationValue$ = bindValue<number>("MertsToolBox", "ElevationValue", 0);
const elevationStepValue$ = bindValue<number>("MertsToolBox", "ElevationStepValue", 10);
const elevationStepArray$ = bindValue<number[]>("MertsToolBox", "ElevationStepArray", []);

const isSnapGeometryActive$ = bindValue<boolean>("MertsToolBox", "IsSnapGeometryActive", false);
const isFlattenActive$ = bindValue<boolean>("MertsToolBox", "IsFlattenActive", false);

const presetList$ = bindValue<string>("MertsToolBox", "PresetList", "");

// --- COMPONENT DEFINITION ---
export const ShapePanelSection = () => {

    // --- VISIBILITY & LIFECYCLE ---

    const activeToolRaw = useValue(activeToolMode$) as string;
    const activeTool = parseActiveTool(activeToolRaw);

    const isToolBoxAllowed = useValue(toolBoxVisible$) as boolean;
    const rawShow: boolean = isToolBoxAllowed && activeTool.id === "Shape";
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

    const shapeNames = useValue(shapeNames$) || [];
    const currentIndex = useValue(shapeCurrentIndex$) || 0;
    const maxIndex = useValue(shapeMaxIndex$) || 0;
    const currentShapeName = shapeNames[currentIndex] || "Circle";

    // --- DATA BINDING EVALUATION ---
    const dimension = useValue(shapeDimension$) as number;
    const dimensionStepValue = useValue(shapeDimensionStepValue$) as number;
    const dimensionStepValues = useValue(shapeDimensionStepArray$) as number[];
    const isClockwise = useValue(shapeIsClockwise$) as boolean;
    const isOneWaySupported = useValue(shapeIsOneWaySupported$) as boolean;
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
    if (!delayedShow) return null;

    return (
        <div
            className={`shape-panel-container`}
            onMouseDown={(e) => { e.stopPropagation(); }}
            onContextMenu={(e) => { e.stopPropagation(); }}
            style={{ display: "flex", flexDirection: "column" }}
        >

            <div className={"panel-header"} style={{
                fontSize: "1.1em",
                fontWeight: 600,
                padding: "2rem 10rem"
            }}>{activeTool.name}</div>

            {/* SHAPE ROW */}
            <VanillaResolver.instance.Section title="Shape">
                <VanillaResolver.instance.ToolButton
                    src="Media/Glyphs/ThickStrokeArrowDown.svg"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    disabled={currentIndex === 0}
                    onSelect={() => trigger("MertsToolBox", "ShapeSidesDown")}
                />

                <div className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]} style={{ width: "99rem" }}>
                    {currentShapeName}
                </div>

                <VanillaResolver.instance.ToolButton
                    src="Media/Glyphs/ThickStrokeArrowUp.svg"
                    focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                    disabled={currentIndex === maxIndex}
                    onSelect={() => trigger("MertsToolBox", "ShapeSidesUp")}
                />
            </VanillaResolver.instance.Section>

            {/* DIMENSION ROW */}
            <ValueRow
                title="Dimension"
                value={dimension}
                downTrigger="ShapeDimensionDown"
                upTrigger="ShapeDimensionUp"
                setTrigger="SetShapeDimension"
                stepValue={dimensionStepValue}
                stepValues={dimensionStepValues}
                stepTrigger="ShapeDimensionStep"
                stepTooltip={`${formatSmart(dimensionStepValue)}`}
                formatMode="meters"
            />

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

            {/* MERT LISTBOX */}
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