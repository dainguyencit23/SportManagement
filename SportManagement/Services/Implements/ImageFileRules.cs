namespace SportManagement.Services.Implements
{
    // An uploaded image that passed validation, held in memory (at most MaxBytes).
    public sealed record ValidatedImage(MemoryStream Content, string Extension);

    public static class ImageFileRules
    {
        public const long MaxBytes = 5 * 1024 * 1024;
        public const int MaxFilesPerRequest = 10;
        // Multipart body limit for upload endpoints: every file at max size plus form overhead.
        public const long MaxRequestBytes = MaxBytes * MaxFilesPerRequest + 1024 * 1024;

        public static string AllowedTypesText => "JPG, PNG or WEBP";

        // Checks size and the real file content (magic bytes), not the file name or Content-Type the client sent.
        public static async Task<ValidatedImage> ValidateAsync(IFormFile? file, CancellationToken cancellationToken = default)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Image file is required.");
            if (file.Length > MaxBytes)
                throw new ArgumentException($"Image \"{file.FileName}\" exceeds {MaxBytes / (1024 * 1024)} MB.");

            var buffer = new MemoryStream((int)file.Length);
            await using (var input = file.OpenReadStream())
            {
                await input.CopyToAsync(buffer, cancellationToken);
            }

            var extension = DetectExtension(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
            if (extension == null)
            {
                await buffer.DisposeAsync();
                throw new ArgumentException($"Image \"{file.FileName}\" is not a valid {AllowedTypesText} file.");
            }

            buffer.Position = 0;
            return new ValidatedImage(buffer, extension);
        }

        public static async Task<List<ValidatedImage>> ValidateManyAsync(IReadOnlyCollection<IFormFile>? files, CancellationToken cancellationToken = default)
        {
            if (files == null || files.Count == 0)
                throw new ArgumentException("At least one image file is required.");
            if (files.Count > MaxFilesPerRequest)
                throw new ArgumentException($"You can upload at most {MaxFilesPerRequest} images at once.");

            var result = new List<ValidatedImage>(files.Count);
            try
            {
                foreach (var file in files)
                    result.Add(await ValidateAsync(file, cancellationToken));
                return result;
            }
            catch
            {
                foreach (var image in result)
                    await image.Content.DisposeAsync();
                throw;
            }
        }

        private static string? DetectExtension(ReadOnlySpan<byte> data)
        {
            if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return ".jpg";

            if (data.Length >= 8 &&
                data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 &&
                data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
                return ".png";

            if (data.Length >= 12 &&
                data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F' &&
                data[8] == (byte)'W' && data[9] == (byte)'E' && data[10] == (byte)'B' && data[11] == (byte)'P')
                return ".webp";

            return null;
        }
    }
}
