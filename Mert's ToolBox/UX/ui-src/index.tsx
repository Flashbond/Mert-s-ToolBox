import { ModRegistrar } from "cs2/modding";
import React, { useEffect, useState, useRef } from "react";
import { trigger, bindValue, useValue } from "cs2/api";

import { PanelDiagnostics } from "./utils/PanelDiagnostics"; // Diagnostics

import { VanillaResolver } from "./utils/VanilliaResolver";
import { parseActiveTool } from "./utils/ActiveTool";
import { focusLastNumericField } from "./utils/LastNumericField";

import { ShapePanelSection } from "./ShapePanelSection";
import { HelixPanelSection } from "./HelixPanelSection";
import { SoftBlockPanelSection } from "./SoftBlockPanelSection";
import { GridPanelSection } from "./GridPanelSection";
import { SpanPanelSection } from "./SpanPanelSection";

import { ToolBoxActionHints } from "./utils/ToolBoxActionHints";

import shapeIcon from "./icons/Circle.svg";
import helixIcon from "./icons/Helix.svg";
import softBlockIcon from "./icons/SoftBlock.svg";
import gridIcon from "./icons/SmartGrid.svg";
import quickSpanIcon from "./icons/QuickSpan.svg";

type ToolDef = {
    id: string;
    icon: string;
    tooltip: string;
};

const ModId = "MertsToolBox";

const TOOL_OPEN_DELAY_MS = 150;
const TOOL_CLOSE_GRACE_MS = 200;

const toolList$ = bindValue<string>(ModId, "ToolList", "");
const activeToolMode$ = bindValue<string>(ModId, "ActiveTool", "None|None");
const isToolBoxAllowed$ = bindValue<boolean>(ModId, "IsToolBoxAllowed", false);
const focusPulse$ = bindValue<number>("MertsToolBox", "LastNumericFieldFocusPulse", 0);

const icons: Record<string, string> = {
    Shape: shapeIcon,
    Helix: helixIcon,
    SoftBlock: softBlockIcon,
    Grid: gridIcon,
    QuickSpan: quickSpanIcon
};

let hasPreloadedIcons = false;

function buildToolDefs(toolListRaw: string): ToolDef[] {
    if (!toolListRaw) return [];

    return toolListRaw
        .split(";")
        .map((entry: string) => {
            const [id, name, icon] = entry.split("|");

            return {
                id: id || "",
                icon: icons[icon || id] ?? "",
                tooltip: name || id || ""
            };
        })
        .filter((tool: ToolDef) => tool.id !== "" && tool.icon !== "");
}

function preloadAllToolIcons() {
    if (hasPreloadedIcons) return;
    hasPreloadedIcons = true;

    Object.values(icons).forEach((src: string) => {
        const img = new Image();
        img.src = src;
    });
}
// function setVanillaRowsHidden(
//     scope: ParentNode,
//     hiddenRows: Map<HTMLElement, string>
// ): void {
//     const targets = ["Underground.svg", "NetArea.svg"];
//     const imgs = scope.querySelectorAll("img");

//     for (let i = 0; i < imgs.length; i++) {
//         const img = imgs[i];
//         const src = img.getAttribute("src") || "";

//         if (!targets.some((name) => src.includes(name))) continue;

//         const row = (
//             img.closest('div[class^="item_"], div[class*=" item_"]') ||
//             img.parentElement?.parentElement
//         ) as HTMLElement | null;

//         if (!row) continue;

//         if (!hiddenRows.has(row)) {
//             hiddenRows.set(row, row.style.display);
//         }

//         if (row.style.display !== "none") {
//             row.style.display = "none";
//         }
//     }
// }

// function restoreVanillaRows(hiddenRows: Map<HTMLElement, string>): void {
//     hiddenRows.forEach((previousDisplay, row) => {
//         if (!row.isConnected) return;
//         row.style.display = previousDisplay;
//     });
//     hiddenRows.clear();
// }

const ToolBoxModeRow = () => {
    const activeToolRaw = useValue(activeToolMode$) as string;
    const activeTool = parseActiveTool(activeToolRaw);

    const toolsJson = useValue(toolList$) as string;
    const toolDefs = buildToolDefs(toolsJson);

    return (
        <VanillaResolver.instance.Section title="Mert's ToolBox">
            {toolDefs.map((tool: ToolDef) => {
                const isSelected = activeTool.id === tool.id;

                return (
                    <VanillaResolver.instance.ToolButton
                        key={tool.id}
                        src={tool.icon}
                        selected={isSelected}
                        tooltip={tool.tooltip}
                        focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                        onSelect={() => { trigger(ModId, "ToggleTool", tool.id); }}
                    />
                );
            })}
        </VanillaResolver.instance.Section>
    );
};

const register: ModRegistrar = (moduleRegistry) => {
    VanillaResolver.setRegistry(moduleRegistry);

    const mouseToolPath = "game-ui/game/components/tool-options/mouse-tool-options/mouse-tool-options.tsx";

    moduleRegistry.extend(mouseToolPath, "MouseToolOptions", (OriginalMouseToolOptions: any) => {
        return (props: any) => {
            const isAllowed = useValue(isToolBoxAllowed$) as boolean;
            const activeTool = parseActiveTool(useValue(activeToolMode$) as string);
            const pulse = useValue(focusPulse$);
            const seen = useRef(pulse);

            useEffect(() => { preloadAllToolIcons(); }, []);

            const wantsToolPanel = isAllowed && activeTool.id !== "None";
            const [openReady, setOpenReady] = useState(false);
            const [keepRootMounted, setKeepRootMounted] = useState(false);

            // 1. Açılışta 150 ms gecikme, kapanışta alt panellerin kendi 150 ms sayacına pay
            useEffect(() => {
                let openTimer: ReturnType<typeof setTimeout> | undefined;
                let closeTimer: ReturnType<typeof setTimeout> | undefined;

                if (wantsToolPanel) {
                    setKeepRootMounted(true);
                    setOpenReady(false);
                    openTimer = setTimeout(() => {
                        setOpenReady(true);
                    }, TOOL_OPEN_DELAY_MS);
                } else {
                    setOpenReady(false);
                    closeTimer = setTimeout(() => {
                        setKeepRootMounted(false);
                    }, TOOL_CLOSE_GRACE_MS);
                }

                return () => {
                    if (openTimer) clearTimeout(openTimer);
                    if (closeTimer) clearTimeout(closeTimer);
                };
            }, [wantsToolPanel, activeTool.id]);

            const showModeRow = isAllowed && !wantsToolPanel;
            const isActive = wantsToolPanel && openReady;
            const showRootContainer = isActive || keepRootMounted;

            // 2. Aktif tool açıkken Underground.svg ve NetArea.svg satırlarını gizle, kapanışta iade et
            useEffect(() => {
                if (!showRootContainer) return;

                const scope =
                    (document.querySelector('div[class^="tool-options-panel_"], div[class*=" tool-options-panel_"]') as ParentNode | null) || document;

                const hiddenRows = new Map<HTMLElement, string>();

                // const runHide = () => {
                //     setVanillaRowsHidden(scope, hiddenRows);
                // };

                // runHide();

                // const observer = new MutationObserver(() => {
                //     runHide();
                // });

                // observer.observe(scope, {
                //     childList: true,
                //     subtree: true,
                //     attributes: true,
                //     attributeFilter: ["src", "style", "class"]
                // });

                // return () => {
                //     observer.disconnect();
                //     restoreVanillaRows(hiddenRows);
                // };
            }, [showRootContainer, activeTool.id]);

            useEffect(() => {
                if (pulse === seen.current) return;
                seen.current = pulse;
                focusLastNumericField();
            }, [pulse]);

            if (!isActive) {
                return (
                    <>
                        <OriginalMouseToolOptions {...props} />
                        {isAllowed && <ToolBoxModeRow />}
                    </>
                );
            }

            return (
                <>
                    <OriginalMouseToolOptions {...props} />
                    {showModeRow && <ToolBoxModeRow />}
                    {showRootContainer && (
                        <div
                            className="merts-toolbox-root"
                            style={{ width: "100%", display: "flex", flexDirection: "column", pointerEvents: "auto" }}
                        >
                            <ToolBoxActionHints />
                            <ShapePanelSection />
                            <HelixPanelSection />
                            <SoftBlockPanelSection />
                            <GridPanelSection />
                            <SpanPanelSection />
                            <PanelDiagnostics />
                        </div>
                    )}
                </>
            );
        };
    });
};

export default register;