const previews = new WeakMap();

export function fit(frame, expand = true) {
    if (!frame || frame.dataset.fitted) return;
    frame.dataset.fitted = 'true';
    const size = () => {
        const mail = frame.contentDocument?.getElementById('mail');
        if (expand && mail && frame.offsetWidth) frame.style.height = `${mail.offsetHeight}px`;
    };
    let watcher;
    const watch = () => {
        watcher?.disconnect();
        const mail = frame.contentDocument?.getElementById('mail');
        if (!mail) return;
        frame.contentDocument.documentElement.style.overflow = expand ? 'hidden' : 'auto';
        watcher = new ResizeObserver(size);
        watcher.observe(mail);
        size();
    };
    frame.addEventListener('load', watch);
    const frameWatcher = new ResizeObserver(size);
    frameWatcher.observe(frame);
    previews.set(frame, () => {
        watcher?.disconnect();
        frameWatcher.disconnect();
        frame.removeEventListener('load', watch);
        delete frame.dataset.fitted;
    });
    watch();
}

export function release(frame) {
    previews.get(frame)?.();
    previews.delete(frame);
}
