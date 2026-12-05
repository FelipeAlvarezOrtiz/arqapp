import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { esAdmin } from './permisos';
import { SesionService } from './sesion.service';

export const authGuard: CanActivateFn = (_route, state) => {
  const router = inject(Router);
  return inject(SesionService).usuario() ? true : router.createUrlTree(['/login'], { queryParams: { volver: state.url } });
};

/// Solo Administrador; los demás vuelven al inicio. La API es la que hace cumplir el permiso.
export const adminGuard: CanActivateFn = () => esAdmin(inject(SesionService).usuario()?.rol) ? true : inject(Router).createUrlTree(['/']);
