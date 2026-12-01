using Microsoft.EntityFrameworkCore;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class UserAccountRepository : IUserAccountRepository
{
    private readonly SentinelDbContext _dbContext;

    public UserAccountRepository(SentinelDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<int> CountAsync(CancellationToken cancellationToken) =>
        _dbContext.UserAccounts.CountAsync(cancellationToken);

    public Task<UserAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken) =>
        _dbContext.UserAccounts.FirstOrDefaultAsync(u => u.Username == normalizedUsername, cancellationToken);

    public Task<UserAccount?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.UserAccounts.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task AddAsync(UserAccount account, CancellationToken cancellationToken) =>
        await _dbContext.UserAccounts.AddAsync(account, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
