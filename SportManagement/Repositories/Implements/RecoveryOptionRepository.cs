using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements;

public sealed class RecoveryOptionRepository : IRecoveryOptionRepository
{
    private readonly AppDbContext _context;
    public RecoveryOptionRepository(AppDbContext context) => _context = context;

    public Task<RecoveryOptions?> GetByIdAsync(Guid id) =>
        _context.RecoveryOptions.Include(x => x.Field).Include(x => x.Recovery).FirstOrDefaultAsync(x => x.Id == id);
}
