const dialogs = new WeakMap();
export function open(element, reference) {
    const previous = document.activeElement;
    const cancel = event => { event.preventDefault(); reference.invokeMethodAsync('DismissAsync'); };
    element.addEventListener('cancel', cancel);
    dialogs.set(element, { previous, cancel });
    element.showModal();
}
export function close(element) {
    const state = dialogs.get(element);
    element.removeEventListener('cancel', state?.cancel);
    element.close();
    if (state?.previous?.isConnected) state.previous.focus();
    dialogs.delete(element);
}
