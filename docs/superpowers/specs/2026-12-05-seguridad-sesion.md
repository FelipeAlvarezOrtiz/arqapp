# Seguridad de la sesión: límite de intentos y deuda pendiente

Fecha: 2026-12-05 · Estado: implementado el 2026-12-05, salvo 2.4 (a decidir) y 2.5 (para el despliegue).

## Contexto

La autenticación del MVP ya cumple lo básico:

- **Navegador:** cookie de Identity `arqapp.sesion`, con `HttpOnly`, `Secure` y `SameSite=Strict` y sin persistir entre sesiones del navegador (`api/Program.cs`). No hay JWT, a propósito: un token en el navegador queda expuesto a XSS y la regla del proyecto lo prohíbe.
- **CSRF:** las peticiones que modifican datos bajo `/api` exigen el header `X-ArqApp: 1` (`api/Auth/CsrfHeaderMiddleware.cs`).
- **MCP:** token Bearer opaco de 32 bytes aleatorios. Solo se guarda su hash SHA-256; se puede revocar y vencer. Una cookie no autentica en `/mcp` (`api/Mcp/TokenMcpHandler.cs`).
- **Bloqueo por cuenta:** tras 5 intentos fallidos (Identity Lockout).
- **Interfaz:** cerrar sesión pide confirmación (`web/src/app/shell/shell.component.ts`, con `ConfirmarDialog`).

Este documento especifica el límite de intentos de inicio de sesión (punto 1) y deja registrada la deuda que falta para un nivel alto de seguridad (punto 2).

---

## 1. Límite de intentos de inicio de sesión

### Problema

El bloqueo actual es por cuenta. Un atacante puede probar una contraseña común contra muchas cuentas (*password spraying*) sin bloquear ninguna, o forzar el bloqueo de cuentas ajenas a propósito. Falta un límite por cliente.

### Diseño

Se usa el rate limiter de ASP.NET Core (`Microsoft.AspNetCore.RateLimiting`), que viene en el framework. No hace falta ninguna dependencia.

- **Política `login`:** ventana fija particionada por `HttpContext.Connection.RemoteIpAddress`; si la IP no se conoce, la partición es `"desconocida"`. El valor por defecto es 10 intentos por minuto, sin cola.
- **Configuración:** `Seguridad:LoginPorMinuto` en `appsettings.json`, para poder cambiarla sin recompilar y subirla en las pruebas.
- **Endpoints:** `.RequireRateLimiting("login")` solo en `POST /api/auth/login` y `POST /api/auth/primera-cuenta`. El resto de la API no se limita.
- **Rechazo:** responde 429 con el header `Retry-After` y un ProblemDetails cuyo `detail` dice "Demasiados intentos. Espera un minuto y vuelve a intentar." (con `OnRejected`). Con un ProblemDetails, el `mensajeError` del front lo muestra sin cambios.
- **Pipeline:** `app.UseRateLimiter()` junto a `UseAuthentication`, antes de mapear los endpoints. `WebApplication` ya agrega el ruteo al inicio, así que las políticas por endpoint funcionan.

### Archivos

| Archivo | Cambio |
|---|---|
| `api/Program.cs` | `AddRateLimiter` con la política y `OnRejected`; `UseRateLimiter()` |
| `api/Auth/AuthEndpoints.cs` | `.RequireRateLimiting("login")` en los dos endpoints |
| `api/appsettings.json` | `"Seguridad": { "LoginPorMinuto": 10 }` |
| `api.tests/Infra/ApiFactory.cs` | Subir `Seguridad:LoginPorMinuto` (por ejemplo, a 100000): en `TestServer` todas las peticiones llegan sin IP, caen en la misma partición y las 168 pruebas inician sesión |
| `web/src/app/login/login.component.ts` | Solo si `mensajeError` no muestra el `detail` del 429; si lo muestra, nada |

### Prueba

Una sola prueba nueva en `api.tests/AuthTests.cs`, con una fábrica que deje el límite en 3: el cuarto `POST /api/auth/login` responde 429 y trae `Retry-After`.

### Riesgos y límites

- **Detrás de un proxy o balanceador** (IIS + F5 en Andina) todas las peticiones llegan con la IP del proxy y el límite sería global. Ese día se agrega `UseForwardedHeaders` con los proxies conocidos (`KnownProxies`). No se hace ahora porque en local no aplica.
- **No frena ataques distribuidos** desde muchas IP. Para eso está el bloqueo por cuenta; las dos medidas se complementan.
- **Particiones en memoria:** con varias instancias de la API, cada una lleva su propio conteo. Es aceptable para una herramienta interna.

### Hecho cuando

El cuarto intento en la prueba da 429, las pruebas existentes siguen en verde (`dotnet test arqapp.slnx`) y en el navegador el login muestra el mensaje de espera tras 10 intentos fallidos.

---

## 2. Deuda de seguridad

Va ordenada por prioridad. Cada punto es chico (menos de 20 líneas) y se puede tomar por separado.

### 2.1 El logout no invalida la cookie en el servidor — alta

**Problema:** la cookie de Identity es un ticket cifrado y autocontenido. `SignOutAsync` solo le pide al navegador que la borre: si alguien la robó antes, le sigue sirviendo hasta que vence. El vencimiento por defecto es de 14 días y se renueva con el uso (*sliding*).
**Cambio:**
- En `/api/auth/logout`, llamar a `UserManager.UpdateSecurityStampAsync(usuario)` antes de `SignOutAsync`.
- Bajar el `SecurityStampValidatorOptions.ValidationInterval` (por ejemplo, a 1 minuto) para que el sello nuevo invalide pronto las cookies viejas. Esto también hace que un cambio de rol o una baja se apliquen en minutos y no en 30.
- `ConfigureApplicationCookie`: `ExpireTimeSpan = 8 h` con `SlidingExpiration = true`.
**Costo:** un poco más de consultas a la base (una por request y por intervalo, para validar el sello).
**Prueba:** iniciar sesión, guardar la cookie, cerrar sesión y repetir una petición con la cookie guardada: debe dar 401.

### 2.2 Cabeceras de seguridad — alta

**Problema:** la API sirve la SPA (ADR 0009) sin CSP ni otras cabeceras defensivas. La CSP es la principal defensa contra XSS.
**Cambio:** un middleware en línea en `Program.cs` que agregue:
- `Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`. Hay que revisar en el navegador qué exige Syncfusion (estilos en línea, `data:`) y ajustar sin abrir `script-src`.
- `X-Content-Type-Options: nosniff`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `Permissions-Policy: camera=(), microphone=(), geolocation=()`

En desarrollo, el servidor de Angular (`npm start`) no pasa por este middleware; se verifica con la SPA servida por la API.
**Prueba:** una petición a `/` trae las cuatro cabeceras.

### 2.3 HTTPS obligatorio — media

**Problema:** no hay `UseHttpsRedirection()` ni `UseHsts()`. La cookie ya es `Secure`, pero la primera visita por HTTP queda expuesta a un *downgrade*.
**Cambio:** `app.UseHttpsRedirection()` siempre y `app.UseHsts()` fuera de Development. Si TLS termina en el F5 o en IIS, se configura allí y este punto se documenta en lugar de implementarse.

### 2.4 El login revela qué cuentas existen — media

**Problema:** el 423 "Cuenta bloqueada" solo puede aparecer para un email que existe, así que permite enumerar cuentas.
**Cambio:** responder 401 con el mismo mensaje genérico también cuando la cuenta está bloqueada. Si se quiere avisar al usuario legítimo, se hace por otro canal (correo), que hoy no existe. Hay que ajustar la prueba de bloqueo en `api.tests/AuthTests.cs`.
**A decidir:** se pierde el aviso de bloqueo en la interfaz. Para una herramienta interna puede preferirse mantenerlo.

### 2.5 Claves de Data Protection persistentes — media, solo para despliegue

**Problema:** las cookies se cifran con las claves de Data Protection. Si no se persisten, cada reinicio o cada instancia nueva invalida todas las sesiones. Si se persisten sin protección, quien lea las claves puede falsificar cookies.
**Cambio:** `AddDataProtection().PersistKeysToDbContext<AppDbContext>()` (en la misma base) o a una carpeta protegida en el servidor, con `SetApplicationName("arqapp")`. En Windows/IIS, `ProtectKeysWithDpapi()`.

### 2.6 Política de contraseñas — baja

**Problema:** se usan los valores por defecto de Identity (6 caracteres, con mayúscula, número y símbolo). NIST 800-63B recomienda priorizar el largo sobre la composición.
**Cambio:** `RequiredLength = 12`. Hay que revisar que la contraseña de la demo (`Demo-Andina1`, de 12 caracteres) siga siendo válida.

### Fuera de alcance

- MFA y SSO corporativo (Entra ID): se evalúan si Andina adopta la herramienta.
- Rotación de tokens MCP: ya se pueden revocar y hacer vencer.
- Auditoría de accesos: las operaciones ya quedan firmadas por usuario; los inicios de sesión no se registran.
