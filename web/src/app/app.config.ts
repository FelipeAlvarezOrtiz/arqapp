import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { provideApiConfiguration } from './api/api-configuration';
import { csrfInterceptor } from './core/csrf.interceptor';
import { SesionService } from './core/sesion.service';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withInterceptors([csrfInterceptor])),
    provideApiConfiguration(''), // mismo origen: la API sirve la SPA (o el proxy en desarrollo)
    provideAppInitializer(() => inject(SesionService).cargar()),
  ],
};
