// Dos ayudas compartidas: imprimir un trozo de la página y bajar un CSV.
//
// Viven en JS porque las dos son cosas que solo el navegador puede hacer:
// abrir el diálogo de impresión y escribir un fichero en la carpeta de
// descargas. Nada de esto guarda datos: el servidor ya tiene lo que haga falta.
//
// Nació en Pagos para el recibo y hoy lo usa también Reportes, para la hoja
// de recepción y para la pestaña que esté a la vista. Por eso el selector ya
// no nombra al recibo: el elemento se marca con un atributo y la regla de
// impresión apunta al atributo, así que sirve para cualquier id sin tocar
// este fichero otra vez.

(function () {
    'use strict';

    const PRINT_STYLE_ID = 'aurastay-print-style';
    const PRINT_MARK = 'aurastay-printing';
    const PRINT_ATTR = 'data-aurastay-print';

    // La regla se inyecta una sola vez y se queda: es inerte mientras nadie
    // ponga la clase en <html>, y volver a crearla en cada impresión
    // acumularía nodos <style> en el head.
    function ensurePrintStyle() {
        if (document.getElementById(PRINT_STYLE_ID)) return;

        const style = document.createElement('style');
        style.id = PRINT_STYLE_ID;

        // Se oculta todo y se vuelve a enseñar solo la rama marcada. Clonar
        // el nodo a una ventana nueva sería lo otro, pero los bloqueadores de
        // ventanas emergentes la paran sin avisar y el usuario solo ve que el
        // botón no hace nada.
        style.textContent = [
            '@media print {',
            '  html.' + PRINT_MARK + ' body * { visibility: hidden; }',
            '  html.' + PRINT_MARK + ' [' + PRINT_ATTR + '],',
            '  html.' + PRINT_MARK + ' [' + PRINT_ATTR + '] * { visibility: visible; }',
            '  html.' + PRINT_MARK + ' [' + PRINT_ATTR + '] {',
            '    position: absolute; inset: 0 auto auto 0; width: 100%;',
            '    border: 0; box-shadow: none;',
            '  }',
            '  html.' + PRINT_MARK + ' .modal-backdrop { display: none !important; }',
            '  html.' + PRINT_MARK + ' [' + PRINT_ATTR + '] .modal-footer,',
            '  html.' + PRINT_MARK + ' [' + PRINT_ATTR + '] .btn-close { display: none !important; }',
            '}'
        ].join('\n');

        document.head.appendChild(style);
    }

    window.auraStayPrint = function (elementId) {
        const target = document.getElementById(elementId);
        if (!target) return;

        ensurePrintStyle();
        target.setAttribute(PRINT_ATTR, '');
        document.documentElement.classList.add(PRINT_MARK);

        try {
            window.print();
        } finally {
            // En un finally: si print() lanza, la marca y el atributo tienen
            // que irse igual o la pantalla se queda a medio ocultar hasta
            // recargar.
            document.documentElement.classList.remove(PRINT_MARK);
            target.removeAttribute(PRINT_ATTR);
        }
    };

    // Baja un fichero binario que armó el servidor (hoy, un .xlsx).
    //
    // Viaja en base64 porque el puente de Blazor Server transporta JSON, y
    // un byte[] de C# llega aquí como cadena igualmente; pedirla ya
    // codificada evita que el navegador tenga que adivinar la codificación y
    // rompa el ZIP del xlsx, que es lo que pasa si se trata como texto.
    window.auraStayDownloadBytes = function (filename, base64, mimeType) {
        const binary = atob(base64);
        const bytes = new Uint8Array(binary.length);

        for (let i = 0; i < binary.length; i++) {
            bytes[i] = binary.charCodeAt(i);
        }

        saveBlob(new Blob([bytes], { type: mimeType }), filename);
    };

    function saveBlob(blob, filename) {
        const url = URL.createObjectURL(blob);

        const link = document.createElement('a');
        link.href = url;
        link.download = filename;
        document.body.appendChild(link);
        link.click();
        link.remove();

        // Sin revoke el blob se queda en memoria hasta que se cierre la
        // pestaña, y estas pantallas se exportan muchas veces seguidas.
        URL.revokeObjectURL(url);
    }

    window.auraStayDownloadCsv = function (filename, content) {
        // El BOM no es decorativo: sin él Excel abre el CSV en la codificación
        // del sistema y los acentos de «Cabaña» y «Anticipo» salen rotos, que
        // es justo donde se nota en un reporte en español.
        saveBlob(new Blob(['﻿' + content], { type: 'text/csv;charset=utf-8;' }), filename);
    };
})();

/**
 * Copia texto al portapapeles y dice si pudo.
 *
 * Devuelve un booleano en vez de lanzar: el navegador niega el portapapeles
 * sin avisar en contextos no seguros y cuando la pestaña no tiene el foco, y
 * un botón que dice «Copiado» sobre un portapapeles vacío es peor que uno que
 * admite que no pudo. La vista enseña entonces el enlace para copiarlo a mano.
 *
 * El respaldo con execCommand es para http:// en red local, donde
 * navigator.clipboard no existe: el panel se abre así en los equipos de
 * recepción.
 */
window.auraStayCopyText = async function (text) {
    try {
        if (navigator.clipboard && window.isSecureContext) {
            await navigator.clipboard.writeText(text);
            return true;
        }
    } catch {
        // Cae al respaldo de abajo.
    }

    try {
        const area = document.createElement('textarea');
        area.value = text;
        area.setAttribute('readonly', '');
        area.style.position = 'fixed';
        area.style.opacity = '0';
        document.body.appendChild(area);
        area.select();

        const ok = document.execCommand('copy');
        document.body.removeChild(area);

        return ok;
    } catch {
        return false;
    }
};
