using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Exceptions;
using Xunit;

namespace PersephonesSentinel.Domain.Tests;

public sealed class Milestone7DomainTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void UserAccount_NormalizesUsername_AndValidatesConstraints()
    {
        var user = UserAccount.Create("  Admin.User_1 ", "  Hauptkonto  ", "pbkdf2-sha256$310000$salt$hash", BaseUtc);
        Assert.Equal("admin.user_1", user.Username);
        Assert.Equal("Hauptkonto", user.DisplayName);
        Assert.True(user.IsActive);
        Assert.Null(user.LastLoginAtUtc);

        user.RecordLogin(BaseUtc.AddHours(1));
        Assert.Equal(BaseUtc.AddHours(1), user.LastLoginAtUtc);

        user.ChangePasswordHash("pbkdf2-sha256$310000$salt2$hash2", BaseUtc.AddHours(2));
        Assert.Equal("pbkdf2-sha256$310000$salt2$hash2", user.PasswordHash);

        Assert.Throws<DomainValidationException>(() => UserAccount.Create("ab", null, "hash", BaseUtc));
        Assert.Throws<DomainValidationException>(() => UserAccount.Create("bad user!", null, "hash", BaseUtc));
        Assert.Throws<DomainValidationException>(() => UserAccount.Create("valid_user", null, "   ", BaseUtc));
    }
}
