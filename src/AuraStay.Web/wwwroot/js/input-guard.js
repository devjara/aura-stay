/*
 * Filtro de entrada en el navegador.
 *
 * Es solo comodidad: evita que el usuario vea entrar un carácter que el
 * servidor va a tirar igualmente. La autoridad es InputSanitizer en C#, que
 * vuelve a limpiar todo lo que llega. Nada de lo que hay aquí es una medida
 * de seguridad: se puede desactivar el JS o mandar la petición a mano.
 *
 * El filtro corre en 'input' y repone el cursor donde estaba, descontando lo
 * que se haya eliminado por delante. Sin eso, escribir en medio de un número
 * ya tecleado mandaría el cursor al final en cada pulsación.
 *
 * No se dispara ningún evento 'change' sintético: Blazor leerá el valor ya
 * limpio cuando el campo pierda el foco, que es cuando le toca.
 */

const filters = {
    // Teléfono: dígitos y nada más.
    digits: value => value.replace(/\D+/g, ''),

    // Nombre: letras de cualquier alfabeto, espacios y puntuación de nombres.
    name: value => value.replace(/[^\p{L}\p{M}\s'’.-]+/gu, ''),

    // Correo: lista blanca, y una sola arroba.
    // Debe coincidir con InputSanitizer.Email en C#, que es quien manda.
    email: value => {
        const kept = value.toLowerCase().replace(/[^a-z0-9.@_+-]+/g, '');
        const at = kept.indexOf('@');

        return at < 0
            ? kept
            : kept.slice(0, at + 1) + kept.slice(at + 1).replace(/@/g, '');
    },

    // Código: alfanumérico en mayúsculas.
    code: value => value.replace(/[^A-Za-z0-9_-]+/g, '').toUpperCase(),

    // Texto libre: solo fuera los invisibles y los controles.
    text: value => value.replace(/[\u0000-\u001F\u007F​-‏‪-‮⁠-⁤⁦-⁩﻿]+/g, '')
};

const attached = new WeakMap();

/**
 * Engancha un filtro a un <input> o <textarea>.
 *
 * Idempotente: volver a llamarlo con el mismo filtro y el mismo límite no
 * hace nada, que es lo que hace falta porque Blazor re-renderiza a menudo.
 * Si cambia alguno de los dos —al elegir otro país el teléfono pasa a admitir
 * otro número de dígitos— se quita el listener viejo antes de poner el nuevo,
 * o se acumularían.
 *
 * @param {HTMLInputElement|HTMLTextAreaElement} element  campo a vigilar
 * @param {string} kind                                   clave de `filters`
 * @param {number} maxLength                              0 = sin límite
 */
export function attach(element, kind, maxLength) {
    if (!element) {
        return;
    }

    const signature = `${kind}:${maxLength}`;
    const previous = attached.get(element);

    if (previous?.signature === signature) {
        return;
    }

    if (previous) {
        element.removeEventListener('input', previous.handler);
        attached.delete(element);
    }

    const filter = filters[kind];
    if (!filter) {
        console.warn(`[input-guard] filtro desconocido: ${kind}`);
        return;
    }

    const handler = () => {
        const before = element.value;
        let after = filter(before);

        if (maxLength > 0 && after.length > maxLength) {
            after = after.slice(0, maxLength);
        }

        if (after === before) {
            return;     // nada que corregir: no tocamos el cursor
        }

        // Cuánto se ha eliminado por delante del cursor.
        const caret = element.selectionStart ?? after.length;
        const removedBefore = filter(before.slice(0, caret)).length;

        element.value = after;

        const position = Math.min(removedBefore, after.length);
        element.setSelectionRange(position, position);
    };

    element.addEventListener('input', handler);
    attached.set(element, { signature, handler });

    // Si el filtro cambió con texto ya escrito (otro país, otro máximo),
    // se aplica de inmediato en vez de esperar a la siguiente pulsación.
    if (element.value) {
        handler();
    }
}

const typed = new WeakMap();

/**
 * Deja escribir solo lo que puede acabar siendo un valor correcto, ej. un RFC.
 *
 * Al escribir o pegar al final se comprueba cada carácter con `prefix`. Al
 * corregir en medio solo se quitan los que no caben en el campo: si se exigiera
 * la posición, borrar una letra se llevaría todo lo que va detrás.
 *
 * @param {HTMLInputElement} element  campo a vigilar
 * @param {string} allowed            un carácter admitido
 * @param {string} prefix             lo escrito, si todavía puede acabar bien
 * @param {number} maxLength          lo más que cabe
 */
export function attachTyping(element, allowed, prefix, maxLength) {
    if (!element) {
        return;
    }

    if (typed.has(element)) {
        element.removeEventListener('input', typed.get(element));
    }

    const isAllowed = new RegExp(allowed);
    const fits = new RegExp(prefix);
    const clean = value => [...value.normalize('NFC').toUpperCase()].filter(c => isAllowed.test(c)).join('');
    let last = clean(element.value);

    const write = (kept, atEnd) => {
        const start = kept.startsWith(last) ? last : '';

        if (!atEnd || last.startsWith(kept) || !fits.test(start)) {
            return kept.slice(0, maxLength);
        }

        return [...kept.slice(start.length)].reduce((text, c) => fits.test(text + c) ? text + c : text, start);
    };

    const handler = () => {
        const before = element.value;
        const caret = element.selectionStart ?? before.length;
        const after = write(clean(before), caret >= before.length);
        last = after;

        if (after !== before) {
            const position = caret >= before.length ? after.length : Math.min(clean(before.slice(0, caret)).length, after.length);
            element.value = after;
            element.setSelectionRange(position, position);
        }
    };

    element.addEventListener('input', handler);
    typed.set(element, handler);
}
