// Genera src/app/licencia.generated.ts desde SYNCFUSION_LICENSE (nunca versionado).
// Sin la variable exporta '' y Syncfusion muestra su aviso de prueba.
import { writeFileSync } from 'node:fs';
const clave = (process.env.SYNCFUSION_LICENSE ?? '').trim();
writeFileSync(new URL('../src/app/licencia.generated.ts', import.meta.url),
  `// Generado por scripts/licencia.mjs. No editar ni versionar.\nexport const LICENCIA = ${JSON.stringify(clave)};\n`);
