# Common/Documents · notas técnicas

Notas técnicas del código.

## Código

Un documento se dibuja una vez en un `Sheet` y se escribe en dos formatos: `PdfWriter` para descargarlo y `SvgWriter` para enseñarlo.

### [`Common/Documents/PdfWriter.cs`](../../../src/AuraStay.Web/Common/Documents/PdfWriter.cs)

Escribe PDF sin biblioteca. Se miraron dos el 31 de diciembre de 2026: PDFsharp 6.5 es AGPL, que obliga a abrir el código, y QuestPDF pesa 50 MB y tiene licencia propia.

- **Letra:** Helvetica, que todo lector de PDF ya trae. No hay fuentes que instalar en el contenedor.
- **Alfabeto:** el occidental (Windows-1252). Cubre español, portugués, francés y alemán; lo demás sale como `?`. Un nombre en cirílico o en chino necesitaría incrustar una fuente.

### [`Common/Documents/Helvetica.cs`](../../../src/AuraStay.Web/Common/Documents/Helvetica.cs)

Las tablas son las anchuras de Helvetica, de la 32 a la 126. Sirven para alinear y partir renglones.

### [`Common/Documents/SheetJpeg.cs`](../../../src/AuraStay.Web/Common/Documents/SheetJpeg.cs)

Un PDF lleva un JPEG tal cual, sin abrirlo. Un PNG habría que decodificarlo, así que el logo se le pide a Cloudinary en JPEG con fondo blanco (`IImageStore.DownloadJpegAsync`). Un logo viejo que siga en la base en PNG sale con las iniciales.

### [`Common/Documents/SvgWriter.cs`](../../../src/AuraStay.Web/Common/Documents/SvgWriter.cs)

El SVG entra en la página como `MarkupString`: todo texto se escapa aquí.

## Pruebas

`SheetTests`: que el índice del PDF apunte a cada objeto, que el SVG escape lo que escribe la gente, que el logo no se estire, que el texto largo se parta y que los acentos midan bien. `InvoiceSheetTests` recorre de 1 a 60 conceptos para que nada se encime.
