using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces;

public interface IRecoveryOptionRepository
{
    Task<RecoveryOptions?> GetByIdAsync(Guid id);
}
