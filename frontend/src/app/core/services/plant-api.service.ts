import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CareEvent,
  PlantDetail,
  PlantSummary,
  RecordWateringRequest,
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
    return this.http.get<PlantDetail>(`${this.baseUrl}/${id}`);
  }

  createPlant(request: UpsertPlantRequest): Observable<PlantDetail> {
    return this.http.post<PlantDetail>(this.baseUrl, request);
  }

  updatePlant(id: string, request: UpsertPlantRequest): Observable<PlantDetail> {
    return this.http.put<PlantDetail>(`${this.baseUrl}/${id}`, request);
  }

  archivePlant(id: string): Observable<PlantDetail> {
    return this.http.post<PlantDetail>(`${this.baseUrl}/${id}/archive`, {});
  }

  restorePlant(id: string): Observable<PlantDetail> {
    return this.http.post<PlantDetail>(`${this.baseUrl}/${id}/restore`, {});
  }

  recordWatering(plantId: string, request: RecordWateringRequest): Observable<CareEvent> {
    return this.http.post<CareEvent>(`${this.baseUrl}/${plantId}/waterings`, request);
  }
}
