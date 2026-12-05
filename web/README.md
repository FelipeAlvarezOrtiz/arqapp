# web

Angular (standalone + signals) con Syncfusion Diagram. Comandos: `npm start`, `npm run build`, `npm test`, `npm run api` (regenera el cliente desde `openapi/api.json`).

La clave de Syncfusion no se versiona: `scripts/licencia.mjs` la toma de la variable de entorno `SYNCFUSION_LICENSE` y genera `src/app/licencia.generated.ts` (ignorado por git). Sin la variable, Syncfusion muestra su aviso de prueba.
