// Una sola navegación por teclado para todas las barras, también las de modales.
document.addEventListener('keydown', event => {
    if (event.altKey || event.ctrlKey || event.metaKey) return;
    const tab = event.target.closest('[data-app-tabs] > [role="tab"]');
    if (!tab) return;
    const list = tab.parentElement;
    const tabs = [...list.querySelectorAll(':scope > [role="tab"]:not(:disabled):not([aria-disabled="true"])')];
    if (!tabs.length) return;
    const current = tabs.indexOf(tab);
    const rtl = getComputedStyle(list).direction === 'rtl';
    let next;
    switch (event.key) {
        case 'ArrowRight': next = (current + (rtl ? -1 : 1) + tabs.length) % tabs.length; break;
        case 'ArrowLeft': next = (current + (rtl ? 1 : -1) + tabs.length) % tabs.length; break;
        case 'Home': next = 0; break;
        case 'End': next = tabs.length - 1; break;
        default: return;
    }
    event.preventDefault();
    tabs[next].focus({ preventScroll: true });
    tabs[next].scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'instant' });
    tabs[next].click();
});
