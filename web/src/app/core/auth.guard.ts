import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SesionService } from './sesion.service';

export const authGuard: CanActivateFn = (_route, state) => {
  const router = inject(Router);
  return inject(SesionService).usuario() ? true : router.createUrlTree(['/login'], { queryParams: { volver: state.url } });
};
