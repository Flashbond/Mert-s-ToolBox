import React from "react";
import { trigger } from "cs2/api";
import { formatMeters, formatPercent, formatSmart, formatUnits } from "./Formatters";
import { VanillaResolver } from "./VanilliaResolver";
import { registerLastNumericField, unregisterLastNumericField } from "./LastNumericField";

const ModId = "MertsToolBox";

export type ValueFormatMode = "meters" | "units" | "percent" | "raw";
export type ValueFormatter = (value: number) => string;

export type ValueRowProps = {
    title: string;
    value: number;
    downTrigger: string;
    upTrigger: string;
    stepValue?: number;
    stepValues?: number[];
    stepTrigger?: string;
    stepTooltip?: string;
    formatMode?: ValueFormatMode;
    formatter?: ValueFormatter;
    disabled?: boolean;
    stepSlot?: React.ReactElement | null;
    setTrigger?: string;
};

function resolveFormattedValue(value: number, mode: ValueFormatMode, formatter?: ValueFormatter): string {
    if (formatter)
        return formatter(value);

    switch (mode) {
        case "units":
            return formatUnits(value);
        case "meters":
            return formatMeters(value);
        case "percent":
            return formatPercent(value);
        case "raw":
        default:
            return formatSmart(value);
    }
}

export const ValueRow = (props: ValueRowProps) => {
    const getCurrentValueRef = React.useRef<() => number>(() => props.value);
    getCurrentValueRef.current = () => props.value;

    const mode: ValueFormatMode = props.formatMode ?? "meters";
    const isDisabled = props.disabled === true;
    const hasCustomStepSlot = props.stepSlot !== undefined;
    const canInlineEdit = !isDisabled && Boolean(props.setTrigger);

    const [isEditing, setIsEditing] = React.useState(false);
    const [draft, setDraft] = React.useState("");
    const commitLockRef = React.useRef(false);
    const inputRef = React.useRef<HTMLInputElement | null>(null);

    const fieldStyle: React.CSSProperties | undefined = isDisabled
        ? { opacity: 0.45, pointerEvents: "none" }
        : undefined;

    const reenterRef = React.useRef<() => void>(() => { });

    const openForIteration = React.useCallback(() => {
        const current = getCurrentValueRef.current();
        const nextText = Number.isFinite(current) ? String(current) : '';
        commitLockRef.current = false;
        setDraft(nextText);
        setIsEditing(true);
        registerLastNumericField(reenterRef.current);
    }, []);

    reenterRef.current = openForIteration;

    React.useEffect(() => {
        return () => {
            unregisterLastNumericField(reenterRef.current);
        };
    }, []);

    const beginEdit = () => {
        openForIteration();
    };

    const cancelEdit = () => {
        commitLockRef.current = true;
        setIsEditing(false);
    };

    const commitEdit = () => {
        if (commitLockRef.current || !isEditing) return;
        commitLockRef.current = true;
        setIsEditing(false);

        if (!props.setTrigger) return;
        const normalized = draft.trim().replace(",", ".");
        if (normalized.length === 0) return;

        const parsed = Number(normalized);
        if (!Number.isFinite(parsed)) return;

        trigger(ModId, props.setTrigger, parsed);
    };

    React.useEffect(() => {
        if (!isEditing) return;
        const id = window.setTimeout(() => {
            inputRef.current?.focus();
            inputRef.current?.select();
        }, 0);
        return () => window.clearTimeout(id);
    }, [isEditing]);

    const stepValue = props.stepValue ?? 0;
    const stepValues = props.stepValues ?? [];

    const rightSlot = hasCustomStepSlot ? (
        props.stepSlot
    ) : (
        <VanillaResolver.instance.StepToolButton
            focusKey={VanillaResolver.instance.FOCUS_DISABLED}
            selectedValue={stepValue}
            values={stepValues}
            tooltip={props.stepTooltip ?? `${stepValue}`}
            onSelect={(val) => {
                if (!isDisabled && props.stepTrigger)
                    trigger(ModId, props.stepTrigger, val);
            }}
        />
    );

    return (
        <VanillaResolver.instance.Section title={props.title}>
            <VanillaResolver.instance.ToolButton
                src="Media/Glyphs/ThickStrokeArrowDown.svg"
                disabled={isDisabled}
                focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                onSelect={() => {
                    if (!isDisabled)
                        trigger(ModId, props.downTrigger);
                }}
            />

            {isEditing ? (
                <input
                    ref={inputRef}
                    type="text"
                    inputMode="decimal"
                    value={draft}
                    className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}
                    style={{
                        ...fieldStyle,
                        borderRadius: "5rem",
                        color: "#ffffff",
                        cursor: "text",
                        textAlign: "center",
                        userSelect: "text",
                        outline: "none",
                    }}
                    onMouseDown={(e) => { e.stopPropagation(); }}
                    onChange={(e) => { setDraft(e.target.value); }}
                    onBlur={commitEdit}
                    onKeyDown={(e) => {
                        e.stopPropagation();
                        if (e.key === "Enter") {
                            e.preventDefault();
                            commitEdit();
                        } else if (e.key === "Escape") {
                            e.preventDefault();
                            cancelEdit();
                        }
                    }}
                />
            ) : (
                <div
                    className={VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}
                    style={{
                        ...fieldStyle,
                        cursor: canInlineEdit ? "text" : "default",
                    }}
                    onClick={beginEdit}
                >
                    {resolveFormattedValue(props.value, mode, props.formatter)}
                </div>
            )}

            <VanillaResolver.instance.ToolButton
                src="Media/Glyphs/ThickStrokeArrowUp.svg"
                disabled={isDisabled}
                focusKey={VanillaResolver.instance.FOCUS_DISABLED}
                onSelect={() => {
                    if (!isDisabled)
                        trigger(ModId, props.upTrigger);
                }}
            />

            {rightSlot as JSX.Element}
        </VanillaResolver.instance.Section>
    );
};