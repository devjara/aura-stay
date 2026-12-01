// Mantiene a la vista el mensaje más reciente sin desplazar la página de recepción.
export function scrollThread() {
    const thread = document.getElementById('care-message-list');
    if (thread) thread.scrollTop = thread.scrollHeight;
}
