using PersephonesSentinel.Application.Abstractions;

namespace PersephonesSentinel.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
