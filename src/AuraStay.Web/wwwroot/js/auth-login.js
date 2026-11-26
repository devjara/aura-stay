// Comodidades de la vista de login. Nada de esto es seguridad: el servidor
// valida, frena y autentica por su cuenta, y la página funciona entera sin
// este archivo (el enlace de recuperación lleva `?modo=recuperar` y el botón
// de enviar no depende del spinner).
//
// En fichero aparte y no en línea para no necesitar `script-src 'unsafe-inline'`
// el día que se ponga una CSP.
(function () {
    'use strict';

    // ── Mostrar u ocultar la contraseña ──
    document.querySelectorAll('[data-auth-reveal]').forEach(function (group) {
        var input = group.querySelector('input');
        var button = group.querySelector('[data-auth-reveal-toggle]');
        var icon = group.querySelector('[data-auth-reveal-icon]');

        if (!input || !button || !icon) return;

        button.addEventListener('click', function () {
            var hidden = input.type === 'password';

            input.type = hidden ? 'text' : 'password';
            icon.className = hidden ? 'ri-eye-off-line' : 'ri-eye-line';
            button.setAttribute('aria-pressed', hidden ? 'true' : 'false');

            // El foco vuelve al campo para no perder el sitio al teclear.
            input.focus();
        });
    });

    // ── Alternar acceso / recuperación sin recargar ──
    var stages = {
        signin: document.getElementById('auth-signin'),
        recover: document.getElementById('auth-recover')
    };

    document.querySelectorAll('[data-auth-show]').forEach(function (link) {
        link.addEventListener('click', function (event) {
            var target = link.getAttribute('data-auth-show');

            if (!stages.signin || !stages.recover || !stages[target]) return;

            event.preventDefault();

            stages.signin.classList.toggle('d-none', target !== 'signin');
            stages.recover.classList.toggle('d-none', target !== 'recover');

            var first = stages[target].querySelector('input:not([type=hidden])');
            if (first) first.focus();
        });
    });

    // ── Spinner durante el envío ──
    document.querySelectorAll('form').forEach(function (form) {
        form.addEventListener('submit', function () {
            var button = form.querySelector('[data-auth-submit]');
            if (!button) return;

            // El navegador no envía el valor de un botón deshabilitado, pero
            // este formulario no depende del nombre del botón, así que se
            // puede desactivar sin romper el POST. Evita el doble envío.
            button.disabled = true;

            var idle = button.querySelector('[data-auth-submit-idle]');
            var busy = button.querySelector('[data-auth-submit-busy]');

            if (idle) idle.classList.add('d-none');
            if (busy) busy.classList.remove('d-none');
        });
    });
})();
