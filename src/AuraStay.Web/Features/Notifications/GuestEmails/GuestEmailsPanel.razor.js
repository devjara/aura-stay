export function fit(frame) {
    if (!frame || frame.dataset.fitted) return;
    frame.dataset.fitted = 'true';
    const size = () => {
        const mail = frame.contentDocument?.getElementById('mail');
        if (mail && frame.offsetWidth) frame.style.height = `${mail.offsetHeight}px`;
    };
    let watcher;
    const watch = () => {
        watcher?.disconnect();
        const mail = frame.contentDocument?.getElementById('mail');
        if (!mail) return;
        frame.contentDocument.documentElement.style.overflow = 'hidden';
        watcher = new ResizeObserver(size);
        watcher.observe(mail);
        size();
    };
    frame.addEventListener('load', watch);
    new ResizeObserver(size).observe(frame);
    watch();
}
