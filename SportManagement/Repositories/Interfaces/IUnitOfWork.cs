using System.Data;

namespace SportManagement.Repositories.Interfaces
{
    public interface IUnitOfWork
    {
        Task ExecuteInTransactionAsync(Func<Task> action, IsolationLevel? isolationLevel = null);
        Task<T> ExecuteInTransactionAsync<T>(
            Func<Task<T>> action, IsolationLevel? isolationLevel = null);
    }
}
