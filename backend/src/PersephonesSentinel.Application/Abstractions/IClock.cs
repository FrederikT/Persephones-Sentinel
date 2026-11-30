namespace PersephonesSentinel.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
