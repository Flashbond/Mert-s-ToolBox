import React, { useEffect, useRef } from "react";
import { trigger } from "cs2/api";

// Logs what else is inside the tool options panel while one of our tools is open.
const MAX_REPORTS = 5;
const MAX_LINES = 80;
const MAX_DEPTH = 9;

const sent: string[] = [];

function findPanel(start: HTMLElement): HTMLElement {
    let fallback = start;
    let el: HTMLElement | null = start;
    for (let level = 0; el; level++, el = el.parentElement) {
        if ((el.getAttribute("class") || "").indexOf("tool-options-panel") >= 0) return el;
        if (level <= 5) fallback = el;
    }
    return fallback;
}

function describe(el: HTMLElement, own: HTMLElement, depth: number, lines: string[]) {
    if (el === own || depth > MAX_DEPTH || lines.length >= MAX_LINES) return;

    const cls = el.getAttribute("class") || el.tagName;
    const hidden = el.style && el.style.display === "none" ? " (hidden)" : "";
    const text = (el.textContent || "").trim().slice(0, 40);

    if (text) lines.push(`${"  ".repeat(depth)}${cls}${hidden} "${text}"`);

    Array.from(el.children).forEach((child) =>
        describe(child as HTMLElement, own, depth + 1, lines));
}

export const PanelDiagnostics = () => {
    const markerRef = useRef<HTMLDivElement>(null);

    useEffect(() => {
        const report = () => {
            const own = markerRef.current?.parentElement;
            if (!own || sent.length >= MAX_REPORTS) return;

            const lines: string[] = [];
            describe(findPanel(own), own, 0, lines);

            // A report is new only when a row or label changes, not a number or a button's selected state.
            const signature = lines.join("|").replace(/[0-9]+([.,][0-9]+)?/g, "#");
            if (sent.indexOf(signature) >= 0) return;

            sent.push(signature);
            trigger("MertsToolBox", "PanelDiag", lines.join("\n"));
        };

        // Delayed so that other mods have added their rows.
        const timer = window.setInterval(report, 2000);
        return () => window.clearInterval(timer);
    }, []);

    return <div ref={markerRef} style={{ display: "none" }} />;
};
