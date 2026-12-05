import { Routes } from '@angular/router';
import { adminGuard, authGuard } from './core/auth.guard';
import { InicioComponent } from './inicio/inicio.component';
import { LoginComponent } from './login/login.component';
import { ShellComponent } from './shell/shell.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', component: InicioComponent },
      { path: 'disenos/:id', loadComponent: () => import('./editor/editor.component').then(m => m.EditorComponent) },
      { path: 'disenos/:id/actualizar', loadComponent: () => import('./actualizar/actualizar.component').then(m => m.ActualizarComponent) },
      { path: 'catalogo', loadComponent: () => import('./catalogo/catalogo.component').then(m => m.CatalogoComponent) },
      { path: 'perfil', loadComponent: () => import('./perfil/perfil.component').then(m => m.PerfilComponent) },
      { path: 'admin', canActivate: [adminGuard], loadComponent: () => import('./admin/admin.component').then(m => m.AdminComponent) },
    ],
  },
  { path: '**', redirectTo: '' },
];
