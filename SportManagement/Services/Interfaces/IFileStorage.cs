namespace SportManagement.Services.Interfaces
{
    // Stores uploaded files and returns the URL they are served at.
    // The local implementation writes under wwwroot/uploads; swap it for Cloudinary/Firebase without touching the services.
    public interface IFileStorage
    {
        Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken = default);

        // Deletes a file this storage created. URLs it did not create (external links, seeded images) are ignored.
        Task DeleteAsync(string? url, CancellationToken cancellationToken = default);
    }
}
