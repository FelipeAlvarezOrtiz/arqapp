import { Routes } from '@angular/router';
import { authGuard } from './core/auth.guard';
import { LoginComponent } from './login/login.component';
import { PendienteComponent } from './paginas/pendiente.component';
import { ShellComponent } from './shell/shell.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', component: PendienteComponent, data: { titulo: 'Inicio' } },
      { path: 'disenos/:id', component: PendienteComponent, data: { titulo: 'Diseño' } },
      { path: 'catalogo', component: PendienteComponent, data: { titulo: 'Catálogo' } },
      { path: 'perfil', component: PendienteComponent, data: { titulo: 'Perfil' } },
      { path: 'admin', component: PendienteComponent, data: { titulo: 'Administración' } },
    ],
  },
  { path: '**', redirectTo: '' },
];
