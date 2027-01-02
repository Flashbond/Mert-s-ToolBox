import React, { useState, useRef, useEffect, useCallback } from 'react';
import styles from './MertSlider.module.scss';
import { trigger } from 'cs2/api';
import { VanillaResolver } from "./VanilliaResolver";
import { registerLastNumericField, unregisterLastNumericField } from "./LastNumericField";

interface MertSliderProps {
    value: number;
    min: number;
    max: number;
    step?: number;
    setTrigger?: string;
    onChange?: (val: number) => void;
    formatValue?: (val: number) => string;
    onDragStart?: () => void;
    onDragEnd?: () => void;
}

export const MertSlider: React.FC<MertSliderProps> = ({
    value, min, max, step = 1, setTrigger, onChange, formatValue, onDragStart, onDragEnd
}) => {
    const trackRef = useRef<HTMLDivElement>(null);
    const inputRef = useRef<HTMLInputElement>(null);
    const commitLockRef = useRef(false);
    const lastSentValueRef = useRef<number | null>(null);

    const [isDragging, setIsDragging] = useState(false);
    const [isEditing, setIsEditing] = useState(false);
    const [draftText, setDraftText] = useState('');

    const emitValue = useCallback((nextValue: number, bypassDedup = false) => {

        const clamped = Math.min(Math.max(nextValue, min), max);

        if (setTrigger) {
            trigger("MertsToolBox", setTrigger, clamped);
        }

        if (onChange) {
            if (!bypassDedup && lastSentValueRef.current !== null && Math.abs(lastSentValueRef.current - clamped) < 0.0001) {
                return;
            }
            lastSentValueRef.current = clamped;
            onChange(clamped);
        }
    }, [min, max, setTrigger, onChange]);

    const calculateValueFromMouse = useCallback((clientX: number) => {
        if (!trackRef.current) return value;

        const rect = trackRef.current.getBoundingClientRect();
        const xPos = Math.max(0, Math.min(clientX - rect.left, rect.width));
        const percentage = xPos / rect.width;
        const rawValue = min + percentage * (max - min);
        const steppedValue = Math.round(rawValue / step) * step;

        return Math.min(Math.max(steppedValue, min), max);
    }, [min, max, step, value]);

    const handleMouseDown = (e: React.MouseEvent) => {
        e.preventDefault();
        e.stopPropagation();

        if (isEditing) {
            setIsEditing(false);
        }

        trigger("MertsToolBox", "UiInteracted");

        onDragStart?.();

        setIsDragging(true);
        emitValue(calculateValueFromMouse(e.clientX), true);
    };

    useEffect(() => {
        if (!isDragging) return;

        const handleMouseMove = (e: MouseEvent) => {
            emitValue(calculateValueFromMouse(e.clientX));
        };

        const handleMouseUp = () => {
            setIsDragging(false);
            onDragEnd?.();
        };

        window.addEventListener('mousemove', handleMouseMove);
        window.addEventListener('mouseup', handleMouseUp);

        return () => {
            window.removeEventListener('mousemove', handleMouseMove);
            window.removeEventListener('mouseup', handleMouseUp);
        };
    }, [isDragging, calculateValueFromMouse, emitValue, onDragEnd]);

    useEffect(() => {
        if (!isDragging) {
            lastSentValueRef.current = value;
        }
    }, [value, isDragging]);

    useEffect(() => {
        if (!isEditing) return;

        const frame = requestAnimationFrame(() => {
            inputRef.current?.focus();
            inputRef.current?.select();
        });

        return () => cancelAnimationFrame(frame);
    }, [isEditing]);

    const reenterRef = useRef<() => void>(() => { });

    const getCurrentValueRef = useRef<() => number>(() => value);
    getCurrentValueRef.current = () => value;

    const openForIteration = React.useCallback(() => {
        const current = getCurrentValueRef.current();
        const nextText = Number.isFinite(current) ? String(current) : '';
        commitLockRef.current = false;
        setDraftText(nextText);
        setIsEditing(true);
        registerLastNumericField(reenterRef.current);
    }, []);

    reenterRef.current = openForIteration;

    useEffect(() => {
        return () => {
            unregisterLastNumericField(reenterRef.current);
        };
    }, []);

    const startEditing = (e: React.MouseEvent) => {
        e.preventDefault();
        e.stopPropagation();
        openForIteration();
    };

    const commitEdit = () => {
        if (commitLockRef.current) return;
        commitLockRef.current = true;

        const normalized = draftText.trim().replace(',', '.');
        const parsed = Number.parseFloat(normalized);

        setIsEditing(false);

        if (!Number.isFinite(parsed)) {
            return;
        }

        // trigger("MertsToolBox", "UiInteracted");
        emitValue(parsed, true);
    };

    const cancelEdit = () => {
        if (commitLockRef.current) return;
        commitLockRef.current = true;
        setIsEditing(false);
    };

    const handleInputKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
        e.stopPropagation();

        if (e.key === 'Enter') {
            e.preventDefault();
            commitEdit();
        } else if (e.key === 'Escape') {
            e.preventDefault();
            cancelEdit();
        }
    };

    const fillPercentage = Math.max(0, Math.min(100, ((value - min) / (max - min)) * 100));
    const displayText = formatValue ? formatValue(value) : value.toString();

    return (
        <div className={styles.sliderContainer} onContextMenu={(e) => e.stopPropagation()}>
            <div
                className={`${styles.trackWrapper} ${isDragging ? styles.dragging : ''}`}
                ref={trackRef}
                onMouseDown={handleMouseDown}
            >
                <div className={styles.track}>
                    <div className={styles.fill} style={{ width: `${fillPercentage}%` }}></div>
                    <div className={styles.thumb} style={{ left: `${fillPercentage}%` }}></div>
                </div>
            </div>

            {isEditing ? (
                <input
                    ref={inputRef}
                    type="text"
                    inputMode="decimal"
                    value={draftText}
                    className={`${styles.valueDisplay} ${styles.valueInput} ${VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}`}
                    onChange={(e) => setDraftText(e.target.value)}
                    onKeyDown={handleInputKeyDown}
                    onBlur={commitEdit}
                    onMouseDown={(e) => e.stopPropagation()}
                    onClick={(e) => e.stopPropagation()}
                />
            ) : (
                <div
                    className={`${styles.valueDisplay} ${VanillaResolver.instance.mouseToolOptionsTheme["number-field"]}`}
                    onMouseDown={startEditing}
                    title="Click to edit"
                >
                    {displayText}
                </div>
            )}
        </div>
    );
};