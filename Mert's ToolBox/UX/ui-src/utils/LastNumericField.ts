type FieldActivator = () => void;

let activeActivator: FieldActivator | null = null;

export const registerLastNumericField = (activator: FieldActivator) => {
    activeActivator = activator;
};

export const unregisterLastNumericField = (activator: FieldActivator) => {
    if (activeActivator === activator) {
        activeActivator = null;
    }
};

export const focusLastNumericField = (): boolean => {
    if (!activeActivator) return false;
    activeActivator();
    return true;
};