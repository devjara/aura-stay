using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Common.Images;

/// <summary>
/// La cuenta de Cloudinary: la URL <c>cloudinary://clave:secreto@nube</c> y la
/// carpeta raíz del ambiente, para que dev, UAT y producción no se mezclen.
/// </summary>
public sealed class CloudinaryOptions
{
    public const string Section = "Cloudinary";

    public string? Url { get; set; }
    public string Folder { get; set; } = "aurastay";
}

/// <summary>Quién puede ver una imagen: cualquiera con la URL, o solo con un enlace firmado que caduca.</summary>
public enum ImageAccess
{
    Public,
    Private
}

/// <summary>La referencia de una imagen subida, lo único que se guarda en la base.</summary>
public sealed record StoredImage(string PublicId, long Version);

/// <summary>Una imagen que no se pudo subir, con el mensaje para el usuario.</summary>
public sealed class ImageStoreException(string message) : Exception(message);

/// <summary>
/// Dónde viven las imágenes del sistema. En la base solo queda su referencia.
/// </summary>
public interface IImageStore
{
    bool IsConfigured { get; }

    /// <summary>Sube la imagen bajo la carpeta de la propiedad y del área. Falla con <see cref="ImageStoreException"/>.</summary>
    Task<StoredImage> UploadAsync(byte[] content, Guid propertyId, string area, ImageAccess access, CancellationToken ct = default);

    /// <summary>Borra la imagen. Nunca falla: si no puede, lo deja en el log y la imagen queda huérfana.</summary>
    Task DeleteAsync(string publicId, ImageAccess access, CancellationToken ct = default);

    /// <summary>La URL pública, con el formato y la calidad que mejor le vayan al navegador.</summary>
    string PublicUrl(string publicId, long version);

    /// <summary>Un enlace a una imagen privada que deja de funcionar pasado <paramref name="lifetime"/>.</summary>
    string PrivateUrl(string publicId, string contentType, TimeSpan lifetime);

    /// <summary>Los bytes originales de una imagen pública, para usarla en el servidor.</summary>
    Task<byte[]?> DownloadAsync(string publicId, long version, CancellationToken ct = default);

    /// <summary>La imagen en JPEG sobre fondo blanco, sin pasar de <paramref name="maxSide"/> píxeles por lado.</summary>
    Task<byte[]?> DownloadJpegAsync(string publicId, long version, int maxSide, CancellationToken ct = default);
}

/// <summary>Las imágenes en Cloudinary.</summary>
public sealed class CloudinaryImageStore : IImageStore
{
    public const string HttpClientName = "cloudinary";
    public const string NotConfiguredMessage = "Este servidor no tiene configurado dónde guardar imágenes. Avisa a soporte.";
    public const string UploadFailedMessage = "No se pudo subir la imagen. Vuelve a intentarlo.";

    private readonly Cloudinary? _cloudinary;
    private readonly string _folder;
    private readonly IHttpClientFactory _http;
    private readonly TimeProvider _clock;
    private readonly ILogger<CloudinaryImageStore> _log;

    public CloudinaryImageStore(IOptions<CloudinaryOptions> options, IHttpClientFactory http, TimeProvider clock, ILogger<CloudinaryImageStore> log)
    {
        _http = http;
        _clock = clock;
        _log = log;
        _folder = options.Value.Folder.Trim('/');

        if (!string.IsNullOrWhiteSpace(options.Value.Url))
        {
            _cloudinary = new Cloudinary(options.Value.Url);
            _cloudinary.Api.Secure = true;
        }
    }

    public bool IsConfigured => _cloudinary is not null;

    public async Task<StoredImage> UploadAsync(byte[] content, Guid propertyId, string area, ImageAccess access, CancellationToken ct = default)
    {
        if (_cloudinary is null) throw new ImageStoreException(NotConfiguredMessage);

        var publicId = $"{_folder}/{propertyId:N}/{area}/{Guid.CreateVersion7():N}";
        ImageUploadResult result;
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            result = await _cloudinary.UploadAsync(new ImageUploadParams
            {
                File = new FileDescription(publicId, stream),
                PublicId = publicId,
                Type = TypeOf(access),
                Overwrite = false,
                UseFilename = false,
                UniqueFilename = false
            }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError(ex, "Cloudinary no respondió al subir una imagen de {Area} de la propiedad {PropertyId}.", area, propertyId);
            throw new ImageStoreException(UploadFailedMessage);
        }

        if (result.Error is not null || !long.TryParse(result.Version, out var version))
        {
            _log.LogError("Cloudinary rechazó una imagen de {Area} de la propiedad {PropertyId}: {Error}", area, propertyId, result.Error?.Message);
            throw new ImageStoreException(UploadFailedMessage);
        }

        return new StoredImage(result.PublicId, version);
    }

    public async Task DeleteAsync(string publicId, ImageAccess access, CancellationToken ct = default)
    {
        if (_cloudinary is null)
        {
            _log.LogWarning("La imagen {PublicId} queda en Cloudinary: el servidor no tiene la cuenta configurada.", publicId);
            return;
        }

        try
        {
            var result = await _cloudinary.DestroyAsync(new DeletionParams(publicId) { Type = TypeOf(access), Invalidate = true });
            if (result.Error is not null || result.Result is not ("ok" or "not found"))
                _log.LogWarning("Cloudinary no borró la imagen {PublicId}: {Error}", publicId, result.Error?.Message ?? result.Result);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Cloudinary no borró la imagen {PublicId}; queda huérfana.", publicId);
        }
    }

    public string PublicUrl(string publicId, long version) =>
        _cloudinary?.Api.UrlImgUp
            .Transform(new Transformation().FetchFormat("auto").Quality("auto"))
            .Version(version.ToString())
            .BuildUrl(publicId) ?? "";

    public string PrivateUrl(string publicId, string contentType, TimeSpan lifetime) =>
        _cloudinary?.DownloadPrivate(publicId, attachment: false, format: Extension(contentType), type: "private",
            expiresAt: _clock.GetUtcNow().Add(lifetime).ToUnixTimeSeconds()) ?? "";

    public Task<byte[]?> DownloadAsync(string publicId, long version, CancellationToken ct = default) => GetAsync(publicId, version, null, ct);

    public Task<byte[]?> DownloadJpegAsync(string publicId, long version, int maxSide, CancellationToken ct = default) =>
        GetAsync(publicId, version, new Transformation().Width(maxSide).Height(maxSide).Crop("limit").Background("white").FetchFormat("jpg").Quality(90), ct);

    private async Task<byte[]?> GetAsync(string publicId, long version, Transformation? transformation, CancellationToken ct)
    {
        if (_cloudinary is null) return null;

        var source = _cloudinary.Api.UrlImgUp.Version(version.ToString());
        var url = (transformation is null ? source : source.Transform(transformation)).BuildUrl(publicId);
        using var response = await _http.CreateClient(HttpClientName).GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            _log.LogWarning("Cloudinary respondió {Status} al pedir la imagen {PublicId}.", (int)response.StatusCode, publicId);
            return null;
        }
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    private static string TypeOf(ImageAccess access) => access == ImageAccess.Private ? "private" : "upload";

    private static string Extension(string contentType) => contentType switch
    {
        "image/png" => "png",
        "image/jpeg" => "jpg",
        "image/webp" => "webp",
        "image/svg+xml" => "svg",
        _ => ""
    };
}
