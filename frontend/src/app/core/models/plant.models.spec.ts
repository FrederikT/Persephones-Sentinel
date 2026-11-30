import { describe, expect, it } from 'vitest';
import {
  formatActionLabel,
  formatCareEventTypeLabel,
  formatFertilizerTypeLabel,
  formatGrowthPhaseLabel,
  formatMoisturePreferenceLabel,
  formatMoistureStatusLabel,
  formatSensorSuitabilityLabel,
  formatSubstrateLabel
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
});
