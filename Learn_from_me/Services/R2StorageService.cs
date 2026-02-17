using Amazon.S3;
using Amazon.S3.Model;

namespace OvensHug.Services;

/// <summary>
/// Interface for Cloudflare R2 storage operations.
/// </summary>
public interface IR2StorageService
{
    /// <summary>
    /// Uploads an image to R2 storage.
    /// </summary>
    /// <param name="imageStream">The image stream to upload.</param>
    /// <param name="objectKey">The unique object key (path) in the bucket.</param>
    /// <param name="contentType">The MIME content type of the image.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The object key on success.</returns>
    Task<string> UploadImageAsync(Stream imageStream, string objectKey, string contentType, CancellationToken ct = default);

    /// <summary>
    /// Deletes an image from R2 storage.
    /// </summary>
    /// <param name="objectKey">The object key to delete.</param>
    /// <param name="ct">Cancellation token.</param>
    Task DeleteImageAsync(string objectKey, CancellationToken ct = default);

    /// <summary>
    /// Checks if an object exists in R2 storage.
    /// </summary>
    /// <param name="objectKey">The object key to check.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if the object exists, false otherwise.</returns>
    Task<bool> ExistsAsync(string objectKey, CancellationToken ct = default);
}

/// <summary>
/// Cloudflare R2 storage service using S3-compatible API.
/// </summary>
public class R2StorageService : IR2StorageService, IDisposable
{
    private readonly IAmazonS3 _s3Client;
    private readonly string _bucketName;
    private readonly ILogger<R2StorageService> _logger;
    private bool _disposed;

    public R2StorageService(IConfiguration configuration, ILogger<R2StorageService> logger)
    {
        _logger = logger;

        var serviceUrl = configuration["R2:ServiceUrl"]
            ?? throw new InvalidOperationException("R2:ServiceUrl configuration is required.");
        var accessKeyId = configuration["R2:AccessKeyId"]
            ?? throw new InvalidOperationException("R2:AccessKeyId configuration is required.");
        var secretAccessKey = configuration["R2:SecretAccessKey"]
            ?? throw new InvalidOperationException("R2:SecretAccessKey configuration is required.");

        _bucketName = configuration["R2:BucketName"] ?? "ovenshug-images";

        var config = new AmazonS3Config
        {
            ServiceURL = serviceUrl,
            ForcePathStyle = true,
            AuthenticationRegion = "auto"
        };

        _s3Client = new AmazonS3Client(accessKeyId, secretAccessKey, config);

        _logger.LogInformation("R2StorageService initialized with bucket: {BucketName}", _bucketName);
    }

    /// <inheritdoc />
    public async Task<string> UploadImageAsync(Stream imageStream, string objectKey, string contentType, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(imageStream);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        try
        {
            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = objectKey,
                InputStream = imageStream,
                ContentType = contentType,
                DisablePayloadSigning = true,
                DisableDefaultChecksumValidation = true
            };

            var response = await _s3Client.PutObjectAsync(request, ct);

            _logger.LogInformation("Successfully uploaded image to R2: {ObjectKey}", objectKey);

            return objectKey;
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(ex, "Failed to upload image to R2: {ObjectKey}. Error: {ErrorCode}", objectKey, ex.ErrorCode);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task DeleteImageAsync(string objectKey, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        try
        {
            var request = new DeleteObjectRequest
            {
                BucketName = _bucketName,
                Key = objectKey
            };

            await _s3Client.DeleteObjectAsync(request, ct);

            _logger.LogInformation("Successfully deleted image from R2: {ObjectKey}", objectKey);
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(ex, "Failed to delete image from R2: {ObjectKey}. Error: {ErrorCode}", objectKey, ex.ErrorCode);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string objectKey, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        try
        {
            var request = new GetObjectMetadataRequest
            {
                BucketName = _bucketName,
                Key = objectKey
            };

            await _s3Client.GetObjectMetadataAsync(request, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(ex, "Failed to check if image exists in R2: {ObjectKey}. Error: {ErrorCode}", objectKey, ex.ErrorCode);
            throw;
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _s3Client.Dispose();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}
