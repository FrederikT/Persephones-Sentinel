import { describe, expect, it } from 'vitest';
import {
  formatActionLabel,
  formatBytes,
  formatCareEventTypeLabel,
  formatCareTargetLabel,
  formatFertilizerTypeLabel,
  formatGrowthPhaseLabel,
  formatMoistureDataSourceLabel,
  formatMoisturePreferenceLabel,
  formatMoistureStatusLabel,
  formatSensorFreshnessLabel,
  formatSensorKindLabel,
  formatSensorSuitabilityLabel,
  formatSubstrateLabel,
  formatTaskPriorityLabel
} from './plant.models';

describe('plant.models formatting helpers', () => {
  it('labels unknown moisture explicitly without pretending it is healthy', () => {
    expect(formatMoistureStatusLabel('Unknown')).toBe('Feuchte unbekannt');
  });

  it('distinguishes CheckMoisture from Water recommendations', () => {
    expect(formatActionLabel('CheckMoisture')).toBe('Feuchtigkeit prüfen');
    expect(formatActionLabel('Water')).toBe('Gießen empfohlen');
  });

  it('maps substrate and sensor suitability labels cleanly', () => {
    expect(formatSubstrateLabel('OrchidBark')).toContain('Orchideenrinde');
    expect(formatSensorSuitabilityLabel('NotRecommended')).toContain('manuelle Kontrolle');
  });

  it('maps moisture preference and growth phase labels cleanly', () => {
    expect(formatMoisturePreferenceLabel('DryBetweenWaterings')).toContain('abtrocknen');
    expect(formatMoisturePreferenceLabel('Unknown')).toBe('Unbekannt');
    expect(formatGrowthPhaseLabel('ActiveGrowth')).toContain('Wachstumsphase');
  });

  it('maps care event types and fertilizer types cleanly', () => {
    expect(formatCareEventTypeLabel('Repotting')).toBe('Umtopfen');
    expect(formatCareEventTypeLabel('Note', 'Blätter abgeduscht')).toBe('Blätter abgeduscht');
    expect(formatFertilizerTypeLabel('SlowRelease')).toBe('Langzeitdünger');
  });

  it('maps sensor freshness, kind, and moisture data source labels cleanly', () => {
    expect(formatSensorFreshnessLabel('Current')).toBe('Aktuell');
    expect(formatSensorFreshnessLabel('Stale')).toBe('Veraltet');
    expect(formatSensorFreshnessLabel('Unreachable')).toBe('Nicht erreichbar');
    expect(formatSensorKindLabel('CapacitiveSoilMoisture')).toContain('Kapazitiver');
    expect(formatMoistureDataSourceLabel('ManualCheck')).toBe('Manuelle Kontrolle');
  });

  it('maps task priority labels cleanly', () => {
    expect(formatTaskPriorityLabel('Critical')).toBe('Kritisch');
    expect(formatTaskPriorityLabel('CareRecommended')).toBe('Pflege empfohlen');
    expect(formatTaskPriorityLabel('Check')).toBe('Kontrolle');
    expect(formatTaskPriorityLabel('Info')).toBe('Information');
  });

  it('maps care target labels cleanly for pot and moss pole', () => {
    expect(formatCareTargetLabel('Pot')).toBe('Topf');
    expect(formatCareTargetLabel('MossPole')).toBe('Moosstab');
  });

  it('formats photo file sizes cleanly including edge cases', () => {
    expect(formatBytes(0)).toBe('0 B');
    expect(formatBytes(-5)).toBe('0 B');
    expect(formatBytes(Number.NaN)).toBe('0 B');
    expect(formatBytes(512)).toBe('512 B');
    expect(formatBytes(1023)).toBe('1023 B');
    expect(formatBytes(1024)).toBe('1.0 KB');
    expect(formatBytes(2048)).toBe('2.0 KB');
    expect(formatBytes(2 * 1024 * 1024)).toBe('2.00 MB');
  });
});
