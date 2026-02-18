using Microsoft.AspNetCore.Hosting;

namespace Wexar.Services
{
    public class FileUploadService : IFileUploadService
    {
        private readonly IWebHostEnvironment _env;
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".webp"
        };
        private const long MaxFileSize = 5 * 1024 * 1024;

        public FileUploadService(IWebHostEnvironment env)
        {
            _env = env;
        }

        public async Task<string> UploadAsync(IFormFile file, string subFolder)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("No file provided.");

            if (file.Length > MaxFileSize)
                throw new ArgumentException("File size exceeds 5MB limit.");

            var ext = Path.GetExtension(file.FileName);
            if (!AllowedExtensions.Contains(ext))
                throw new ArgumentException("Invalid file type. Allowed: JPG, PNG, GIF, WEBP.");

            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", subFolder);
            Directory.CreateDirectory(uploadsFolder);

            var fileName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadsFolder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return $"/uploads/{subFolder}/{fileName}";
        }

        public void Delete(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return;

            var fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, filePath.TrimStart('/', '\\')));
            var uploadsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads"));
            if (!fullPath.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase)) return;

            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
    }
}
