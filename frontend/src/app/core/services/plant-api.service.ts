import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CareEvent,
  ImportSpeciesProfileItem,
  ImportSpeciesProfilesResult,
  PlantContainer,
  PlantDetail,
  PlantSummary,
  RecordWateringRequest,
  SpeciesProfile,
  UpdatePlantProfileOverrideRequest,
  UpsertContainerRequest,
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
    return this.http.put<PlantContainer>(`/api/v1/containers/${id}`, request);
  }
}
