import { beforeEach, describe, expect, it } from 'vitest';
import { I18nService } from './i18n.service';

describe('I18nService', () => {
  beforeEach(() => {
    try {
      if (typeof localStorage !== 'undefined') {
        localStorage.removeItem('ps.language');
      }
    } catch {
      // Ignore in Node environments without localStorage.
    }
  });

  it('defaults to German (de) and switches cleanly to English (en)', () => {
    const i18n = new I18nService();
    expect(i18n.lang()).toBe('de');
    expect(i18n.t('plants.title')).toBe('Meine Pflanzen');
    expect(i18n.formatAction('CheckMoisture')).toBe('Feuchtigkeit prüfen');
    expect(i18n.formatCareTarget('MossPole')).toBe('Moosstab');

    i18n.setLanguage('en');
    expect(i18n.lang()).toBe('en');
    expect(i18n.t('plants.title')).toBe('My Plants');
    expect(i18n.formatAction('CheckMoisture')).toBe('Check moisture');
    expect(i18n.formatCareTarget('MossPole')).toBe('Moss pole');
  });

  it('interpolates parameters in both German and English', () => {
    const i18n = new I18nService();
    expect(i18n.t('plants.selectedCount', { count: 3 })).toBe('3 Pflanzen ausgewählt');

    i18n.toggle();
    expect(i18n.t('plants.selectedCount', { count: 3 })).toBe('3 plants selected');
  });

  it('localizes dynamic backend evaluation and task texts when switched to English', () => {
    const i18n = new I18nService();
    expect(i18n.localizeServerText('Sensorlos · Pflegehistorie')).toBe('Sensorlos · Pflegehistorie');

    i18n.setLanguage('en');
    expect(i18n.localizeServerText('Sensorlos · Pflegehistorie')).toBe('Sensor-free · Care history');
    expect(
      i18n.localizeServerText('Letztes Gießen vor 9 Tagen (Prüfintervall: 8 Tage) – bitte Feuchte prüfen.')
    ).toBe('Last watered 9 days ago (check interval: 8 days) — please check moisture.');
    expect(i18n.localizeServerText('Sensor (Efeutute-Sensor (Demo), kalibriert)')).toBe(
      'Sensor (Efeutute-Sensor (Demo), calibrated)'
    );
  });
});
