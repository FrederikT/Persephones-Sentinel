import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AssignSensorRequest,
  BulkCareEventsRequest,
  BulkCareEventsResult,
  CareEvent,
  CreateCareEventRequest,
  CreateSensorCalibrationRequest,
  CreateSensorRequest,
  Fertilizer,
  ImportSpeciesProfileItem,
  ImportSpeciesProfilesResult,
  ManualCheck,
  PlantContainer,
  PlantDetail,
  PlantSummary,
  RecordManualCheckRequest,
  RecordWateringRequest,
  SensorDetail,
  SensorMeasurement,
  SensorSummary,
  SpeciesProfile,
  UpdateCareEventRequest,
  UpdatePlantProfileOverrideRequest,
  UpsertContainerRequest,
  UpsertFertilizerRequest,
  UpsertPlantRequest
} from '../models/plant.models';

@Injectable({ providedIn: 'root' })
export class PlantApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/plants';

  listPlants(filters: {
    search?: string;
    location?: string;
    includeArchived?: boolean;
  }): Observable<PlantSummary[]> {
    let params = new HttpParams();
    if (filters.search?.trim()) {
      params = params.set('search', filters.search.trim());
    }
    if (filters.location?.trim()) {
      params = params.set('location', filters.location.trim());
    }
    if (filters.includeArchived) {
      params = params.set('includeArchived', 'true');
    }

    return this.http.get<PlantSummary[]>(this.baseUrl, { params });
  }

  listLocations(): Observable<string[]> {
    return this.http.get<string[]>(`${this.baseUrl}/locations`);
  }

  getPlant(id: string): Observable<PlantDetail> {
    return this.http.get<PlantDetail>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }

  createPlant(request: UpsertPlantRequest): Observable<PlantDetail> {
    return this.http.post<PlantDetail>(this.baseUrl, request);
  }

  updatePlant(id: string, request: UpsertPlantRequest): Observable<PlantDetail> {
    return this.http.put<PlantDetail>(`${this.baseUrl}/${encodeURIComponent(id)}`, request);
  }

  updateProfileOverride(
    id: string,
    request: UpdatePlantProfileOverrideRequest
  ): Observable<PlantDetail> {
    return this.http.put<PlantDetail>(
      `${this.baseUrl}/${encodeURIComponent(id)}/profile-override`,
      request
    );
  }

  archivePlant(id: string): Observable<PlantDetail> {
    return this.http.post<PlantDetail>(`${this.baseUrl}/${encodeURIComponent(id)}/archive`, {});
  }

  restorePlant(id: string): Observable<PlantDetail> {
    return this.http.post<PlantDetail>(`${this.baseUrl}/${encodeURIComponent(id)}/restore`, {});
  }

  recordWatering(plantId: string, request: RecordWateringRequest): Observable<CareEvent> {
    return this.http.post<CareEvent>(
      `${this.baseUrl}/${encodeURIComponent(plantId)}/waterings`,
      request
    );
  }

  searchSpeciesProfiles(query?: string): Observable<SpeciesProfile[]> {
    let params = new HttpParams();
    if (query?.trim()) {
      params = params.set('q', query.trim());
    }
    return this.http.get<SpeciesProfile[]>('/api/v1/species-profiles', { params });
  }

  importSpeciesProfiles(profiles: ImportSpeciesProfileItem[]): Observable<ImportSpeciesProfilesResult> {
    return this.http.post<ImportSpeciesProfilesResult>('/api/v1/species-profiles/import', {
      profiles
    });
  }

  listContainers(): Observable<PlantContainer[]> {
    return this.http.get<PlantContainer[]>('/api/v1/containers');
  }

  createContainer(request: UpsertContainerRequest): Observable<PlantContainer> {
    return this.http.post<PlantContainer>('/api/v1/containers', request);
  }

  updateContainer(id: string, request: UpsertContainerRequest): Observable<PlantContainer> {
    return this.http.put<PlantContainer>(
      `/api/v1/containers/${encodeURIComponent(id)}`,
      request
    );
  }

  listFertilizers(): Observable<Fertilizer[]> {
    return this.http.get<Fertilizer[]>('/api/v1/fertilizers');
  }

  createFertilizer(request: UpsertFertilizerRequest): Observable<Fertilizer> {
    return this.http.post<Fertilizer>('/api/v1/fertilizers', request);
  }

  updateFertilizer(id: string, request: UpsertFertilizerRequest): Observable<Fertilizer> {
    return this.http.put<Fertilizer>(
      `/api/v1/fertilizers/${encodeURIComponent(id)}`,
      request
    );
  }

  recordCareEvent(plantId: string, request: CreateCareEventRequest): Observable<CareEvent> {
    return this.http.post<CareEvent>(
      `${this.baseUrl}/${encodeURIComponent(plantId)}/care-events`,
      request
    );
  }

  updateCareEvent(careEventId: string, request: UpdateCareEventRequest): Observable<CareEvent> {
    return this.http.put<CareEvent>(
      `/api/v1/care-events/${encodeURIComponent(careEventId)}`,
      request
    );
  }

  cancelCareEvent(careEventId: string, reason?: string | null): Observable<CareEvent> {
    return this.http.post<CareEvent>(
      `/api/v1/care-events/${encodeURIComponent(careEventId)}/cancel`,
      { reason: reason ?? null }
    );
  }

  recordBulkCareEvents(request: BulkCareEventsRequest): Observable<BulkCareEventsResult> {
    return this.http.post<BulkCareEventsResult>('/api/v1/care-events/bulk', request);
  }

  recordManualCheck(request: RecordManualCheckRequest): Observable<ManualCheck> {
    return this.http.post<ManualCheck>('/api/v1/manual-checks', request);
  }

  listSensors(includeInactive = true): Observable<SensorSummary[]> {
    const params = new HttpParams().set('includeInactive', String(includeInactive));
    return this.http.get<SensorSummary[]>('/api/v1/sensors', { params });
  }

  getSensor(id: string): Observable<SensorDetail> {
    return this.http.get<SensorDetail>(`/api/v1/sensors/${encodeURIComponent(id)}`);
  }

  createSensor(request: CreateSensorRequest): Observable<SensorDetail> {
    return this.http.post<SensorDetail>('/api/v1/sensors', request);
  }

  assignSensor(sensorId: string, request: AssignSensorRequest): Observable<SensorDetail> {
    return this.http.post<SensorDetail>(
      `/api/v1/sensors/${encodeURIComponent(sensorId)}/assignments`,
      request
    );
  }

  unassignSensor(sensorId: string): Observable<SensorDetail> {
    return this.http.post<SensorDetail>(
      `/api/v1/sensors/${encodeURIComponent(sensorId)}/unassign`,
      {}
    );
  }

  addSensorCalibration(
    sensorId: string,
    request: CreateSensorCalibrationRequest
  ): Observable<SensorDetail> {
    return this.http.post<SensorDetail>(
      `/api/v1/sensors/${encodeURIComponent(sensorId)}/calibrations`,
      request
    );
  }

  getSensorMeasurements(sensorId: string, limit = 50): Observable<SensorMeasurement[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<SensorMeasurement[]>(
      `/api/v1/sensors/${encodeURIComponent(sensorId)}/measurements`,
      { params }
    );
  }
}
