// El aviso sonoro de la campana del panel.
//
// Son dos notas sintetizadas con WebAudio, no un fichero: así no hay un MP3
// que descargar ni una licencia que revisar, y suena igual en la intranet sin
// internet.
//
// El navegador no deja sonar nada hasta que la persona haya interactuado con
// la pestaña. Por eso el contexto se crea al primer clic o tecla y, si todavía
// está suspendido cuando llega el aviso, se intenta reanudar y si no se puede
// no suena: el contador de la campana sí se ve, que es lo que no se pierde.

const MUTE_KEY = 'aurastay.chime.muted';

let context = null;
let unlocked = false;

function ensureContext() {
    if (context) return context;
    const Ctor = window.AudioContext || window.webkitAudioContext;
    if (!Ctor) return null;
    try {
        context = new Ctor();
    } catch {
        context = null;
    }
    return context;
}

function unlock() {
    if (unlocked) return;
    unlocked = true;
    const ctx = ensureContext();
    if (ctx && ctx.state === 'suspended') ctx.resume().catch(() => { });
}

document.addEventListener('pointerdown', unlock, { once: true, passive: true });
document.addEventListener('keydown', unlock, { once: true });

export function isMuted() {
    try {
        return localStorage.getItem(MUTE_KEY) === '1';
    } catch {
        return false;
    }
}

export function setMuted(muted) {
    try {
        localStorage.setItem(MUTE_KEY, muted ? '1' : '0');
    } catch {
        // Modo privado o almacenamiento bloqueado: el silencio dura la sesión.
    }
    return muted;
}

/// Suena si no está silenciado y el navegador lo permite. Devuelve si sonó.
export function chime() {
    if (isMuted()) return false;

    const ctx = ensureContext();
    if (!ctx) return false;
    if (ctx.state === 'suspended') {
        ctx.resume().catch(() => { });
        if (ctx.state === 'suspended') return false;
    }

    const now = ctx.currentTime;
    const gain = ctx.createGain();
    gain.connect(ctx.destination);

    // Sube y baja en rampa: un corte seco se oye como un chasquido.
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.exponentialRampToValueAtTime(0.18, now + 0.02);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.55);

    [880, 1174.7].forEach((frequency, index) => {
        const oscillator = ctx.createOscillator();
        oscillator.type = 'sine';
        oscillator.frequency.setValueAtTime(frequency, now + index * 0.14);
        oscillator.connect(gain);
        oscillator.start(now + index * 0.14);
        oscillator.stop(now + index * 0.14 + 0.3);
    });

    return true;
}

// «Ver en la campana» del panel de llegadas: abre el menú de la campana.
export function openBell() {
    const toggle = document.getElementById('headerAlerts');
    if (!toggle || !window.bootstrap) return;
    window.bootstrap.Dropdown.getOrCreateInstance(toggle).show();
}
