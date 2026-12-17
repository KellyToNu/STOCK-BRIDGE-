namespace StockBridge.Services;

/// <summary>Lưu file tải lên vào wwwroot/uploads/{folder}. Chỉ nhận ảnh và PDF, tối đa 5 MB.</summary>
public class FileStorage
{
    private static readonly string[] Allowed = { ".jpg", ".jpeg", ".png", ".webp", ".pdf" };
    private const long MaxBytes = 5 * 1024 * 1024;
    private readonly IWebHostEnvironment _env;

    public FileStorage(IWebHostEnvironment env) => _env = env;

    public static string? Validate(IFormFile? file)
    {
        if (file == null || file.Length == 0) return "Chưa chọn file.";
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!Allowed.Contains(ext)) return "Chỉ nhận file JPG, PNG, WEBP hoặc PDF.";
        if (file.Length > MaxBytes) return "File vượt quá 5 MB.";
        return null;
    }

    public static bool IsImage(string path) =>
        new[] { ".jpg", ".jpeg", ".png", ".webp", ".svg" }.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <returns>Đường dẫn web, VD: /uploads/lots/abc.jpg</returns>
    public async Task<string> SaveAsync(IFormFile file, string folder)
    {
        var error = Validate(file);
        if (error != null) throw new InvalidOperationException(error);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var dir = Path.Combine(_env.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);
        var name = $"{Guid.NewGuid():N}{ext}";
        await using var stream = File.Create(Path.Combine(dir, name));
        await file.CopyToAsync(stream);
        return $"/uploads/{folder}/{name}";
    }
}
