const attached = new WeakMap();
const negativePattern = /[-\u2212\uFE63\uFF0D()]/;

export function attach(element) {
    if (!element || attached.has(element)) return;
    let previous = element.value;
    const remember = () => {
        if (!negativePattern.test(element.value)) previous = element.value;
    };
    const beforeInput = event => {
        if (event.data && negativePattern.test(event.data)) event.preventDefault();
    };
    const paste = event => {
        if (negativePattern.test(event.clipboardData?.getData('text') ?? '')) event.preventDefault();
    };
    const drop = event => {
        if (negativePattern.test(event.dataTransfer?.getData('text') ?? '')) event.preventDefault();
    };
    const input = () => {
        if (negativePattern.test(element.value)) {
            element.value = previous;
        } else {
            remember();
        }
    };
    const listeners = { focus: remember, beforeinput: beforeInput, paste, drop, input };
    for (const [type, listener] of Object.entries(listeners)) element.addEventListener(type, listener);
    attached.set(element, listeners);
}

export function detach(element) {
    const listeners = attached.get(element);
    if (!listeners) return;
    for (const [type, listener] of Object.entries(listeners)) element.removeEventListener(type, listener);
    attached.delete(element);
}
