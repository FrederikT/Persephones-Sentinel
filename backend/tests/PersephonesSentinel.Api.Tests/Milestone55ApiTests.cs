using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using PersephonesSentinel.Application.Care;
using PersephonesSentinel.Application.ManualChecks;
using PersephonesSentinel.Application.Plants;
using PersephonesSentinel.Application.Tasks;
using PersephonesSentinel.Domain.Enums;
using Xunit;

namespace PersephonesSentinel.Api.Tests;

public sealed class Milestone55ApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly List<string> _tempDbPaths = [];

    private WebApplicationFactory<Program> CreateFactory()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"sentinel-m55-test-{Guid.NewGuid():N}.db");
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
    public async Task MossPole_EndToEnd_IsolatedWatering_ManualCheck_Tasks_Snooze_Bulk_AndDeactivation()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        // 1) Create Monstera with active moss pole (Sphagnum, 2d interval) and a Ficus without moss pole
        var monstera = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Monstera Stab", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, HasMossPole: true, MossPoleSubstrateType: SubstrateType.SphagnumMoss, MossPoleCheckIntervalDays: 2),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        var ficus = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Ficus Ohne Stab", "Ficus elastica", null, "Flur", SubstrateType.UniversalPottingMix, null, null, HasMossPole: false),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(monstera);
        Assert.NotNull(ficus);
        Assert.True(monstera.HasMossPole);
        Assert.NotNull(monstera.Assessment.MossPole);
        Assert.Null(ficus.Assessment.MossPole);

        // 2) Reject MossPole manual check, watering & snooze on Ficus without active moss pole (PS-RU-019)
        var badCheck = await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(ficus.Id, null, MoistureStatus.Dry, null, null, null, CareTarget.MossPole),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badCheck.StatusCode);

        var badWater = await client.PostAsJsonAsync(
            $"/api/v1/plants/{ficus.Id}/waterings",
            new RecordWateringRequest(null, 100, null, CareTarget.MossPole),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badWater.StatusCode);

        var badSnooze = await client.PostAsJsonAsync(
            "/api/v1/tasks/snooze",
            new SnoozeCareTaskRequest(ficus.Id, CareTaskCategory.WaterMossPole, DateTimeOffset.UtcNow.AddDays(1), "Test"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badSnooze.StatusCode);

        // 3) Bulk MossPole watering with mixed plants (monstera + ficus) fails atomically (400, zero writes on BOTH)
        var badBulk = await client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(
                CareEventType.Watering,
                null,
                null,
                null,
                "Moosstab-Runde",
                [new BulkCareEventItemRequest(monstera.Id, 120), new BulkCareEventItemRequest(ficus.Id, 100)],
                CareTarget.MossPole),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badBulk.StatusCode);

        var monsteraAfterBadBulk = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{monstera.Id}", JsonOptions);
        var ficusAfterBadBulk = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{ficus.Id}", JsonOptions);
        Assert.Empty(monsteraAfterBadBulk!.CareEvents);
        Assert.Empty(ficusAfterBadBulk!.CareEvents);

        // 4) Bulk MossPole watering for Monstera succeeds and leaves pot LastWateredAtUtc null (QS-17)
        var goodBulk = await client.PostAsJsonAsync(
            "/api/v1/care-events/bulk",
            new BulkCareEventsRequest(
                CareEventType.Watering,
                null,
                null,
                null,
                "Moosstab-Runde",
                [new BulkCareEventItemRequest(monstera.Id, 120)],
                CareTarget.MossPole),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, goodBulk.StatusCode);

        var afterWater = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{monstera.Id}", JsonOptions);
        Assert.Null(afterWater!.Assessment.LastWateredAtUtc);
        Assert.NotNull(afterWater.Assessment.MossPole!.LastWateredAtUtc);
        Assert.Equal(CareTarget.MossPole, afterWater.CareEvents.Single().Target);

        // 5) Manual check Dry on MossPole -> creates WaterMossPole task without changing pot MoistureStatus
        var mossCheck = await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(monstera.Id, null, MoistureStatus.Dry, null, "Fingerprobe Moos", null, CareTarget.MossPole),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, mossCheck.StatusCode);

        var tasks = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks", JsonOptions);
        Assert.Contains(tasks!, t => t.PlantId == monstera.Id && t.Category == CareTaskCategory.WaterMossPole);
        Assert.Contains(tasks!, t => t.PlantId == monstera.Id && t.Category == CareTaskCategory.CheckMoisture);

        // 6) Snooze WaterMossPole independently from pot CheckMoisture (PS-RE-013)
        var snoozeRes = await client.PostAsJsonAsync(
            "/api/v1/tasks/snooze",
            new SnoozeCareTaskRequest(monstera.Id, CareTaskCategory.WaterMossPole, DateTimeOffset.UtcNow.AddDays(1), "Morgen"),
            JsonOptions);
        snoozeRes.EnsureSuccessStatusCode();

        var activeTasks = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks?includeSnoozed=false", JsonOptions);
        Assert.DoesNotContain(activeTasks!, t => t.PlantId == monstera.Id && t.Category == CareTaskCategory.WaterMossPole);
        Assert.Contains(activeTasks!, t => t.PlantId == monstera.Id && t.Category == CareTaskCategory.CheckMoisture);

        // 7) Deactivate MossPole -> preserves existing moss pole CareEvent/ManualCheck history while clearing MossPole assessment & tasks (PS-PL-012, PS-RU-019)
        var updateRes = await client.PutAsJsonAsync(
            $"/api/v1/plants/{monstera.Id}",
            new UpdatePlantRequest("Monstera Stab", "Monstera deliciosa", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, HasMossPole: false),
            JsonOptions);
        updateRes.EnsureSuccessStatusCode();

        var afterDeactivate = await updateRes.Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.False(afterDeactivate!.HasMossPole);
        Assert.Null(afterDeactivate.Assessment.MossPole);
        Assert.Single(afterDeactivate.CareEvents); // Moss pole watering preserved in history!
        Assert.Single(afterDeactivate.ManualChecks); // Moss pole check preserved in history!

        // Verify moss-pole tasks are cleared and post-deactivation moss-pole actions are rejected
        var tasksAfterDeactivate = await client.GetFromJsonAsync<List<CareTaskDto>>("/api/v1/tasks?includeSnoozed=true", JsonOptions);
        Assert.DoesNotContain(tasksAfterDeactivate!, t =>
            t.PlantId == monstera.Id && t.Category is CareTaskCategory.CheckMossPole or CareTaskCategory.WaterMossPole or CareTaskCategory.HoldMossPoleWateringWarning);

        var postDeactivateWater = await client.PostAsJsonAsync(
            $"/api/v1/plants/{monstera.Id}/waterings",
            new RecordWateringRequest(null, 80, null, CareTarget.MossPole),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, postDeactivateWater.StatusCode);
    }

    [Fact]
    public async Task DetailEndpoint_PreservesPotStatusAfter21MossPoleChecks_AndDashboardPrioritizesMossPoleUrgency()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        // Create Plant A (pot Optimal, moss pole will become TooWet) and Plant B (pot CheckMoisture, no moss pole)
        var plantA = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Zeta Moosstab", "Monstera adansonii", null, "Wohnzimmer", SubstrateType.AroidMix, null, null, HasMossPole: true),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        var plantB = await (await client.PostAsJsonAsync(
            "/api/v1/plants",
            new CreatePlantRequest("Alpha Normal", "Ficus benjamina", null, "Wohnzimmer", SubstrateType.UniversalPottingMix, null, null, HasMossPole: false),
            JsonOptions)).Content.ReadFromJsonAsync<PlantDetailDto>(JsonOptions);
        Assert.NotNull(plantA);
        Assert.NotNull(plantB);

        // Record a Pot TooWet check on Plant A, then 21 newer MossPole checks (>20 history limit!)
        var baseTime = DateTimeOffset.UtcNow.AddHours(-2);
        var potCheckRes = await client.PostAsJsonAsync(
            "/api/v1/manual-checks",
            new RecordManualCheckRequest(plantA.Id, null, MoistureStatus.TooWet, baseTime, "Topf zu nass", null, CareTarget.Pot),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, potCheckRes.StatusCode);

        for (var i = 1; i <= 21; i++)
        {
            var status = i == 21 ? MoistureStatus.TooWet : MoistureStatus.Optimal;
            var res = await client.PostAsJsonAsync(
                "/api/v1/manual-checks",
                new RecordManualCheckRequest(plantA.Id, null, status, baseTime.AddMinutes(i), $"Check {i}", null, CareTarget.MossPole),
                JsonOptions);
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        }

        // Detail endpoint MUST still see the Pot TooWet status even though 21 newer MossPole checks exist!
        var detailA = await client.GetFromJsonAsync<PlantDetailDto>($"/api/v1/plants/{plantA.Id}", JsonOptions);
        Assert.Equal(MoistureStatus.TooWet, detailA!.Assessment.MoistureStatus);
        Assert.Equal(RecommendedActionType.HoldWatering, detailA.Assessment.RecommendedAction);
        Assert.Equal(MoistureStatus.TooWet, detailA.Assessment.MossPole!.MoistureStatus);
        Assert.Equal(RecommendedActionType.HoldWatering, detailA.Assessment.MossPole.RecommendedAction);

        // Dashboard list MUST prioritize Plant A (Critical) ahead of Plant B ("Alpha Normal", routine CheckMoisture)
        var list = await client.GetFromJsonAsync<List<PlantSummaryDto>>("/api/v1/plants", JsonOptions);
        Assert.NotNull(list);
        Assert.Equal(plantA.Id, list[0].Id);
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
