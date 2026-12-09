let controller;
let origin;
let bodyOverflow;

export function syncDialog(id) {
    controller?.abort();
    const dialog = id ? document.getElementById(id) : null;
    if (!dialog) { releaseDialog(); return; }
    if (!controller) {
        origin = document.activeElement;
        bodyOverflow = document.body.style.overflow;
    }
    controller = new AbortController();
    document.body.style.overflow = 'hidden';
    const focusable = () => [...dialog.querySelectorAll('button, input, textarea, select, a[href], summary, [tabindex="0"]')]
        .filter(element => !element.matches(':disabled') && element.getClientRects().length && getComputedStyle(element).visibility !== 'hidden');
    const signal = controller.signal;
    requestAnimationFrame(() => {
        if (signal.aborted || !dialog.isConnected || dialog.contains(document.activeElement)) return;
        (focusable().find(element => element.matches('input:not([type="checkbox"]), textarea, select')) || focusable()[0] || dialog).focus();
    });
    dialog.addEventListener('keydown', event => {
        if (event.key !== 'Tab') return;
        const elements = focusable();
        const first = elements[0], last = elements.at(-1);
        if (!elements.length) { event.preventDefault(); dialog.focus(); }
        else if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus(); }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus(); }
    }, {signal: controller.signal});
}

export function releaseDialog() {
    if (!controller) return;
    controller.abort();
    controller = null;
    document.body.style.overflow = bodyOverflow || '';
    const target = origin?.isConnected ? origin : document.querySelector('.cms-new-button');
    target?.focus();
    origin = null;
}
