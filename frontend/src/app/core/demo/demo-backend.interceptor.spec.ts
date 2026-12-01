import '@angular/compiler';
import { HttpRequest, HttpResponse } from '@angular/common/http';
import { firstValueFrom, of } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { CareTask, PlantDetail, PlantSummary } from '../models/plant.models';
import { demoBackendInterceptor, resetDemoState } from './demo-backend.interceptor';

describe('demoBackendInterceptor', () => {
  beforeEach(() => {
    resetDemoState();
  });

  async function callDemo<T>(method: string, url: string, body: unknown = null): Promise<HttpResponse<T>> {
    const req = new HttpRequest(method, url, body);
    const event = await firstValueFrom(
      demoBackendInterceptor(req, () => of(new HttpResponse({ status: 599, body: 'passthrough' })))
    );
    return event as HttpResponse<T>;
  }

  it('serves seeded synthetic plants including moss pole, sensor and container conflict examples', async () => {
    const res = await callDemo<PlantSummary[]>('GET', '/api/v1/plants');
    expect(res.status).toBe(200);
    expect(res.body?.length).toBe(5);

    const alfons = res.body?.find((p) => p.nickname === 'Alfons');
    expect(alfons?.hasMossPole).toBe(true);
    expect(alfons?.assessment.mossPole).not.toBeNull();

    const milo = res.body?.find((p) => p.nickname === 'Milo');
    expect(milo?.assessment.moistureDataSource).toBe('Sensor');
    expect(milo?.assessment.isSensorCalibrated).toBe(true);

    const klara = res.body?.find((p) => p.nickname === 'Klara');
    expect(klara?.assessment.containerConflict?.hasConflict).toBe(true);
  });

  it('supports creating a new plant and recording a watering event in the demo store', async () => {
    const created = await callDemo<PlantDetail>('POST', '/api/v1/plants', {
      nickname: 'Ficus-Demo',
      speciesName: 'Ficus elastica',
      commonName: 'Gummibaum',
      locationName: 'Flur',
      substrateType: 'UniversalPottingMix',
      substrateNotes: null,
      notes: null,
      speciesProfileId: null,
      containerId: null,
      hasMossPole: false,
      mossPoleSubstrateType: 'SphagnumMoss',
      mossPoleCheckIntervalDays: null
    });
    expect(created.status).toBe(201);
    const id = created.body!.id;

    const watered = await callDemo('POST', `/api/v1/plants/${id}/waterings`, {
      occurredAtUtc: new Date().toISOString(),
      waterAmountMl: 300,
      notes: 'Demo-Gießen',
      target: 'Pot'
    });
    expect(watered.status).toBe(201);

    const detail = await callDemo<PlantDetail>('GET', `/api/v1/plants/${id}`);
    expect(detail.body?.careEvents.length).toBe(1);
    expect(detail.body?.assessment.recommendedAction).toBe('None');
  });

  it('computes open tasks from the seeded demo plants and passes non-API requests through', async () => {
    const tasksRes = await callDemo<CareTask[]>('GET', '/api/v1/tasks');
    expect(tasksRes.status).toBe(200);
    expect((tasksRes.body?.length ?? 0) > 0).toBe(true);

    const passthrough = await callDemo<string>('GET', 'logo.png');
    expect(passthrough.status).toBe(599);
    expect(passthrough.body).toBe('passthrough');
  });
});
