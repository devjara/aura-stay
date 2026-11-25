/*
 * Selección de celdas del tape chart.
 *
 * El arrastre se lleva aquí a propósito. Con Blazor Server, poner
 * @onmouseenter en cada celda son 30 días × 8 unidades = 240 handlers, y cada
 * movimiento del ratón sería una ida y vuelta por el circuito: el rectángulo
 * de selección iría a tirones. Así el pintado es local e inmediato y .NET se
 * entera una sola vez, al soltar, con el rango ya resuelto.
 *
 * El servidor es quien decide: comprueba conflictos y abre el popover. Esto
 * solo recoge el gesto.
 */

const sessions = new WeakMap();

/**
 * @param {HTMLElement} grid      contenedor con las filas
 * @param {object} handler        referencia .NET con OnRangeSelected
 * @returns {void}
 */
export function attach(grid, handler) {
    if (!grid || sessions.has(grid)) {
        return;
    }

    const state = { unit: null, from: null, to: null, dragging: false, moved: false };

    /** Celda libre bajo un punto, o null. */
    const cellAt = (x, y) => {
        const el = document.elementFromPoint(x, y);
        return el?.closest('[data-unit][data-day]') ?? null;
    };

    const paint = () => {
        for (const cell of grid.querySelectorAll('.tape-cell--selected')) {
            cell.classList.remove('tape-cell--selected');
        }

        if (state.unit === null) {
            return;
        }

        const [lo, hi] = state.from <= state.to ? [state.from, state.to] : [state.to, state.from];

        for (const cell of grid.querySelectorAll(`[data-unit="${CSS.escape(state.unit)}"][data-day]`)) {
            const day = Number(cell.dataset.day);
            if (day >= lo && day <= hi) {
                cell.classList.add('tape-cell--selected');
            }
        }
    };

    const clear = () => {
        state.unit = null;
        state.dragging = false;
        state.moved = false;
        paint();
    };

    const onPointerDown = e => {
        // Solo botón principal, y nunca sobre una barra ya ocupada.
        if (e.button !== 0 || e.target.closest('[data-segment]')) {
            return;
        }

        const cell = cellAt(e.clientX, e.clientY);
        if (!cell) {
            return;
        }

        state.unit = cell.dataset.unit;
        state.from = Number(cell.dataset.day);
        state.to = state.from;
        state.dragging = true;
        state.moved = false;

        // Evita que el navegador arranque una selección de texto.
        e.preventDefault();
        paint();
    };

    const onPointerMove = e => {
        if (!state.dragging) {
            return;
        }

        const cell = cellAt(e.clientX, e.clientY);

        // Arrastrar fuera de su fila no cambia de unidad: un bloqueo o una
        // reserva son de una sola unidad, y dejar que salte sería engañoso.
        if (!cell || cell.dataset.unit !== state.unit) {
            return;
        }

        const day = Number(cell.dataset.day);
        if (day !== state.to) {
            state.to = day;
            state.moved = true;
            paint();
        }
    };

    const onPointerUp = async e => {
        if (!state.dragging) {
            return;
        }

        state.dragging = false;

        const unit = state.unit;
        const [lo, hi] = state.from <= state.to ? [state.from, state.to] : [state.to, state.from];

        // El rectángulo sirve para colocar el popover junto a la selección.
        const first = grid.querySelector(`[data-unit="${CSS.escape(unit)}"][data-day="${lo}"]`);
        const last = grid.querySelector(`[data-unit="${CSS.escape(unit)}"][data-day="${hi}"]`);
        const host = grid.getBoundingClientRect();
        const a = first?.getBoundingClientRect();
        const b = last?.getBoundingClientRect();

        try {
            await handler.invokeMethodAsync('OnRangeSelected', {
                unitName: unit,
                startIndex: lo,
                endIndex: hi,
                dragged: state.moved,
                left: a ? a.left - host.left + grid.scrollLeft : 0,
                top: a ? a.top - host.top + grid.scrollTop : 0,
                width: a && b ? b.right - a.left : 0,
                height: a ? a.height : 0
            });
        } catch {
            // El circuito se cerró a mitad del gesto. No hay nada que rescatar.
            clear();
        }
    };

    grid.addEventListener('pointerdown', onPointerDown);
    window.addEventListener('pointermove', onPointerMove);
    window.addEventListener('pointerup', onPointerUp);

    sessions.set(grid, { onPointerDown, onPointerMove, onPointerUp, clear });
}

/** Quita el resaltado de la selección (al cerrarse el popover). */
export function clearSelection(grid) {
    sessions.get(grid)?.clear();
}

/** Centra la ventana en la columna de hoy, si está visible. */
export function scrollToToday(grid) {
    const today = grid?.querySelector('[data-today="true"]');
    if (!today) {
        return;
    }

    const host = grid.getBoundingClientRect();
    const cell = today.getBoundingClientRect();

    grid.scrollLeft += cell.left - host.left - host.width / 2 + cell.width / 2;
}

export function detach(grid) {
    const session = sessions.get(grid);
    if (!session) {
        return;
    }

    grid.removeEventListener('pointerdown', session.onPointerDown);
    window.removeEventListener('pointermove', session.onPointerMove);
    window.removeEventListener('pointerup', session.onPointerUp);
    sessions.delete(grid);
}
