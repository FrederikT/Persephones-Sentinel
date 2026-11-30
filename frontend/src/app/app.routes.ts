import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./features/plants/plant-list/plant-list.component').then((m) => m.PlantListComponent),
    title: "Pflanzenübersicht – Persephone's Sentinel"
  },
  {
    path: 'plants/:id',
    loadComponent: () =>
      import('./features/plants/plant-detail/plant-detail.component').then((m) => m.PlantDetailComponent),
    title: "Pflanzendetails – Persephone's Sentinel"
  },
  {
    path: '**',
    redirectTo: ''
  }
];
