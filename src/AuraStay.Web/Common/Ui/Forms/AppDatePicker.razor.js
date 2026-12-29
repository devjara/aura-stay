const pickers = new WeakMap();

function lockYear(picker) {
    const year = picker.currentYearElement;
    if (!year) return;
    year.readOnly = true;
    year.setAttribute('aria-readonly', 'true');
    year.setAttribute('inputmode', 'none');
}

function clampYear(picker) {
    const year = Math.max(picker.config.minDate?.getFullYear() ?? picker.currentYear,
        Math.min(picker.config.maxDate?.getFullYear() ?? picker.currentYear, picker.currentYear));
    if (picker.currentYear !== year) picker.changeYear(year);
    lockYear(picker);
}

function placeInDialog(picker) {
    const field = picker.altInput.getBoundingClientRect();
    const popup = picker.calendarContainer;
    const below = field.bottom + 4;
    const top = below + popup.offsetHeight <= window.innerHeight - 8 ? below : field.top - popup.offsetHeight - 4;
    popup.classList.remove('arrowTop', 'arrowBottom');
    popup.style.position = 'fixed';
    popup.style.right = 'auto';
    popup.style.top = `${Math.max(8, Math.min(top, window.innerHeight - popup.offsetHeight - 8))}px`;
    popup.style.left = `${Math.max(8, Math.min(field.left, window.innerWidth - popup.offsetWidth - 8))}px`;
}

function markDay(picker, entry, day) {
    const rejected = day.classList.contains('flatpickr-disabled') && picker.formatDate(day.dateObj, 'Y-m-d') === entry?.value;
    day.classList.toggle('aurastay-date-rejected', rejected);
}

function letTabReachDays(picker) {
    const days = [...picker.daysContainer.querySelectorAll('.flatpickr-day:not(.flatpickr-disabled)')];
    const target = days.find(day => day.classList.contains('selected')) ?? days.find(day => !day.matches('.prevMonthDay, .nextMonthDay')) ?? days[0];
    for (const day of days) day.tabIndex = day === target ? 0 : -1;
}

// Reutiliza Flatpickr y su plugin de meses, cargados una sola vez por Vyzor.
export function sync(root, receiver, options) {
    let entry = pickers.get(root);
    const timeOnly = !!options.timeOnly;
    const format = timeOnly ? 'H:i' : 'Y-m-d';
    if (entry && entry.monthOnly !== options.monthOnly) {
        disconnect(root);
        entry = null;
    }
    if (!entry) {
        const input = root.querySelector('input');
        const dialog = root.closest('dialog');
        const host = dialog ?? root.closest('[role="dialog"]');
        const picker = window.flatpickr(input, {
            ...(options.inline ? { inline: true } : dialog ? { appendTo: dialog, position: placeInDialog } : {}),
            onDayCreate: (_, __, picker, day) => markDay(picker, pickers.get(root), day),
            locale: 'es', disableMobile: true, allowInput: false,
            dateFormat: format, altInput: true, altFormat: timeOnly ? 'h:i K' : options.monthOnly ? 'F Y' : 'd M Y',
            ...(timeOnly ? { enableTime: true, noCalendar: true, time_24hr: false, minuteIncrement: options.minuteStep || 5 } : {}),
            plugins: options.monthOnly ? [new window.monthSelectPlugin({ shorthand: false, dateFormat: 'Y-m-d', altFormat: 'F Y' })] : [],
            minDate: options.min || undefined, maxDate: options.max || undefined,
            defaultDate: options.value || undefined,
            onOpen: (_, __, picker) => lockYear(picker),
            onYearChange: (_, __, picker) => clampYear(picker),
            onClose: dates => {
                if (timeOnly && dates.length && !entry?.disposed) receiver.invokeMethodAsync('SelectAsync', picker.formatDate(dates[0], format));
            },
            onChange: dates => {
                if (!timeOnly && dates.length && !entry?.disposed) receiver.invokeMethodAsync('SelectAsync', picker.formatDate(dates[0], 'Y-m-d'));
            }
        });
        picker.altInput.setAttribute('aria-label', options.label);
        picker.altInput.readOnly = true;
        picker.altInput.setAttribute('inputmode', 'none');
        lockYear(picker);
        const preventYearEdit = event => {
            if (event.target === picker.currentYearElement &&
                (event.type !== 'keydown' || !['Tab', 'Escape'].includes(event.key))) event.preventDefault();
        };
        for (const type of ['beforeinput', 'paste', 'drop', 'keydown']) picker.calendarContainer.addEventListener(type, preventYearEdit, true);
        picker.calendarContainer.classList.add('aurastay-date-popup');
        if (timeOnly) picker.calendarContainer.classList.add('aurastay-time-popup');
        picker.altInput.id = `${input.id}-display`;
        const keepDialogOpen = event => {
            if (event.key !== 'Escape' || !picker.isOpen) return;
            event.preventDefault();
            event.stopPropagation();
            picker.close();
        };
        const closeOnScroll = event => {
            if (picker.isOpen && !picker.calendarContainer.contains(event.target)) picker.close();
        };
        if (options.inline) {
            picker.calendarContainer.setAttribute('role', 'group');
            picker.calendarContainer.setAttribute('aria-label', options.label);
            for (const hook of ['onMonthChange', 'onYearChange']) picker.config[hook].push(() => queueMicrotask(() => letTabReachDays(picker)));
        } else {
            host?.addEventListener('keydown', keepDialogOpen, true);
            dialog?.addEventListener('scroll', closeOnScroll, true);
        }
        entry = { picker, monthOnly: options.monthOnly, disposed: false, preventYearEdit, dialog, host, keepDialogOpen, closeOnScroll };
        pickers.set(root, entry);
    }
    entry.picker.set('minDate', options.min || undefined);
    entry.picker.set('maxDate', options.max || undefined);
    entry.picker.input.disabled = !!options.disabled;
    entry.picker.altInput.disabled = !!options.disabled;
    entry.picker.altInput.classList.toggle('is-invalid', !!options.invalid);
    entry.picker.altInput.setAttribute('aria-invalid', String(!!options.invalid));
    if (options.inline) root.classList.toggle('is-disabled', !!options.disabled);
    else if (options.disabled) entry.picker.close();
    root.classList.toggle('is-invalid', !!options.invalid);
    const closedDays = (options.closedDays ?? []).join();
    if ((entry.closedDays ?? '') !== closedDays) {
        entry.closedDays = closedDays;
        entry.rejected = null;
        entry.picker.set('disable', closedDays ? [date => options.closedDays.includes(date.getDay())] : []);
    }
    entry.picker.calendarContainer.classList.toggle('aurastay-date-single-day', !!options.min && options.min === options.max);
    if (timeOnly && entry.picker.isOpen) return;
    clampYear(entry.picker);
    const current = entry.picker.selectedDates[0];
    const value = options.value ?? null;
    entry.value = value;
    if ((current ? entry.picker.formatDate(current, format) : null) !== value && (value === null || entry.rejected !== value)) {
        entry.picker.setDate(options.value, false, format);
        entry.rejected = value !== null && !entry.picker.selectedDates.length ? value : null;
        if (entry.rejected) entry.picker.jumpToDate(value);
    }
    if (options.inline) {
        for (const day of entry.picker.daysContainer.querySelectorAll('.flatpickr-day')) markDay(entry.picker, entry, day);
        letTabReachDays(entry.picker);
    }
}

export function open(root) {
    const entry = pickers.get(root);
    if (!entry || entry.disposed || entry.picker.altInput.disabled) return;
    entry.picker.altInput.focus();
    entry.picker.open();
}

export function disconnect(root) {
    const entry = pickers.get(root);
    if (!entry) return;
    entry.disposed = true;
    for (const type of ['beforeinput', 'paste', 'drop', 'keydown']) entry.picker.calendarContainer.removeEventListener(type, entry.preventYearEdit, true);
    entry.host?.removeEventListener('keydown', entry.keepDialogOpen, true);
    entry.dialog?.removeEventListener('scroll', entry.closeOnScroll, true);
    entry.picker.destroy();
    pickers.delete(root);
}
