using PersephonesSentinel.Domain.Enums;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Domain.Entities;

public sealed class NotificationRecord
{
    public const int MaxDeduplicationKeyLength = 160;
    public const int MaxTitleLength = 200;
    public const int MaxMessageLength = 4000;
    public const int MaxDeliveryErrorLength = 500;

    private NotificationRecord()
    {
    }

    public Guid Id { get; private set; }
    public NotificationType Type { get; private set; }
    public TaskPriority Priority { get; private set; }
    public Guid? PlantId { get; private set; }
    public CareTaskCategory? Category { get; private set; }
    public string DeduplicationKey { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public bool IsRead { get; private set; }
    public DateTimeOffset? ReadAtUtc { get; private set; }
    public bool DeliveredViaWebhook { get; private set; }
    public string? DeliveryError { get; private set; }

    public static NotificationRecord Create(
        NotificationType type,
        TaskPriority priority,
        string deduplicationKey,
        string title,
        string message,
        DateTimeOffset createdAtUtc,
        Guid? plantId = null,
        CareTaskCategory? category = null)
    {
        if (string.IsNullOrWhiteSpace(deduplicationKey))
        {
            throw new DomainValidationException("DeduplicationKey darf nicht leer sein.");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainValidationException("Benachrichtigungstitel darf nicht leer sein.");
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new DomainValidationException("Benachrichtigungstext darf nicht leer sein.");
        }

        var key = deduplicationKey.Trim();
        var trimmedTitle = title.Trim();
        var trimmedMessage = message.Trim();

        return new NotificationRecord
        {
            Id = Guid.NewGuid(),
            Type = type,
            Priority = priority,
            PlantId = plantId,
            Category = category,
            DeduplicationKey = key.Length > MaxDeduplicationKeyLength ? key[..MaxDeduplicationKeyLength] : key,
            Title = trimmedTitle.Length > MaxTitleLength ? trimmedTitle[..MaxTitleLength] : trimmedTitle,
            Message = trimmedMessage.Length > MaxMessageLength ? trimmedMessage[..MaxMessageLength] : trimmedMessage,
            CreatedAtUtc = createdAtUtc.ToUniversalTime(),
            IsRead = false,
            ReadAtUtc = null,
            DeliveredViaWebhook = false,
            DeliveryError = null
        };
    }

    public void MarkRead(DateTimeOffset readAtUtc)
    {
        if (IsRead)
        {
            return;
        }

        IsRead = true;
        ReadAtUtc = readAtUtc.ToUniversalTime();
    }

    public void RecordWebhookOutcome(bool delivered, string? error = null)
    {
        DeliveredViaWebhook = delivered;
        if (string.IsNullOrWhiteSpace(error))
        {
            DeliveryError = null;
        }
        else
        {
            var trimmed = error.Trim();
            DeliveryError = trimmed.Length > MaxDeliveryErrorLength
                ? trimmed[..MaxDeliveryErrorLength]
                : trimmed;
        }
    }
}
