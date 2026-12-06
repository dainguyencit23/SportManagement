using Microsoft.Extensions.Options;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public sealed class FileStorageOptions
    {
        public const string SectionName = "FileStorage";

        // Folder the files are written to. Empty = <content root>/wwwroot/uploads.
        public string RootPath { get; set; } = string.Empty;

        // URL path the folder is served at.
        public string RequestPath { get; set; } = "/uploads";

        // Optional absolute prefix, e.g. https://api.example.com. Empty = return relative URLs (/uploads/...).
        public string PublicBaseUrl { get; set; } = string.Empty;

        public string ResolveRoot(string contentRootPath)
        {
            var root = string.IsNullOrWhiteSpace(RootPath)
                ? Path.Combine(contentRootPath, "wwwroot", "uploads")
                : Path.Combine(contentRootPath, RootPath);
            return Path.GetFullPath(root);
        }

        public string NormalizedRequestPath => "/" + RequestPath.Trim().Trim('/');
    }

    public sealed class LocalFileStorage : IFileStorage
    {
        private readonly FileStorageOptions _options;
        private readonly string _root;
        private readonly ILogger<LocalFileStorage> _logger;

        public LocalFileStorage(IOptions<FileStorageOptions> options, IWebHostEnvironment environment, ILogger<LocalFileStorage> logger)
        {
            _options = options.Value;
            _root = _options.ResolveRoot(environment.ContentRootPath);
            _logger = logger;
        }

        public async Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(content);
            var safeFolder = SanitizeFolder(folder);
            var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";

            var directory = Path.Combine(_root, safeFolder);
            Directory.CreateDirectory(directory);

            var fullPath = Path.Combine(directory, fileName);
            await using (var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await content.CopyToAsync(output, cancellationToken);
            }

            var relativeUrl = $"{_options.NormalizedRequestPath}/{safeFolder.Replace('\\', '/')}/{fileName}";
            return string.IsNullOrWhiteSpace(_options.PublicBaseUrl)
                ? relativeUrl
                : _options.PublicBaseUrl.TrimEnd('/') + relativeUrl;
        }

        public Task DeleteAsync(string? url, CancellationToken cancellationToken = default)
        {
            var fullPath = TryResolveOwnedPath(url);
            if (fullPath == null)
                return Task.CompletedTask;

            try
            {
                if (File.Exists(fullPath))
                    File.Delete(fullPath);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Could not delete uploaded file {Path}.", fullPath);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Could not delete uploaded file {Path}.", fullPath);
            }

            return Task.CompletedTask;
        }

        private string? TryResolveOwnedPath(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return null;

            var path = url.Trim();
            var baseUrl = _options.PublicBaseUrl.TrimEnd('/');
            if (baseUrl.Length > 0 && path.StartsWith(baseUrl + "/", StringComparison.OrdinalIgnoreCase))
                path = path[baseUrl.Length..];

            var prefix = _options.NormalizedRequestPath + "/";
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return null;

            var relative = Uri.UnescapeDataString(path[prefix.Length..]).Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(_root, relative));

            // Never touch anything outside the uploads folder (e.g. "/uploads/../appsettings.json").
            var rootWithSeparator = _root.EndsWith(Path.DirectorySeparatorChar) ? _root : _root + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) ? fullPath : null;
        }

        private static string SanitizeFolder(string folder)
        {
            var parts = (folder ?? string.Empty)
                .Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0 && p != "." && p != "..")
                .ToList();

            if (parts.Count == 0 || parts.Any(p => p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
                throw new ArgumentException("Invalid storage folder.", nameof(folder));

            return Path.Combine(parts.ToArray());
        }
    }
}
