import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { esAdmin, puedeGobernar } from './permisos';
import { SesionService } from './sesion.service';

export const authGuard: CanActivateFn = (_route, state) => {
  const router = inject(Router);
  return inject(SesionService).usuario() ? true : router.createUrlTree(['/login'], { queryParams: { volver: state.url } });
};

/// Solo Administrador; los demás vuelven al inicio. La API es la que hace cumplir el permiso.
export const adminGuard: CanActivateFn = () => esAdmin(inject(SesionService).usuario()?.rol) ? true : inject(Router).createUrlTree(['/']);

/// Administrador y Arquitecto (p. ej. editar la wiki); los demás vuelven a la ayuda.
export const gobernarGuard: CanActivateFn = () => puedeGobernar(inject(SesionService).usuario()?.rol) ? true : inject(Router).createUrlTree(['/ayuda']);
