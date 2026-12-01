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
    path: 'species',
    loadComponent: () =>
      import('./features/species/species-catalog.component').then((m) => m.SpeciesCatalogComponent),
    title: "Artprofile – Persephone's Sentinel"
  },
  {
    path: 'containers',
    loadComponent: () =>
      import('./features/containers/container-list.component').then((m) => m.ContainerListComponent),
    title: "Pflanzgefäße – Persephone's Sentinel"
  },
  {
    path: 'fertilizers',
    loadComponent: () =>
      import('./features/fertilizers/fertilizer-list.component').then((m) => m.FertilizerListComponent),
    title: "Düngerbibliothek – Persephone's Sentinel"
  },
  {
    path: 'sensors',
    loadComponent: () =>
      import('./features/sensors/sensor-list.component').then((m) => m.SensorListComponent),
    title: "Optionale Sensoren – Persephone's Sentinel"
  },
  {
    path: 'tasks',
    loadComponent: () =>
      import('./features/tasks/task-center.component').then((m) => m.TaskCenterComponent),
    title: "Aufgaben & Benachrichtigungen – Persephone's Sentinel"
  },
  {
    path: 'backups',
    loadComponent: () =>
      import('./features/backups/backup-admin.component').then((m) => m.BackupAdminComponent),
    title: "Backup & Sicherheit – Persephone's Sentinel"
  },
  {
    path: 'login',
    loadComponent: () =>
      import('./features/auth/login.component').then((m) => m.LoginComponent),
    title: "Anmeldung – Persephone's Sentinel"
  },
  {
    path: '**',
    redirectTo: ''
  }
];
