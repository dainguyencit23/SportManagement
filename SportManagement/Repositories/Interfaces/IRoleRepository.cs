using SportManagement.Models;
namespace SportManagement.Repositories.Interfaces
{
    public interface IRoleRepository
    {
        Task<Roles?> GetByNameAsync(string roleName);
    }
}