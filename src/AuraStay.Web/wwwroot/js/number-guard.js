/*
 * Guardia del signo en los campos <input type="number">.
 *
 * Es solo comodidad, igual que input-guard.js: evita que se vea entrar un
 * carácter que el servidor va a recortar de todas formas. La autoridad siguen
 * siendo los recortes en C# (Math.Clamp en cada manejador), que vuelven a
 * limitar todo lo que llega. Nada de esto es una medida de seguridad: se puede
 * desactivar el JS o mandar la peticion a mano.
 *
 * Por que hace falta: `min="0"` en el HTML NO impide teclear. Solo marca el
 * campo como :invalid, y la validacion nativa no se consulta porque estos
 * formularios no se envian por HTTP. El navegador deja escribir «-1» tal cual.
 *
 * Por que un listener en `document` y no uno por campo: Blazor re-renderiza a
 * menudo y reemplaza elementos. Un listener por elemento habria que volver a
 * engancharlo —que es lo que input-guard.js resuelve con un WeakMap, porque
 * ahi hace falta el cursor—. Aqui basta con escuchar en fase de captura: cubre
 * los once campos que hay hoy y cualquiera que se añada mañana, sin tocar ni
 * un componente.
 */
(() => {
    'use strict';

    // El `-` hace negativo el valor. La `e`/`E` tambien: «1e-3» es un numero
    // negativo escrito sin signo, y pasaria un filtro que solo mire el menos.
    // El `+` no aporta nada y confunde al leer el campo.
    const forbidden = /[-+eE]/;

    /**
     * El suelo declarado por el campo, o `null` si no declara ninguno.
     *
     * El `min` del HTML es la fuente: ya dice, campo por campo, cual es el
     * valor mas bajo que ese dato admite. No hay una segunda lista aqui que
     * mantener en pie —seria otro sitio donde olvidarse de actualizar algo—.
     */
    function floorOf(target) {
        if (!(target instanceof HTMLInputElement) || target.type !== 'number') {
            return null;
        }

        const min = target.getAttribute('min');
        if (min === null) {
            return null;
        }

        const floor = Number.parseFloat(min);
        return Number.isFinite(floor) ? floor : null;
    }

    /**
     * ¿Es un campo numerico que no admite negativos?
     *
     * Se exige que el `min` este puesto y sea >= 0 en vez de bloquear el signo
     * en todo campo numerico: el dia que haya uno que si admita negativos
     * —un ajuste de saldo, una correccion contable— seguira funcionando solo
     * por no declarar `min`, o por declararlo negativo.
     */
    function blocksSign(target) {
        const floor = floorOf(target);
        return floor !== null && floor >= 0;
    }

    // Teclado. Se ataja aqui y no solo en `beforeinput` porque el campo
    // numerico de algunos navegadores acepta el signo sin emitir `beforeinput`
    // con dato: lo trata como parte del formato del numero, no como texto.
    document.addEventListener('keydown', event => {
        if (!forbidden.test(event.key) || event.key.length !== 1) {
            return;
        }

        // Ctrl+E y compañia son atajos, no escritura.
        if (event.ctrlKey || event.metaKey || event.altKey) {
            return;
        }

        if (blocksSign(event.target)) {
            event.preventDefault();
        }
    }, true);

    // Pegado y cualquier otra insercion. `data` trae el caracter tecleado; en
    // un pegado viene vacio y el texto esta en `dataTransfer`.
    document.addEventListener('beforeinput', event => {
        if (!blocksSign(event.target)) {
            return;
        }

        const data = event.data ?? event.dataTransfer?.getData('text') ?? '';

        if (data && forbidden.test(data)) {
            event.preventDefault();
        }
    }, true);

    /*
     * El cero, solo donde el campo no lo admite.
     *
     * No se bloquea la TECLA cero: haria imposible escribir «10», «20» o
     * «100». Lo que se borra es el campo cuando lo que hay escrito VALE cero
     * —«0», «00», «0.0»— y su `min` es 1 o mas. Asi:
     *
     *   · teclear «0» en el minimo de noches deja el campo vacio al momento;
     *   · teclear «1» y luego «0» da «10», porque ahi el valor no es cero.
     *
     * Se hace en `input` y no en `beforeinput` porque en un campo numerico no
     * se puede saber con fiabilidad donde esta el cursor: `selectionStart` no
     * aplica a `type="number"` —devuelve null en unos navegadores y lanza en
     * otros— y sin eso no se puede calcular como quedaria el texto. Despues
     * de la pulsacion no hace falta calcular nada: el valor ya esta ahi.
     *
     * Vaciar y no reponer el minimo es deliberado: poner un 1 automatico
     * mientras se teclea impediria escribir «10». El suelo lo aplica C# al
     * salir del campo, y el campo se repinta con el valor que quedo.
     */
    document.addEventListener('input', event => {
        const floor = floorOf(event.target);

        if (floor === null || floor < 1) {
            return;     // el cero es un valor legitimo en este campo
        }

        const raw = event.target.value;

        if (raw !== '' && Number.parseFloat(raw) === 0) {
            event.target.value = '';
        }
    }, true);
})();
