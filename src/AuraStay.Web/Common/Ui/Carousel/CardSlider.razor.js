const sliders = new WeakMap();

export function connect(root) {
    if (!root || sliders.has(root)) return;
    const track = root.querySelector('.card-slider__track');
    const nav = root.querySelector('.card-slider__nav');
    const [previous, next] = nav.querySelectorAll('button');
    const update = () => {
        const room = track.scrollWidth - track.clientWidth;
        nav.hidden = room <= 2;
        previous.disabled = track.scrollLeft <= 2;
        next.disabled = track.scrollLeft >= room - 2;
    };
    const move = event => {
        const button = event.target.closest('button');
        if (!button) return;
        const calm = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        track.scrollBy({ left: Number(button.dataset.step) * track.clientWidth, behavior: calm ? 'auto' : 'smooth' });
    };
    const sizes = new ResizeObserver(update);
    const cards = new MutationObserver(update);
    sizes.observe(track);
    cards.observe(track, { childList: true });
    track.addEventListener('scroll', update, { passive: true });
    nav.addEventListener('click', move);
    sliders.set(root, () => {
        sizes.disconnect();
        cards.disconnect();
        track.removeEventListener('scroll', update);
        nav.removeEventListener('click', move);
    });
    update();
}

export function disconnect(root) {
    if (!root) return;
    sliders.get(root)?.();
    sliders.delete(root);
}
