import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AssignSensorRequest,
  AuthStatus,
  BackupArchiveInfo,
  BulkCareEventsRequest,
  BulkCareEventsResult,
  CareEvent,
  CareTask,
  CareTaskCategory,
  CreateCareEventRequest,
  CreateSensorCalibrationRequest,
  CreateSensorRequest,
  Fertilizer,
  ImportSpeciesProfileItem,
  ImportSpeciesProfilesResult,
  ManualCheck,
  NotificationDispatchResult,
  NotificationPreference,
  NotificationRecord,
  PhotoStorageSummary,
  PlantContainer,
  PlantDetail,
  PlantPhoto,
  PlantSummary,
  RecordManualCheckRequest,
  RecordWateringRequest,
  RestoreBackupResult,
  SensorDetail,
  SensorMeasurement,
  SensorSummary,
  SnoozeCareTaskRequest,
  SpeciesProfile,
  UpdateCareEventRequest,
  UpdateNotificationPreferenceRequest,
  UpdatePlantPhotoRequest,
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

  listTasks(includeSnoozed = true): Observable<CareTask[]> {
    const params = new HttpParams().set('includeSnoozed', String(includeSnoozed));
    return this.http.get<CareTask[]>('/api/v1/tasks', { params });
  }

  snoozeTask(request: SnoozeCareTaskRequest): Observable<unknown> {
    return this.http.post('/api/v1/tasks/snooze', request);
  }

  clearTaskSnooze(plantId: string, category: CareTaskCategory): Observable<void> {
    return this.http.delete<void>(
      `/api/v1/tasks/snooze/${encodeURIComponent(plantId)}/${encodeURIComponent(category)}`
    );
  }

  listNotifications(unreadOnly = false, limit = 50): Observable<NotificationRecord[]> {
    const params = new HttpParams()
      .set('unreadOnly', String(unreadOnly))
      .set('limit', String(limit));
    return this.http.get<NotificationRecord[]>('/api/v1/notifications', { params });
  }

  markNotificationRead(id: string): Observable<NotificationRecord> {
    return this.http.post<NotificationRecord>(
      `/api/v1/notifications/${encodeURIComponent(id)}/read`,
      {}
    );
  }

  markAllNotificationsRead(): Observable<{ updatedCount: number }> {
    return this.http.post<{ updatedCount: number }>('/api/v1/notifications/read-all', {});
  }

  getNotificationPreferences(): Observable<NotificationPreference> {
    return this.http.get<NotificationPreference>('/api/v1/notifications/preferences');
  }

  updateNotificationPreferences(
    request: UpdateNotificationPreferenceRequest
  ): Observable<NotificationPreference> {
    return this.http.put<NotificationPreference>('/api/v1/notifications/preferences', request);
  }

  dispatchNotificationSummary(forceDailySummary = true): Observable<NotificationDispatchResult> {
    const params = new HttpParams().set('forceDailySummary', String(forceDailySummary));
    return this.http.post<NotificationDispatchResult>(
      '/api/v1/notifications/dispatch-summary',
      {},
      { params }
    );
  }

  listPlantPhotos(plantId: string): Observable<PlantPhoto[]> {
    return this.http.get<PlantPhoto[]>(
      `/api/v1/plants/${encodeURIComponent(plantId)}/photos`
    );
  }

  uploadPlantPhoto(
    plantId: string,
    file: File,
    capturedAtUtc: string | null,
    careEventId: string | null,
    notes: string | null
  ): Observable<PlantPhoto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    if (capturedAtUtc) {
      formData.append('capturedAtUtc', capturedAtUtc);
    }
    if (careEventId) {
      formData.append('careEventId', careEventId);
    }
    if (notes) {
      formData.append('notes', notes);
    }

    return this.http.post<PlantPhoto>(
      `/api/v1/plants/${encodeURIComponent(plantId)}/photos`,
      formData
    );
  }

  updatePlantPhoto(photoId: string, request: UpdatePlantPhotoRequest): Observable<PlantPhoto> {
    return this.http.put<PlantPhoto>(
      `/api/v1/photos/${encodeURIComponent(photoId)}`,
      request
    );
  }

  deletePlantPhoto(photoId: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/photos/${encodeURIComponent(photoId)}`);
  }

  getPhotoStorageSummary(): Observable<PhotoStorageSummary> {
    return this.http.get<PhotoStorageSummary>('/api/v1/photos/storage-summary');
  }

  getAuthStatus(): Observable<AuthStatus> {
    return this.http.get<AuthStatus>('/api/v1/auth/status');
  }

  setupAdmin(
    username: string,
    displayName: string | null,
    password: string,
    setupToken?: string | null
  ): Observable<unknown> {
    const headers: Record<string, string> = {};
    if (setupToken?.trim()) {
      headers['X-Setup-Token'] = setupToken.trim();
    }
    return this.http.post('/api/v1/auth/setup', { username, displayName, password }, { headers });
  }

  login(username: string, password: string): Observable<unknown> {
    return this.http.post('/api/v1/auth/login', { username, password });
  }

  logout(): Observable<void> {
    return this.http.post<void>('/api/v1/auth/logout', {});
  }

  changePassword(currentPassword: string, newPassword: string): Observable<void> {
    return this.http.post<void>('/api/v1/auth/change-password', { currentPassword, newPassword });
  }

  listBackups(): Observable<BackupArchiveInfo[]> {
    return this.http.get<BackupArchiveInfo[]>('/api/v1/backups');
  }

  createBackup(): Observable<BackupArchiveInfo> {
    return this.http.post<BackupArchiveInfo>('/api/v1/backups', {});
  }

  deleteBackup(fileName: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/backups/${encodeURIComponent(fileName)}`);
  }

  restoreBackup(file: File): Observable<RestoreBackupResult> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<RestoreBackupResult>('/api/v1/backups/restore', formData);
  }
}
