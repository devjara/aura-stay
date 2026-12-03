// Intro avanza entre denominaciones sin enviar el arqueo; Tab conserva su comportamiento nativo.
function handleCountKey(event) {
    if (event.key !== 'Enter' || event.isComposing || !event.target.matches('#cash-cut-form input[data-cash-count]')) return;
    event.preventDefault();
    const inputs = [...document.querySelectorAll('#cash-cut-form input[data-cash-count]:not(:disabled)')];
    const index = inputs.indexOf(event.target);
    const next = inputs[index + 1] ?? document.getElementById('cash-banks-tab');
    next?.focus();
    next?.select?.();
}
export function mount() {
    document.removeEventListener('keydown', handleCountKey);
    document.addEventListener('keydown', handleCountKey);
}
export function unmount() { document.removeEventListener('keydown', handleCountKey); }
