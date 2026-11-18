using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SportManagement.Data;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;
// Quản lý transaction của database.
// Nhiều thao tác phải thành công hoặc thất bại cùng nhau, ví dụ: tạo booking + thêm slot + thêm dịch vụ + nhả hold, hoặc payment thành công + xác nhận booking.
// UnitOfWork cho phép bọc các bước đó trong một transaction: lỗi giữa chừng thì rollback toàn bộ, không để lại dữ liệu nửa vời. Nó hỗ trợ lồng nhau (ví dụ PaymentService mở transaction rồi gọi BookingService cũng dùng transaction),
// và mức cô lập Serializable để giảm đặt trùng sân.
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IDbContextTransaction? _transaction;
    private int _depth;
    private bool _rollbackOnly;

    public UnitOfWork(AppDbContext context) => _context = context;
    public bool HasActiveTransaction => _transaction is not null;

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null)
        {
            if (string.Equals(_context.Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal))
                await _context.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE", cancellationToken);
            _transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            _rollbackOnly = false;
        }

        _depth++;
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null || _depth == 0) return;

        _depth--;
        if (_depth > 0) return;

        if (_rollbackOnly)
        {
            await _transaction.RollbackAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
            _rollbackOnly = false;
            await ResetSqlServerIsolationAsync(cancellationToken);
            throw new InvalidOperationException("The transaction was marked for rollback by a nested operation.");
        }

        await _transaction.CommitAsync(cancellationToken);
        await _transaction.DisposeAsync();
        _transaction = null;
        await ResetSqlServerIsolationAsync(cancellationToken);
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null || _depth == 0) return;

        _rollbackOnly = true;
        _depth--;
        if (_depth > 0) return;

        await _transaction.RollbackAsync(cancellationToken);
        await _transaction.DisposeAsync();
        _transaction = null;
        _rollbackOnly = false;
        await ResetSqlServerIsolationAsync(cancellationToken);
    }

    private Task ResetSqlServerIsolationAsync(CancellationToken cancellationToken) =>
        string.Equals(_context.Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal)
            ? _context.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL READ COMMITTED", cancellationToken)
            : Task.CompletedTask;
}
