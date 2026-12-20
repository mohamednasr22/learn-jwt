import { Routes } from '@angular/router';
import { authGuard, guestGuard, roleGuard } from './auth/guards';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () => import('./pages/login.component').then(m => m.LoginComponent),
  },
  {
    path: 'register',
    canActivate: [guestGuard],
    loadComponent: () => import('./pages/register.component').then(m => m.RegisterComponent),
  },
  {
    path: 'notes',
    canActivate: [authGuard],
    loadComponent: () => import('./pages/notes.component').then(m => m.NotesComponent),
  },
  {
    path: 'team',
    canActivate: [roleGuard('Admin')],
    loadComponent: () => import('./pages/team.component').then(m => m.TeamComponent),
  },
  {
    path: 'admin',
    canActivate: [roleGuard('Admin')],
    loadComponent: () => import('./pages/admin.component').then(m => m.AdminComponent),
  },
  {
    path: 'forbidden',
    loadComponent: () => import('./pages/forbidden.component').then(m => m.ForbiddenComponent),
  },
  {
    path: '',
    pathMatch: 'full',
    canActivate: [authGuard],
    loadComponent: () => import('./pages/home.component').then(m => m.HomeComponent),
  },
  { path: '**', redirectTo: '' },
];
