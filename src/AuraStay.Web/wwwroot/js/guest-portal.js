// Solo DOM: el tiempo real y la autorización siguen dentro del circuito de Blazor.
let reference, observer, reconnect, onState, onNetwork, onViewport, onCancel, onFocus;
let tallest = 0, widest = 0, visible = 0;
const variables = ['--guest-height', '--guest-top', '--guest-bottom'];
const isField = element => !!element?.matches?.('textarea, input:not([type=checkbox], [type=radio], [type=button], [type=submit])');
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
        const view = window.visualViewport;
        if (!shell() || view?.scale > 1.01) return;
        const root = document.documentElement;
        const height = view?.height ?? window.innerHeight, top = Math.max(0, view?.offsetTop ?? 0);
        if (window.innerWidth !== widest) { widest = window.innerWidth; tallest = 0; }
        tallest = Math.max(tallest, height, root.clientHeight);
        const keyboard = height < tallest * .8 && isField(document.activeElement);
        const atEnd = isThreadAtEnd();
        root.style.setProperty('--guest-height', `${height}px`);
        root.style.setProperty('--guest-top', `${top}px`);
        root.style.setProperty('--guest-bottom', `${Math.max(0, root.clientHeight - height - top)}px`);
        shell().classList.toggle('has-keyboard', keyboard);
        if (height === visible) return;
        visible = height;
        if (atEnd) scrollThread();
        if (keyboard) reveal(document.activeElement);
        else if (window.scrollY) window.scrollTo(0, 0);
    };
    onFocus = event => { if (isField(event.target) && shell()?.classList.contains('has-keyboard')) reveal(event.target); };
    document.addEventListener('focusin', onFocus);
    window.visualViewport?.addEventListener('resize', onViewport);
    window.visualViewport?.addEventListener('scroll', onViewport);
    window.addEventListener('resize', onViewport);
    onViewport(); refresh();
}
function isThreadAtEnd() {
    const thread = document.getElementById('guest-message-list');
    return !!thread && thread.scrollHeight - thread.scrollTop - thread.clientHeight < 60;
}
function reveal(field) {
    let scroller = field.parentElement;
    while (scroller && !(scroller.scrollHeight > scroller.clientHeight && /auto|scroll/.test(getComputedStyle(scroller).overflowY))) scroller = scroller.parentElement;
    if (!scroller || scroller === document.body || scroller === document.documentElement) return;
    const target = (field.closest('.guest-pin-form') ?? field).getBoundingClientRect(), frame = scroller.getBoundingClientRect();
    if (target.top >= frame.top + 40 && target.bottom <= frame.bottom - 12) return;
    scroller.scrollTop += target.top - frame.top - Math.max(40, (frame.height - target.height) / 2);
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
    window.visualViewport?.removeEventListener('scroll', onViewport);
    document.removeEventListener('focusin', onFocus);
    variables.forEach(name => document.documentElement.style.removeProperty(name));
    tallest = widest = visible = 0;
    document.getElementById('guest-sheet')?.removeEventListener('cancel', onCancel);
    reference = observer = reconnect = null;
}
