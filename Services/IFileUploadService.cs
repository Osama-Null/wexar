namespace Wexar.Services
{
    public interface IFileUploadService
    {
        Task<string> UploadAsync(IFormFile file, string subFolder);
        void Delete(string filePath);
    }
}
