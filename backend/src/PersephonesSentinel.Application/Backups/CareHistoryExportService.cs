using System.Text;
using PersephonesSentinel.Application.Abstractions;

namespace PersephonesSentinel.Application.Backups;

/// <summary>
/// Standalone CSV and JSON export of plant care history (PS-DA-008, PS-SC-006).
/// Neutralizes CSV formula-injection payloads (CWE-1236) and excludes any secrets/credentials.
/// </summary>
public sealed class CareHistoryExportService
{
    private readonly IPlantRepository _plantRepository;
    private readonly IClock _clock;

    public CareHistoryExportService(IPlantRepository plantRepository, IClock clock)
    {
        _plantRepository = plantRepository;
        _clock = clock;
    }

    public async Task<CareHistoryExportPayloadDto> BuildJsonExportAsync(CancellationToken cancellationToken)
    {
        var plants = await _plantRepository.ListAsync(null, null, includeArchived: true, cancellationToken);
        var rows = new List<CareHistoryExportRowDto>();

        foreach (var plant in plants.OrderBy(p => p.GetPrimaryLabel(), StringComparer.OrdinalIgnoreCase))
        {
            foreach (var ev in plant.CareEvents
                         .OrderByDescending(e => e.OccurredAtUtc)
                         .ThenByDescending(e => e.RecordedAtUtc))
            {
                rows.Add(new CareHistoryExportRowDto(
                    plant.Id,
                    plant.GetPrimaryLabel(),
                    plant.SpeciesName,
                    plant.LocationName,
                    plant.IsArchived,
                    plant.HasMossPole,
                    ev.Id,
                    ev.EventType.ToString(),
                    ev.Target.ToString(),
                    ev.OccurredAtUtc,
                    ev.RecordedAtUtc,
                    ev.WaterAmountMl,
                    ev.Fertilizer?.Name,
                    ev.DosageText,
                    ev.Notes,
                    ev.IsCancelled,
                    ev.CancellationReason));
            }
        }

        return new CareHistoryExportPayloadDto(
            "1.0",
            _clock.UtcNow,
            plants.Count,
            rows.Count,
            rows);
    }

    public async Task<byte[]> BuildCsvExportAsync(CancellationToken cancellationToken)
    {
        var payload = await BuildJsonExportAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine("PlantId,PlantLabel,SpeciesName,LocationName,IsArchived,HasMossPole,EventId,EventType,Target,OccurredAtUtc,RecordedAtUtc,WaterAmountMl,FertilizerName,DosageText,Notes,IsCancelled,CancellationReason");

        foreach (var r in payload.Events)
        {
            sb.Append(EscapeCsv(r.PlantId.ToString("D"))).Append(',')
              .Append(EscapeCsv(r.PlantLabel)).Append(',')
              .Append(EscapeCsv(r.SpeciesName)).Append(',')
              .Append(EscapeCsv(r.LocationName)).Append(',')
              .Append(r.IsArchived ? "true" : "false").Append(',')
              .Append(r.HasMossPole ? "true" : "false").Append(',')
              .Append(EscapeCsv(r.EventId.ToString("D"))).Append(',')
              .Append(EscapeCsv(r.EventType)).Append(',')
              .Append(EscapeCsv(r.Target)).Append(',')
              .Append(EscapeCsv(r.OccurredAtUtc.ToString("O"))).Append(',')
              .Append(EscapeCsv(r.RecordedAtUtc.ToString("O"))).Append(',')
              .Append(r.WaterAmountMl?.ToString() ?? string.Empty).Append(',')
              .Append(EscapeCsv(r.FertilizerName)).Append(',')
              .Append(EscapeCsv(r.DosageText)).Append(',')
              .Append(EscapeCsv(r.Notes)).Append(',')
              .Append(r.IsCancelled ? "true" : "false").Append(',')
              .AppendLine(EscapeCsv(r.CancellationReason));
        }

        var utf8Bom = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[utf8Bom.Length + body.Length];
        Buffer.BlockCopy(utf8Bom, 0, result, 0, utf8Bom.Length);
        Buffer.BlockCopy(body, 0, result, utf8Bom.Length, body.Length);
        return result;
    }

    public static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // Neutralize spreadsheet formula injection (CWE-1236) including leading whitespace/newlines
        var safe = value;
        var trimmedStart = safe.TrimStart();
        var startsWithFormula = safe[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n'
            || (trimmedStart.Length > 0 && trimmedStart[0] is '=' or '+' or '-' or '@' or '\t');
        if (startsWithFormula)
        {
            safe = "'" + safe;
        }

        // Quote fields containing comma, semicolon (German Excel delimiter), quote, or newlines
        if (safe.Contains(',') || safe.Contains(';') || safe.Contains('"') || safe.Contains('\n') || safe.Contains('\r'))
        {
            return "\"" + safe.Replace("\"", "\"\"") + "\"";
        }

        return safe;
    }
}
