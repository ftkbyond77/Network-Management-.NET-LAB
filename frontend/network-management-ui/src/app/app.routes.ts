import { Routes } from '@angular/router';
import { requireLogin } from './core/auth';

export const routes: Routes = [
  { path: 'login', title: 'Sign in', loadComponent: () => import('./pages/login').then((m) => m.LoginPage) },
  {
    path: '',
    canActivate: [requireLogin],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'overview' },
      { path: 'overview', title: 'Overview', loadComponent: () => import('./pages/overview').then((m) => m.OverviewPage) },
      { path: 'live', title: 'Live view', loadComponent: () => import('./pages/live').then((m) => m.LivePage) },
      { path: 'interfaces', title: 'Network interfaces', loadComponent: () => import('./pages/interfaces').then((m) => m.InterfacesPage) },
      { path: 'devices', title: 'Devices', loadComponent: () => import('./pages/devices').then((m) => m.DevicesPage) },
      { path: 'traffic', title: 'Traffic monitor', loadComponent: () => import('./pages/traffic').then((m) => m.TrafficPage) },
      { path: 'bandwidth', title: 'Bandwidth', loadComponent: () => import('./pages/bandwidth').then((m) => m.BandwidthPage) },
      { path: 'connections', title: 'Connections', loadComponent: () => import('./pages/connections').then((m) => m.ConnectionsPage) },
      { path: 'analytics', title: 'Traffic analytics', loadComponent: () => import('./pages/analytics').then((m) => m.AnalyticsPage) },
      { path: 'anomalies', title: 'Anomaly detection', loadComponent: () => import('./pages/anomalies').then((m) => m.AnomaliesPage) },
      { path: 'security', title: 'Security testing', loadComponent: () => import('./pages/security').then((m) => m.SecurityPage) },
      { path: 'simulation', title: 'Security simulation', loadComponent: () => import('./pages/simulation/simulation').then((m) => m.SimulationPage) },
      { path: 'system', title: 'System monitoring', loadComponent: () => import('./pages/system').then((m) => m.SystemPage) },
      { path: 'settings', title: 'Settings', loadComponent: () => import('./pages/settings').then((m) => m.SettingsPage) },
    ],
  },
  { path: '**', redirectTo: '' },
];
