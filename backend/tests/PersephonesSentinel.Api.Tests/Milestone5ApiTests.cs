using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Application.Care;
using PersephonesSentinel.Application.ManualChecks;
using PersephonesSentinel.Application.Notifications;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Application.Tasks;
using PersephonesSentinel.Domain.Entities;
using PersephonesSentinel.Domain.Enums;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class Milestone5ApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly List<string> _tempDbPaths = [];

    private sealed class MutableTestClock(DateTimeOffset initialUtc) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = initialUtc;
    }

    private sealed class FakeNotificationChannel : INotificationChannel
    {
        public bool ShouldSucceed { get; set; } = true;
        public List<NotificationRecord> Sent { get; } = [];

        public Task<NotificationDeliveryResult> DeliverAsync(
            NotificationPreference preference,
            NotificationRecord notification,
            CancellationToken cancellationToken)
        {
            if (!preference.WebhookEnabled || string.IsNullOrWhiteSpace(preference.WebhookUrl))
            {
                return Task.FromResult(new NotificationDeliveryResult(false, false, null));
            }

            Sent.Add(notification);
            return Task.FromResult(ShouldSucceed
                ? new NotificationDeliveryResult(true, true, null)
                : new NotificationDeliveryResult(true, false, "Simulierter Webhook-Fehler"));
        }
    }

    private WebApplicationFactory<Program> CreateFactory(
        MutableTestClock? clock = null,
        FakeNotificationChannel? fakeChannel = null)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sentinel-m5-test-{Guid.NewGuid():N}.db");
        _tempDbPaths.Add(dbPath);

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Sentinel:Database:ConnectionString", $"Data Source={dbPath}");
                builder.UseSetting("Sentinel:Database:ApplyMigrationsOnStartup", "true");
                builder.UseSetting("Sentinel:Notifications:SchedulerEnabled", "false");

                builder.ConfigureServices(services =>
                {
                    if (clock is not null)
                    {
                        services.RemoveAll<IClock>();
                        services.AddSingleton<IClock>(clock);
                    }

                    if (fakeChannel is not null)
                    {
                        services.RemoveAll<INotificationChannel>();
                        services.AddSingleton<INotificationChannel>(fakeChannel);
                    }
                });
            });
    }

    public void Dispose()
    {
        foreach (var path in _tempDbPaths)
        {
            TryDelete(path);
            TryDelete($"{path}-wal");
            TryDelete($"{path}-shm");
        }
    }

    [Fact]
    public async Task TasksAndDashboard_EnforceStrictPriorityOrder_SnoozeLifecycle_AndAdaptiveOverrideToggle()
    {
        var clock = new MutableTestClock(new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero));
        await using var factory = CreateFactory(clock);
        var client = factory.CreateClient();

        // 1) Plant A: TooWet (Critical HoldWateringWarning)
        var plantWet = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Nasse Calathea", "Goeppertia", null, "Bad", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(plantWet!.Id, null, MoistureStatus.TooWet, null, "Fingerprobe", null),
            JsonOptions);

        // 2) Plant B: Dry (CareRecommended Water)
        var plantDry = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Trockene Monstera", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(plantDry!.Id, null, MoistureStatus.Dry, null, "Fingerprobe", null),
            JsonOptions);

        // 3) Plant C: Sensorless due for CheckMoisture, then fertilized -> CheckMoisture MUST remain (QS-05)
        var plantCheck = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Ficus Kontrolle", "Ficus", null, "Flur", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        await client.PostAsJsonAsync(
            $"/api/v1/plants/{plantCheck!.Id}/care-events",
            new CreateCareEventRequest(CareEventType.Fertilizing, null, DosageText: "5 ml"),
            JsonOptions);

        // Toggle AdaptiveIntervalEnabled=false via PUT profile-override (PS-RE-006)
        var ovRes = await client.PutAsJsonAsync(
            $"/api/v1/plants/{plantCheck.Id}/profile-override",
            new UpdatePlantProfileOverrideRequest(MoisturePreference.LightlyMoist, 4, null, null, GrowthPhase.Unknown, null, AdaptiveIntervalEnabled: false),
            JsonOptions);
        ovRes.EnsureSuccessStatusCode();
        var ovPlant = await ovRes.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.False(ovPlant!.ProfileOverride!.AdaptiveIntervalEnabled);
        Assert.False(ovPlant.Assessment.AdaptiveInterval!.IsEnabled);

        // 4) Plant D: Archived -> MUST NOT appear in tasks (QS-06)
        var plantArchived = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Archivierte Yucca", "Yucca", null, "Flur", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        await client.PostAsync($"/api/v1/plants/{plantArchived!.Id}/archive", null);

        // Verify strict task priority ordering: Critical < Water < CheckMoisture
        var tasks = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks", JsonOptions);
        Assert.NotNull(tasks);
        Assert.DoesNotContain(tasks, t => t.PlantId == plantArchived.Id);
        var idxCritical = tasks.FindIndex(t => t.PlantId == plantWet.Id && t.Category == CareTaskCategory.HoldWateringWarning);
        var idxWater = tasks.FindIndex(t => t.PlantId == plantDry.Id && t.Category == CareTaskCategory.Water);
        var idxCheck = tasks.FindIndex(t => t.PlantId == plantCheck.Id && t.Category == CareTaskCategory.CheckMoisture);
        Assert.True(idxCritical >= 0 && idxWater > idxCritical && idxCheck > idxWater);

        // Verify dashboard GET /api/v1/plants prioritization (PS-UI-005): HoldWatering -> Water -> CheckMoisture
        var dashboard = await client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.NotNull(dashboard);
        Assert.Equal(plantWet.Id, dashboard[0].Id);
        Assert.Equal(plantDry.Id, dashboard[1].Id);
        Assert.Equal(plantCheck.Id, dashboard[2].Id);

        // Snooze Plant C's CheckMoisture task -> update snooze -> verify includeSnoozed=true & false -> DELETE snooze
        var snooze1 = await client.PostAsJsonAsync(
            "/api/v1/tasks/snooze",
            new SnoozeCareTaskRequest(plantCheck.Id, CareTaskCategory.CheckMoisture, clock.UtcNow.AddDays(2), "Später prüfen"),
            JsonOptions);
        snooze1.EnsureSuccessStatusCode();

        var snooze2 = await client.PostAsJsonAsync(
            "/api/v1/tasks/snooze",
            new SnoozeCareTaskRequest(plantCheck.Id, CareTaskCategory.CheckMoisture, clock.UtcNow.AddDays(4), "Verlängert"),
            JsonOptions);
        snooze2.EnsureSuccessStatusCode();

        var activeOnly = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks?includeSnoozed=false", JsonOptions);
        Assert.DoesNotContain(activeOnly!, t => t.PlantId == plantCheck.Id && t.Category == CareTaskCategory.CheckMoisture);

        var withSnoozed = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks?includeSnoozed=true", JsonOptions);
        var snoozedItem = Assert.Single(withSnoozed!, t => t.PlantId == plantCheck.Id && t.Category == CareTaskCategory.CheckMoisture);
        Assert.True(snoozedItem.IsSnoozed);
        Assert.Equal("Verlängert", snoozedItem.SnoozeReason);

        var plantCheckAfterSnooze = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantCheck.Id}", JsonOptions);
        Assert.Single(plantCheckAfterSnooze!.CareEvents); // Only original Fertilizing, NO fake care event!

        // Clear snooze via DELETE -> task returns to active
        var deleteRes = await client.DeleteAsync($"/api/v1/tasks/snooze/{plantCheck.Id}/{CareTaskCategory.CheckMoisture}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        var activeAfterClear = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks?includeSnoozed=false", JsonOptions);
        Assert.Contains(activeAfterClear!, t => t.PlantId == plantCheck.Id && t.Category == CareTaskCategory.CheckMoisture);

        // Error paths: invalid enum on DELETE -> 400; snooze archived plant -> 400
        var invalidCatRes = await client.DeleteAsync($"/api/v1/tasks/snooze/{plantCheck.Id}/9999");
        Assert.Equal(HttpStatusCode.BadRequest, invalidCatRes.StatusCode);

        var snoozeArchivedRes = await client.PostAsJsonAsync(
            "/api/v1/tasks/snooze",
            new SnoozeCareTaskRequest(plantArchived.Id, CareTaskCategory.CheckMoisture, clock.UtcNow.AddDays(1), null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, snoozeArchivedRes.StatusCode);
    }

    [Fact]
    public async Task Notifications_DeterministicScheduleGating_RepeatExpiry_WebhookChannel_AndMarkRead()
    {
        // Start at 07:00 UTC (BEFORE default 08:00 UTC daily summary hour)
        var clock = new MutableTestClock(new DateTimeOffset(2026, 11, 30, 7, 0, 0, TimeSpan.Zero));
        var fakeChannel = new FakeNotificationChannel { ShouldSucceed = true };
        await using var factory = CreateFactory(clock, fakeChannel);
        var client = factory.CreateClient();

        // Create a TooWet plant (Critical)
        var plantWet = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Nasse Pflanze", "Monstera", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(plantWet!.Id, null, MoistureStatus.TooWet, null, "Fingerprobe", null),
            JsonOptions);

        // 1) At 07:00 UTC with scheduled hour 08:00 and CriticalAlerts=false -> 0 notifications created
        var earlyDispatch = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.Equal(0, earlyDispatch!.CreatedCount);

        // 2) Advance to 08:15 UTC -> DailySummary created once, duplicate suppressed immediately
        clock.UtcNow = new DateTimeOffset(2026, 11, 30, 8, 15, 0, TimeSpan.Zero);
        var summary1 = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.Equal(1, summary1!.CreatedCount);
        Assert.Equal(NotificationType.DailySummary, summary1.CreatedNotifications[0].Type);

        var summary2 = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.Equal(0, summary2!.CreatedCount);
        Assert.Equal(1, summary2.SuppressedDuplicateCount);

        // 3) Enable CriticalAlerts + Webhook (MinRepeatIntervalHours=6) -> delivers via channel & records outcome
        var updatePrefRes = await client.PutAsJsonAsync(
            "/api/v1/notifications/preferences",
            new UpdateNotificationPreferenceRequest(true, 8, "UTC", true, true, "https://notify.example.local/hook", 6),
            JsonOptions);
        updatePrefRes.EnsureSuccessStatusCode();

        var crit1 = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.Equal(1, crit1!.CreatedCount);
        Assert.Equal(NotificationType.CriticalAlert, crit1.CreatedNotifications[0].Type);
        Assert.True(crit1.CreatedNotifications[0].DeliveredViaWebhook);
        Assert.Single(fakeChannel.Sent);

        // Immediate retry suppressed; after 7 hours (> 6h MinRepeatIntervalHours) -> re-alerts and records webhook failure
        var critDup = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.Equal(0, critDup!.CreatedCount);

        clock.UtcNow = clock.UtcNow.AddHours(7);
        fakeChannel.ShouldSucceed = false;
        var critAfterExpiry = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.Equal(1, critAfterExpiry!.CreatedCount);
        Assert.False(critAfterExpiry.CreatedNotifications[0].DeliveredViaWebhook);
        Assert.Equal("Simulierter Webhook-Fehler", critAfterExpiry.CreatedNotifications[0].DeliveryError);

        // 4) Single mark-read (200 + 404) & mark-all-read
        var markOne = await client.PostAsync($"/api/v1/notifications/{summary1.CreatedNotifications[0].Id}/read", null);
        Assert.Equal(HttpStatusCode.OK, markOne.StatusCode);

        var markMissing = await client.PostAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, markMissing.StatusCode);

        var markAll = await client.PostAsync("/api/v1/notifications/read-all", null);
        Assert.Equal(HttpStatusCode.OK, markAll.StatusCode);

        var unreadAfter = await client.GetFromJsonAsync<List<NotificationRecordDto>>("/api/v1/notifications?unreadOnly=true", JsonOptions);
        Assert.Empty(unreadAfter!);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore temp cleanup locks.
        }
    }
}
