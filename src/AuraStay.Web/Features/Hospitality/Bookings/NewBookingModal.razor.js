const calendars = new WeakMap();
const states = [
    { key: 'Pending', label: 'Pendiente', color: '#b77900' },
    { key: 'Confirmed', label: 'Confirmada', color: '#16834a' },
    { key: 'CheckedIn', label: 'En casa', color: '#087eae' },
    { key: 'Blocked', label: 'Bloqueo', color: '#7952b3' },
    { key: 'Held', label: 'Retención web', color: '#b45309' }
];

function decorate(day, bookings) {
    day.querySelector('.booking-calendar-dots')?.remove();
    const date = day.dateObj;
    const key = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
    const active = states.filter(state => bookings.some(booking =>
        booking.status === state.key && booking.checkIn <= key && key < booking.checkOut));
    if (!active.length) return;
    const dots = document.createElement('span');
    dots.className = 'booking-calendar-dots';
    dots.setAttribute('aria-hidden', 'true');
    const labels = active.map(state => state.label).join(', ');
    day.setAttribute('aria-label', `${day.getAttribute('aria-label')}; ocupación: ${labels}`);
    day.title = `Ocupación: ${labels}`;
    for (const state of active) {
        const dot = document.createElement('span');
        dot.style.backgroundColor = state.color;
        dots.append(dot);
    }
    day.append(dots);
}

export async function sync(id, bookings) {
    let input = document.getElementById(id);
    for (let attempt = 0; input && !input._flatpickr && attempt < 50; attempt++) {
        await new Promise(resolve => setTimeout(resolve, 20));
        input = document.getElementById(id);
    }
    const picker = input?._flatpickr;
    if (!picker) return false;
    let entry = calendars.get(picker);
    if (!entry) {
        entry = { bookings };
        picker.config.onDayCreate.push((_, __, ___, day) => decorate(day, entry.bookings));
        calendars.set(picker, entry);
    }
    const signature = JSON.stringify(bookings);
    if (entry.signature === signature) return true;
    entry.bookings = bookings;
    entry.signature = signature;
    picker.redraw();
    return true;
}
