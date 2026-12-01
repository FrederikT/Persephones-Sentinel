namespace PersephonesSentinel.Domain.Exceptions;

public sealed class DomainValidationException : Exception
{
    public DomainValidationException(string message) : base(message)
    {
    }
}

public sealed class EntityNotFoundException : Exception
{
    public EntityNotFoundException(string entityName, Guid id)
        : base($"{entityName} mit ID '{id}' wurde nicht gefunden.")
    {
    }

    public EntityNotFoundException(string entityName, string key)
        : base($"{entityName} '{key}' wurde nicht gefunden.")
    {
    }
}
