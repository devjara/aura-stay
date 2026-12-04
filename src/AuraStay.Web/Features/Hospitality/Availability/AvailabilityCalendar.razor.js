const handlers = new WeakMap();

// El paquete dibuja divs clicables: se añade acceso con teclado sin reemplazar su render.
export function enhance(root, selectedDay, month) {
    if (!root) return;
    root.querySelectorAll('.monthly-day:not(.monthly-day--disabled), .monthly-task, .monthly-more-tasks').forEach(element => {
        element.setAttribute('role', 'button');
        element.tabIndex = 0;
        if (element.classList.contains('monthly-day')) {
            const day = Number(element.textContent.trim());
            element.setAttribute('aria-label', `${day} ${month}`);
            element.setAttribute('aria-pressed', String(day === selectedDay));
        } else {
            if (element.classList.contains('monthly-more-tasks')) element.textContent = 'Ver día';
            element.setAttribute('aria-label', element.title || `${element.textContent.trim()} · Ver movimientos del día`);
        }
    });
    if (handlers.has(root)) return;
    const handler = event => {
        if ((event.key === 'Enter' || event.key === ' ') && event.target.matches('.monthly-day[role=button], .monthly-task, .monthly-more-tasks')) {
            event.preventDefault();
            event.target.click();
        }
    };
    const clickHandler = event => {
        if (window.innerWidth < 1200 && event.target.closest('.monthly-day[role=button], .monthly-more-tasks')) {
            root.querySelector('.availability-day-panel')?.scrollIntoView({ block: 'start' });
        }
    };
    root.addEventListener('keydown', handler);
    root.addEventListener('click', clickHandler);
    handlers.set(root, { handler, clickHandler });
}

export function disconnect(root) {
    const entry = handlers.get(root);
    if (entry) {
        root.removeEventListener('keydown', entry.handler);
        root.removeEventListener('click', entry.clickHandler);
    }
    handlers.delete(root);
}
