namespace SportManagement.Services.Interfaces
{
    public interface IFileStorage
    {
        Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken = default);
        Task DeleteAsync(string? url, CancellationToken cancellationToken = default);
    }
}
