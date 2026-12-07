using SportManagement.Data;
using Microsoft.EntityFrameworkCore;
using SportManagement.Repositories.Interfaces;
using System.Data;

namespace SportManagement.Repositories.Implements
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly AppDbContext _context;
        private readonly ILogger<UnitOfWork> _logger;

        public UnitOfWork(AppDbContext context, ILogger<UnitOfWork> logger)
        {
            _context = context;
            _logger = logger;
        }

        public Task ExecuteInTransactionAsync(Func<Task> action, IsolationLevel? isolationLevel = null)
        {
            ArgumentNullException.ThrowIfNull(action);

            return ExecuteInTransactionAsync<bool>(async () =>
            {
                await action();
                return true;
            }, isolationLevel);
        }

        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<Task<T>> action, IsolationLevel? isolationLevel = null)
        {
            ArgumentNullException.ThrowIfNull(action);

            // Already inside an outer transaction: reuse it
            if (_context.Database.CurrentTransaction != null)
                return await action();

            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync<UnitOfWork, T>(this, async (_, _, cancellationToken) =>
            {
                await using var transaction = isolationLevel.HasValue
                    ? await _context.Database.BeginTransactionAsync(isolationLevel.Value, cancellationToken)
                    : await _context.Database.BeginTransactionAsync(cancellationToken);

                try
                {
                    var result = await action();
                    await transaction.CommitAsync(cancellationToken);
                    return result;
                }
                catch
                {
                    try
                    {
                        await transaction.RollbackAsync(cancellationToken);
                    }
                    catch (Exception rollbackException)
                    {
                        _logger.LogError(rollbackException, "Database transaction rollback failed.");
                    }

                    // Detach entities left half-modified in memory so a later SaveChanges
                    // (for example writing a refund record) does not accidentally persist rolled-back changes.
                    _context.ChangeTracker.Clear();
                    throw;
                }
            }, null, CancellationToken.None);
        }
    }
}
