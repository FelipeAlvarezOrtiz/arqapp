import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { SesionService } from './sesion.service';

const MUTACIONES = ['POST', 'PUT', 'PATCH', 'DELETE'];

/// Agrega X-ArqApp a toda mutación (la API lo exige) y manda a /login ante un 401.
export const csrfInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const sesion = inject(SesionService);
  const r = MUTACIONES.includes(req.method) ? req.clone({ setHeaders: { 'X-ArqApp': '1' } }) : req;
  return next(r).pipe(
    catchError((e: unknown) => {
      if (e instanceof HttpErrorResponse && e.status === 401 && !req.url.includes('/api/auth/')) {
        sesion.usuario.set(null);
        void router.navigate(['/login'], { queryParams: { volver: router.url } });
      }
      return throwError(() => e);
    }),
  );
};
