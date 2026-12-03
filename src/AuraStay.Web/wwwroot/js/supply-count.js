// Solo navegación de captura: no modifica existencias ni envía el formulario.
function advanceCount(event) {
    if (event.key !== 'Enter' || event.isComposing || !event.target.matches('#supply-count-form input[data-supply-count]')) return;
    event.preventDefault();
    const inputs = [...document.querySelectorAll('#supply-count-form input[data-supply-count]:not(:disabled)')];
    const index = inputs.indexOf(event.target);
    const next = inputs[index + 1];
    if (next) { next.focus(); next.select(); }
    else document.querySelector('button[form="supply-count-form"]')?.focus();
}
export function mount() {
    document.removeEventListener('keydown', advanceCount);
    document.addEventListener('keydown', advanceCount);
}
export function unmount() { document.removeEventListener('keydown', advanceCount); }
