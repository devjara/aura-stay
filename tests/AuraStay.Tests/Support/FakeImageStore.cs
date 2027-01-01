using System.Collections.Concurrent;
using AuraStay.Web.Common.Images;

namespace AuraStay.Tests.Support;

/// <summary>
/// Cloudinary en memoria: guarda lo subido, cuenta lo borrado y puede fallar a propósito.
/// </summary>
public sealed class FakeImageStore : IImageStore
{
    public ConcurrentDictionary<string, (byte[] Content, ImageAccess Access)> Stored { get; } = new();
    public ConcurrentBag<string> Deleted { get; } = [];
    public bool Fails { get; set; }
    public bool IsConfigured => true;

    public Task<StoredImage> UploadAsync(byte[] content, Guid propertyId, string area, ImageAccess access, CancellationToken ct = default)
    {
        if (Fails) throw new ImageStoreException(CloudinaryImageStore.UploadFailedMessage);
        var publicId = $"test/{propertyId:N}/{area}/{Guid.NewGuid():N}";
        Stored[publicId] = (content, access);
        return Task.FromResult(new StoredImage(publicId, 1));
    }

    public Task DeleteAsync(string publicId, ImageAccess access, CancellationToken ct = default)
    {
        Stored.TryRemove(publicId, out _);
        Deleted.Add(publicId);
        return Task.CompletedTask;
    }

    public string PublicUrl(string publicId, long version) => $"https://images.test/v{version}/{publicId}";

    public string PrivateUrl(string publicId, string contentType, TimeSpan lifetime) => $"https://images.test/private/{publicId}?expires={lifetime.TotalSeconds}";

    public Task<byte[]?> DownloadAsync(string publicId, long version, CancellationToken ct = default) =>
        Task.FromResult(Stored.TryGetValue(publicId, out var image) ? image.Content : null);

    public Task<byte[]?> DownloadJpegAsync(string publicId, long version, int maxSide, CancellationToken ct = default) => DownloadAsync(publicId, version, ct);
}
