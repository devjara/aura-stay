// Solo DOM: el tiempo real y la autorización siguen dentro del circuito de Blazor.
let reference, observer, reconnect, onState, onNetwork, onViewport, onCancel;
export function mount(dotnet) {
    unmount();
    reference = dotnet;
    const shell = () => document.getElementById('guest-portal');
    const connection = disconnected => {
        const wasDisconnected = shell()?.classList.contains('is-reconnecting');
        if (shell() && wasDisconnected !== disconnected) shell().classList.toggle('is-reconnecting', disconnected);
        if (!disconnected && wasDisconnected) reference?.invokeMethodAsync('ConnectionRestoredAsync').catch(() => {});
    };
    const refresh = () => connection(!navigator.onLine || !!document.querySelector('.components-reconnect-show, .components-reconnect-failed, .components-reconnect-rejected'));
    onNetwork = refresh;
    window.addEventListener('offline', onNetwork);
    window.addEventListener('online', onNetwork);
    reconnect = document.getElementById('components-reconnect-modal');
    onState = event => connection(event.detail.state !== 'hide' && event.detail.state !== 'hidden');
    reconnect?.addEventListener('components-reconnect-state-changed', onState);
    observer = new MutationObserver(refresh);
    observer.observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['class'] });
    onViewport = () => {
        if (!shell()) return;
        const height = window.visualViewport?.height ?? window.innerHeight;
        shell().style.setProperty('--guest-height', `${height}px`);
        shell().classList.toggle('has-keyboard', height < window.screen.height * .6 && document.activeElement?.id === 'guest-message');
    };
    window.visualViewport?.addEventListener('resize', onViewport);
    window.addEventListener('resize', onViewport);
    onViewport(); refresh();
}
export function scrollThread() {
    const thread = document.getElementById('guest-message-list');
    if (thread) thread.scrollTop = thread.scrollHeight;
}
export async function copyText(text) {
    try { await navigator.clipboard.writeText(text); return true; }
    catch {
        const field = document.createElement('textarea');
        field.value = text;
        document.body.append(field);
        field.select();
        const copied = document.execCommand('copy');
        field.remove();
        return copied;
    }
}
export function focusComposer() { document.getElementById('guest-message')?.focus({ preventScroll: true }); }
export function openSheet() {
    const sheet = document.getElementById('guest-sheet');
    if (!sheet || sheet.open) return;
    sheet.showModal();
    onCancel = event => { event.preventDefault(); reference?.invokeMethodAsync('CloseSheet').catch(() => {}); };
    sheet.addEventListener('cancel', onCancel, { once: true });
}
export function unmount() {
    observer?.disconnect();
    reconnect?.removeEventListener('components-reconnect-state-changed', onState);
    window.removeEventListener('online', onNetwork); window.removeEventListener('offline', onNetwork);
    window.removeEventListener('resize', onViewport); window.visualViewport?.removeEventListener('resize', onViewport);
    document.getElementById('guest-sheet')?.removeEventListener('cancel', onCancel);
    reference = observer = reconnect = null;
}
