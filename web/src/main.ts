import { bootstrapApplication } from '@angular/platform-browser';
import { registerLicense } from '@syncfusion/ej2-base';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { LICENCIA } from './app/licencia.generated';

if (LICENCIA) registerLicense(LICENCIA);

bootstrapApplication(App, appConfig)
  .catch((err) => console.error(err));
