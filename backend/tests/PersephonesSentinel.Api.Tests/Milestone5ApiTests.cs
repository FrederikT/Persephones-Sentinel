using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using PersephonesSentinel.Application.Care;
using PersephonesSentinel.Application.ManualChecks;
using PersephonesSentinel.Application.Notifications;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Application.Tasks;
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

    private WebApplicationFactory<Program> CreateFactory()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sentinel-m5-test-{Guid.NewGuid():N}.db");
        _tempDbPaths.Add(dbPath);

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Sentinel:Database:ConnectionString", $"Data Source={dbPath}");
                builder.UseSetting("Sentinel:Database:ApplyMigrationsOnStartup", "true");
                builder.UseSetting("Sentinel:Notifications:SchedulerEnabled", "false");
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
    public async Task Tasks_PrioritizeCriticalBeforeWaterAndCheck_SnoozeDoesNotCreateCareEvent_AndArchivedPlantExcluded()
    {
        await using var factory = CreateFactory();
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

        // 4) Plant D: Archived -> MUST NOT appear in tasks (QS-06)
        var plantArchived = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Archivierte Yucca", "Yucca", null, "Flur", SubstrateType.UniversalPottingMix, null, null),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        await client.PostAsync($"/api/v1/plants/{plantArchived!.Id}/archive", null);

        var tasks = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks", JsonOptions);
        Assert.NotNull(tasks);
        Assert.DoesNotContain(tasks, t => t.PlantId == plantArchived.Id);
        Assert.Equal(TaskPriority.Critical, tasks[0].Priority);
        Assert.Equal(plantWet.Id, tasks[0].PlantId);
        Assert.Contains(tasks, t => t.PlantId == plantDry.Id && t.Category == CareTaskCategory.Water);
        Assert.Contains(tasks, t => t.PlantId == plantCheck.Id && t.Category == CareTaskCategory.CheckMoisture);

        // Snooze Plant C's CheckMoisture task -> marked IsSnoozed, creates ZERO new CareEvents (PS-NT-005, PS-RU-011)
        var snoozeRes = await client.PostAsJsonAsync(
            "/api/v1/tasks/snooze",
            new SnoozeCareTaskRequest(plantCheck.Id, CareTaskCategory.CheckMoisture, DateTimeOffset.UtcNow.AddDays(2), "Später prüfen"),
            JsonOptions);
        snoozeRes.EnsureSuccessStatusCode();

        var activeOnlyTasks = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks?includeSnoozed=false", JsonOptions);
        Assert.DoesNotContain(activeOnlyTasks!, t => t.PlantId == plantCheck.Id && t.Category == CareTaskCategory.CheckMoisture);

        var plantCheckAfterSnooze = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantCheck.Id}", JsonOptions);
        Assert.Single(plantCheckAfterSnooze!.CareEvents); // Only the original Fertilizing event, NO fake watering/check!
    }

    [Fact]
    public async Task Notifications_DispatchDailySummaryAndOptInCriticalAlerts_WithDeduplication()
    {
        await using var factory = CreateFactory();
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

        // Default preferences: DailySummaryEnabled=true, CriticalAlertsEnabled=false (PS-NT-003)
        var defaultPref = await client.GetFromJsonAsync<NotificationPreferenceDto>("/api/v1/notifications/preferences", JsonOptions);
        Assert.NotNull(defaultPref);
        Assert.True(defaultPref.DailySummaryEnabled);
        Assert.False(defaultPref.CriticalAlertsEnabled);

        // 1) First dispatch creates ONLY DailySummary (no CriticalAlert since opt-in is false)
        var dispatch1 = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=true", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.NotNull(dispatch1);
        Assert.Equal(1, dispatch1.CreatedCount);
        Assert.Equal(NotificationType.DailySummary, dispatch1.CreatedNotifications[0].Type);

        // 2) Immediate second dispatch suppresses duplicate DailySummary (PS-NT-008)
        var dispatch2 = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=true", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.NotNull(dispatch2);
        Assert.Equal(0, dispatch2.CreatedCount);
        Assert.Equal(1, dispatch2.SuppressedDuplicateCount);

        // 3) Enable CriticalAlertsEnabled -> dispatches CriticalAlert once, then deduplicates on retry
        var updatePrefRes = await client.PutAsJsonAsync(
            "/api/v1/notifications/preferences",
            new UpdateNotificationPreferenceRequest(true, 8, "UTC", true, false, null, 24),
            JsonOptions);
        updatePrefRes.EnsureSuccessStatusCode();

        var dispatch3 = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.NotNull(dispatch3);
        Assert.Equal(1, dispatch3.CreatedCount);
        Assert.Equal(NotificationType.CriticalAlert, dispatch3.CreatedNotifications[0].Type);

        var dispatch4 = await (await client.PostAsync("/api/v1/notifications/dispatch-summary?forceDailySummary=false", null))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>(JsonOptions);
        Assert.NotNull(dispatch4);
        Assert.Equal(0, dispatch4.CreatedCount);
        Assert.True(dispatch4.SuppressedDuplicateCount >= 1);

        // 4) Mark all read
        var unreadBefore = await client.GetFromJsonAsync<List<NotificationRecordDto>>("/api/v1/notifications?unreadOnly=true", JsonOptions);
        Assert.Equal(2, unreadBefore!.Count);

        var markAllRes = await client.PostAsync("/api/v1/notifications/read-all", null);
        Assert.Equal(HttpStatusCode.OK, markAllRes.StatusCode);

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
