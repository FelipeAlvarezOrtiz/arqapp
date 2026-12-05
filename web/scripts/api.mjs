// Genera el cliente de Angular desde openapi/api.json. .NET 11 escribe OpenAPI 3.2 y ng-openapi-gen solo lee 3.0/3.1:
// se baja la versión en una copia temporal (el archivo versionado no se toca).
import { mkdtempSync, readFileSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { spawnSync } from 'node:child_process';

const dir = mkdtempSync(join(tmpdir(), 'arqapp-api-'));
const copia = join(dir, 'api.json');
const doc = JSON.parse(readFileSync(new URL('../openapi/api.json', import.meta.url), 'utf8'));
doc.openapi = '3.1.0';
writeFileSync(copia, JSON.stringify(doc));
const r = spawnSync('npx', ['ng-openapi-gen', '--input', copia], { stdio: 'inherit', shell: true });
rmSync(dir, { recursive: true, force: true });
process.exit(r.status ?? 1);
