# Despliegue en MonsterASP (API y base) y Vercel (frontend)

Estado: preparado, no ejecutado. No se creó ningún servicio, no se cargaron secretos y no se copiaron datos. Cada paso que toca un proveedor requiere la autorización del líder técnico.

Documentación consultada el 2026-12-08. Volver a comprobarla antes de publicar, porque los planes cambian.

## 1. Compatibilidad y qué comprobar en el plan

| Tema | Qué dice el proveedor | Qué comprobar en su cuenta |
|---|---|---|
| .NET | El plan gratuito de MonsterASP lista .NET 8, 9, 10 y 11. La API usa .NET 10 (`net10.0`, SDK 10.0.404). | Que el sitio tenga .NET 10 seleccionado. |
| SQL Server | SQL Server 2025, 1 base de 1 GB en el plan gratuito, nivel de compatibilidad configurable. La base local es SQL Server 2019 (LocalDB) y ocupa 8 MB. | Tamaño libre y versión que muestra el panel. |
| Memoria y reposo | 256 MB por sitio. Sin solicitudes durante 3 horas, el sitio se duerme y la primera solicitud lo vuelve a iniciar. | Que la API arranque dentro de ese límite. La primera solicitud después del reposo es lenta. |
| HTTPS | En el plan gratuito, el certificado del subdominio se pide por ticket de soporte. Let's Encrypt automático es Premium. | Pedir y comprobar HTTPS antes de publicar. Sin HTTPS no se publica: el token viaja de Vercel a la API. |
| Copias de la base | El panel crea y descarga un `.bak`. En el plan gratuito no hay copias automáticas. La restauración de un `.bak` subido figura en el sitio, pero no está confirmado que el plan gratuito la incluya. | Que el panel ofrezca "Restore" para la base. |
| Acceso remoto a la base | Disponible en el plan gratuito: Databases > Users > Remote access. Servidor `dbXXXX.public.databaseasp.net`, puerto 1433. Solo el usuario principal entra con SSMS o sqlcmd. | Activarlo solo mientras se migra o copia, y desactivarlo después. |
| Node en Vercel | Vercel ofrece 22.x, 24.x y 26.x. `package.json` fija `"node": "24.x"`, igual que `.nvmrc` y la CI. | Que el build muestre Node 24. |
| Plan Hobby de Vercel | Gratis, con funciones en una sola región (por defecto `iad1`, Washington). No despliega repositorios privados de una organización; los dos repositorios son públicos. | Los términos de uso no comerciales del plan Hobby y que el autor de los commits sea el dueño de la cuenta. |
| Protección de despliegues | Los proyectos nuevos empiezan con Vercel Authentication. | Que la URL de producción quede pública si así se decide. Las vistas previas pueden quedar protegidas. |

Fuentes:
- MonsterASP: [plan gratuito](https://www.monsterasp.net/ASP.NET-Freehosting/), [.NET 10](https://www.monsterasp.net/.NET10-Hosting/), [SQL Server](https://www.monsterasp.net/MSSQL-Hosting/), [variables de entorno](https://help.monsterasp.net/books/development/page/environment-variables-as-configuration-store), [claves de Data Protection](https://help.monsterasp.net/websites/configuration/data-protection-keys), [reposo](https://help.monsterasp.net/websites/configuration/always-running), [copias](https://help.monsterasp.net/databases/mssql/backup), [acceso remoto](https://help.monsterasp.net/databases/mssql/remote-access), [Web Deploy](https://help.monsterasp.net/websites/deploy/visual-studio), [SMTP](https://help.monsterasp.net/emails/sending-from-applications/smtp-server).
- Vercel: [versiones de Node](https://vercel.com/docs/functions/runtimes/node-js/node-js-versions), [variables de entorno](https://vercel.com/docs/environment-variables), [plan Hobby](https://vercel.com/docs/plans/hobby), [regiones](https://vercel.com/docs/functions/configuring-functions/region), [Vercel Authentication](https://vercel.com/docs/deployment-protection/methods-to-protect-deployments/vercel-authentication).

## 2. Cómo se comunican las partes

```
Navegador ──HTTPS──> Vercel (Next.js, Server Components y Server Actions) ──HTTPS + Bearer──> MonsterASP (API) ──> SQL Server
           cookies httpOnly: inventory_session (token), inventory_branch (local activo)
```

- **Cookies:** el navegador nunca llama a la API. Las cookies son `httpOnly`, `sameSite=lax` y `secure` en producción, porque Next.js corre con `NODE_ENV=production`.
- **JWT:** se firma con HS256 y `Jwt:Key`, y dura 30 minutos. Emisor `Inventory.Api`, audiencia `Inventory.Web`. Para producción hay que generar una clave nueva; nunca reutilizar la de desarrollo.
- **CORS:** solo afecta a llamadas desde un navegador, como Swagger desde otro origen. Igual se configura con la URL pública del frontend.

## 3. Variables de entorno

Ningún valor secreto va en Git ni en este documento.

### API: MonsterASP > sitio > Scripting > Environment variables, luego "Restart application"

| Variable | Valor | Secreto |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | No |
| `ConnectionStrings__Inventory` | Cadena que da el panel para la base. Usar `Encrypt=True`. | Sí |
| `Jwt__Key` | Clave nueva de al menos 32 bytes (ver abajo). | Sí |
| `Cors__AllowedOrigins__0` | `https://<proyecto>.vercel.app` | No |
| `RateLimiting__AuthenticationPermitLimit` | Provisorio `60`. Ver la sección 7.1. | No |

La API requiere `ConnectionStrings:Inventory` y `Jwt:Key`. El registro requiere aprobación de administrador o gerente y no envía correo.

Generar la clave JWT en la PC, sin guardarla en archivos:

```powershell
$bytes = [byte[]]::new(48); [System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes); [Convert]::ToBase64String($bytes) | Set-Clipboard
```

### Frontend: Vercel > proyecto > Settings > Environment Variables, ámbito Production

| Variable | Valor | Secreto |
|---|---|---|
| `API_BASE_URL` | `https://<sitio>.runasp.net` (HTTPS obligatorio) | No, pero no usar `NEXT_PUBLIC_` |
| `ENVIRONMENT_NOTICE` | Opcional. Por ejemplo "Entorno de prueba: los datos cargados son de prueba.", mientras la base tenga datos de prueba. Se muestra en el pie. | No |

Los cambios de variables en Vercel solo valen para despliegues nuevos: después de cambiarlas hay que volver a desplegar. Si falta `API_BASE_URL`, el frontend usa `http://localhost:5080` y falla. Comprobarla antes del primer despliegue.

## 4. Base de datos y migraciones

La API no migra al iniciar. Hay dos caminos, según cómo se carguen los datos (sección 6):

- **Con restauración de la copia saneada (recomendado):** el `.bak` ya trae el esquema y `__EFMigrationsHistory` con las 4 migraciones. No hace falta migrar.
- **Base vacía:** aplicar el script idempotente desde la PC, con el acceso remoto activado:

```powershell
cd D:\Etorrents\TP\Inventory.Api
dotnet ef migrations script --idempotent --configuration Release --project src/Inventory.Data --startup-project src/Inventory.Api -o artifacts/migrations-idempotent.sql
sqlcmd -S dbXXXX.public.databaseasp.net -d <base> -U <usuario> -I -b -i artifacts/migrations-idempotent.sql
```

- `sqlcmd` pide la contraseña si no se pasa `-P`; no escribirla en la línea de comandos.
- `-I` es obligatorio por los índices filtrados.
- `-b` corta ante el primer error.
- El script se puede repetir: solo aplica las migraciones que falten.

Verificar con `scripts/transfer/verify-transfer.sql`, que es de solo lectura, y con `GET /api/ready`. Debe responder 200 y dar 503 si faltan migraciones o no hay conexión.

Antes de cualquier migración posterior sobre una base con datos: en el panel, Backups > Create BAK file > Download, y comprobar el archivo con `RESTORE VERIFYONLY` en la PC.

## 5. Publicación

### API en MonsterASP

1. Elegir .NET 10 en el sitio y pedir por ticket el certificado HTTPS del subdominio.
2. Cargar las variables de la sección 3.
3. Publicar:
   ```powershell
   cd D:\Etorrents\TP\Inventory.Api
   dotnet publish src/Inventory.Api -c Release -o artifacts/publish
   ```
   Subir `artifacts/publish` por Web Deploy (Deploy > Visual Studio access > WebDeploy Enabled > Download publish profile, puerto 8172) o por FTP. El perfil descargado contiene credenciales: no guardarlo en el repositorio.
4. Crear el administrador de producción desde la PC, contra la base remota y con variables solo en esa consola:
   ```powershell
   cd D:\Etorrents\TP\Inventory.Api\src\Inventory.Api
   $env:ASPNETCORE_ENVIRONMENT='Production'; $env:ConnectionStrings__Inventory = Read-Host 'Cadena'; $env:Jwt__Key = Read-Host 'Clave JWT'
   $env:BootstrapAdmin__DisplayName='<nombre>'; $env:BootstrapAdmin__UserName='<usuario>'; $env:BootstrapAdmin__Email='<correo real>'; $env:BootstrapAdmin__Password = Read-Host 'Contraseña'
   dotnet run -c Release -- --initialize-admin
   ```
   - Cerrar la consola al terminar.
   - Solo crea el administrador si no existe ninguno.
   - Usar un nombre de usuario y un correo distintos de las cuentas copiadas.
5. Controles:
   - `https://<sitio>.runasp.net/api/health` responde 200.
   - `/api/ready` responde 200.
   - Login del administrador.
   - Una solicitud sin token responde 401.
   - Swagger en `/swagger` (ver la decisión de la sección 7.3).

### Frontend en Vercel

1. Importar `TransportWorkshop/Inventory.Web` desde GitHub. El framework se detecta como Next.js, con build `npm run build`; la versión de Node sale de `package.json`.
2. Cargar las variables de la sección 3 en Production.
3. Settings > Functions > Function Regions: elegir la región más cercana al centro de datos de MonsterASP. Preguntar a MonsterASP dónde está el servidor; no suponerlo.
4. Desplegar la rama aprobada. Agregar la URL final a `Cors__AllowedOrigins__0` en la API, y reiniciarla.
5. Controles:
   - El build usa Node 24.
   - El login y el cierre de sesión funcionan.
   - Las cookies aparecen como `Secure` y `HttpOnly` en las herramientas del navegador.
   - Cambiar de local.
   - Registrar una entrada de stock de prueba y revertirla.
   - Exportar CSV.
   - Registrar una cuenta y comprobar que un administrador o gerente pueda asignar un local y aprobarla.
   - Reiniciar la API y comprobar que el enlace siga sirviendo (Data Protection).
   - Revisar en celular, en claro y en oscuro.

### Despliegue automático con GitHub Actions

Cada repositorio tiene un solo workflow, `.github/workflows/ci.yml`:

| Evento | Qué corre | ¿Publica? |
|---|---|---|
| Pull request hacia `main` | API: compilación Release con advertencias como errores y pruebas. Web: TypeScript, ESLint y build. | No |
| Push a `main` (merge del PR) | Las mismas verificaciones; si pasan, el job `deploy` | Sí, al entorno `production` |
| Push a cualquier otra rama | Nada | No |

El job `deploy` usa el entorno de GitHub `production` (Settings > Environments): solo acepta la rama `main` y guarda los secretos. Si el entorno tiene revisores obligatorios, el despliegue espera la aprobación en la pestaña Actions.

- **API:** `dotnet publish` dependiente del framework y Web Deploy (puerto 8172, HTTPS) con `msdeploy.exe` del runner Windows. Usa `AppOffline` para liberar los archivos y `DoNotDeleteRule` para no borrar nada del servidor. Después consulta `/api/health` y `/api/ready`. Secretos: `WEBSITE_NAME` (siteXXXX), `SERVER_COMPUTER_NAME` (`https://siteXXXX.siteasp.net:8172`), `SERVER_USERNAME` y `SERVER_PASSWORD`, de Deploy > Visual Studio access con WebDeploy habilitado.
- **Frontend:** Vercel CLI con `vercel pull`, `vercel build --prod` y `vercel deploy --prebuilt --prod`; después consulta `/login`. Secretos: `VERCEL_TOKEN` (Account Settings > Tokens, alcance del equipo del proyecto), `VERCEL_ORG_ID` y `VERCEL_PROJECT_ID` (Project Settings > General).
- Las variables de entorno siguen en los paneles de MonsterASP y Vercel; el workflow no las toca.
- Un push nuevo a `main` no cancela un despliegue en curso: espera su turno.

#### Actualización normal

1. Rama `feature/...`, PR hacia `main`, revisión y verificaciones en verde.
2. Si el frontend necesita endpoints nuevos, publicar primero la API: merge del PR de la API, esperar el despliegue en verde y después merge del PR del frontend.
3. Merge. Comprobar en Actions que `deploy` terminó en verde y que el commit publicado es el del merge.

#### Si falla una verificación

- Falla en el PR: no se publica nada. Corregir en la misma rama.
- Falla `deploy` de la API antes de subir archivos: el sitio sigue con la versión anterior.
- Falla la prueba posterior de la API: revisar el log del job, el sitio en el panel y `/api/ready`. Un 503 suele indicar migraciones pendientes o falta de conexión a la base. Si no se resuelve rápido, revertir.
- Si se cancela el job en medio de Web Deploy, entrar al panel y comprobar que el sitio quedó iniciado (Overview > Start).

#### Actualización con migración

La API nunca migra al iniciar. Si el PR agrega una migración:

1. Antes del merge, revisar el SQL: `dotnet ef migrations script <última aplicada> --idempotent ...` (sección 4). Las migraciones deben ser compatibles con la versión anterior de la API (agregar, no borrar ni renombrar), para que el orden base-luego-código no rompa nada.
2. En el panel: Backups > Create BAK file > Download, y `RESTORE VERIFYONLY` en la PC.
3. Activar el acceso remoto a la base, aplicar el script con `sqlcmd -I -b` y volver a desactivarlo.
4. Merge del PR. El despliegue corre y `/api/ready` debe responder 200.

Con revisores obligatorios en `production`, aprobar el despliegue recién después del paso 3.

#### Reversión

- **API:** Actions > CI > `Re-run jobs` sobre la ejecución de `main` del commit anterior que funcionaba, o revertir el commit con `git revert` y hacer merge. Web Deploy publica esa versión.
- **Frontend:** en Vercel, Deployments > despliegue anterior > Promote to Production (instantáneo), o `git revert` y merge.
- **Base:** solo si una migración dañó datos. Restaurar el `.bak` del paso 2 desde Backups > Restore; el panel hace una copia de seguridad antes. Se pierden los cambios posteriores a la copia. Después volver a publicar la API compatible con esa base.

## 6. Traslado de los datos de prueba

### Origen y destino

| | Origen | Destino |
|---|---|---|
| Servidor | `(localdb)\MSSQLLocalDB` | `dbXXXX.public.databaseasp.net` (dato del panel) |
| Base | `TransportWorkshopInventory` | La base del plan gratuito de MonsterASP |
| Estado | 4 migraciones, 8 MB | A confirmar: vacía o con datos |

No se usan conexiones ni datos de otros proyectos. La carpeta `_respaldo-mongodb-2026-12-04` es de la versión anterior y no entra en el traslado.

### Contenido actual del origen (2026-12-08)

| Tabla | Filas | Se copia |
|---|---|---|
| Companies, Branches | 2, 4 | Sí |
| AspNetRoles | 7 | Sí, incluido el rol personalizado `Supervisor` |
| AspNetUsers, AspNetUserRoles, UserBranches | 16, 17, 24 | Sí, saneadas (ver abajo) |
| Categories, Clients | 11, 8 | Sí. Los CUIT y contactos son de prueba. |
| Parts, Vehicles, WorkOrders, StockMovements | 147, 65, 102, 447 | Sí. El stock coincide con la suma del historial en los 147 repuestos. |
| AuditEntries | 477 | Sí. Resúmenes sin contraseñas. |
| AspNetUserTokens, Logins, Claims, RoleClaims | 0 | Se vacían igual |

Las cuentas no se pueden omitir: movimientos, órdenes y auditoría guardan quién hizo cada cosa, con claves foráneas a `AspNetUsers`. Por eso se copian saneadas:

- Las 16 contraseñas comparten una clave de prueba conocida. Se borran todos los `PasswordHash` y se renuevan los sellos de seguridad.
- Todas las cuentas quedan deshabilitadas. El administrador de producción habilita solo las que se vayan a usar y les asigna una contraseña nueva desde Administración > Usuarios.
- Se quita el rol Administrador de las 2 cuentas copiadas, para que `--initialize-admin` cree el administrador real. La que solo tenía ese rol pasa a Consulta.
- Los 16 correos son `@taller.test`, un dominio reservado que no recibe correo, así que no se puede enviar nada a terceros por error.
- Las cuentas `prueba.correo` y `ana.prueba.x` (creadas en las pruebas) se copian deshabilitadas. Se pueden borrar después si no tienen movimientos.

### Procedimiento

Se hace en la PC hasta el paso 5. Nada se ejecuta sobre MonsterASP sin autorización.

1. **Copia de seguridad del origen** (solo lectura sobre la base original; `COPY_ONLY` no altera la cadena de copias):
   ```powershell
   New-Item -ItemType Directory -Force D:\Etorrents\TP\respaldos
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "BACKUP DATABASE [TransportWorkshopInventory] TO DISK = N'D:\Etorrents\TP\respaldos\TransportWorkshopInventory-20261208.bak' WITH COPY_ONLY, INIT, CHECKSUM"
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "RESTORE VERIFYONLY FROM DISK = N'D:\Etorrents\TP\respaldos\TransportWorkshopInventory-20261208.bak' WITH CHECKSUM"
   ```
2. **Copia de exportación local**, una base nueva; la original no se toca. Leer primero los nombres lógicos con `RESTORE FILELISTONLY FROM DISK = N'...bak'`, luego:
   ```powershell
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "RESTORE DATABASE [TransportWorkshopInventory_Export] FROM DISK = N'D:\Etorrents\TP\respaldos\TransportWorkshopInventory-20261208.bak' WITH MOVE N'<datos>' TO N'D:\Etorrents\TP\respaldos\Export.mdf', MOVE N'<log>' TO N'D:\Etorrents\TP\respaldos\Export_log.ldf', CHECKSUM"
   ```
3. **Sanear la copia.** El script se niega a correr en otra base y hace todo en una transacción:
   ```powershell
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d TransportWorkshopInventory_Export -E -I -b -i scripts\transfer\sanitize-export-copy.sql
   sqlcmd -S "(localdb)\MSSQLLocalDB" -d TransportWorkshopInventory_Export -E -I -W -i scripts\transfer\verify-transfer.sql
   ```
   Esperado:
   - Las mismas filas que la tabla de arriba.
   - `cuentas_con_clave = 0`, `cuentas_habilitadas = 0`, `administradores = 0`.
   - `repuestos_con_stock_distinto_al_historial = 0`.
4. **Copia saneada para subir:**
   ```powershell
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "BACKUP DATABASE [TransportWorkshopInventory_Export] TO DISK = N'D:\Etorrents\TP\respaldos\Pañol-export-20261208.bak' WITH COPY_ONLY, INIT, CHECKSUM"
   ```
   Este archivo no tiene contraseñas, pero sí nombres y datos de prueba: no subirlo a Git ni compartirlo.
5. **Revisar el destino.** Con autorización: Databases > la base > comprobar que esté vacía. Si tiene datos, crear y descargar su `.bak` (Backups > Create BAK file > Download), comprobarlo con `RESTORE VERIFYONLY`, y **detenerse a pedir confirmación**: restaurar reemplaza todo su contenido.
6. **Cargar en MonsterASP**, con autorización: en el panel, restaurar `Pañol-export-20261208.bak` sobre la base. Si el plan gratuito no ofrece restaurar, el camino alternativo es aplicar las migraciones (sección 4) y cargar los datos con un script de solo datos generado desde la copia saneada (SSMS > Tasks > Generate Scripts > Data only). Ese camino es más largo y necesita revisión aparte.
7. **Verificar en el destino**, con el acceso remoto activado:
   ```powershell
   sqlcmd -S dbXXXX.public.databaseasp.net -d <base> -U <usuario> -I -W -i scripts\transfer\verify-transfer.sql
   ```
   Mismos resultados que en el paso 3. Después: `/api/ready` responde 200, se crea el administrador (sección 5) y se revisan desde la interfaz un repuesto con historial, una orden cerrada, el historial de un vehículo y la auditoría.
8. Desactivar el acceso remoto a la base y borrar de la PC la copia de exportación cuando ya no haga falta.

### Si algo falla

- **Antes del paso 6:** el destino no cambió. Se corrige y se repite desde el paso 2. La base original nunca se modifica.
- **Falla la restauración:** el destino queda como antes o en estado de restauración. Reintentar o restaurar el `.bak` del destino tomado en el paso 5.
- **La verificación del paso 7 no coincide:** no abrir el sitio. Restaurar el `.bak` previo del destino, o repetir el paso 6, e investigar.
- **Interrupción a mitad del saneamiento:** `XACT_ABORT` revierte la transacción y la copia queda como estaba. Repetir el paso 3.

## 7. Propuestas y decisiones pendientes (requieren revisión)

### 7.1 Límite de intentos de login detrás de Vercel

- **Problema:** el limitador `Authentication` cuenta por IP de origen (`RemoteIpAddress`). En producción todas las solicitudes llegan a la API desde las IP de Vercel, así que el límite de 10 por minuto se comparte entre todos los usuarios.
- **Provisorio sin cambiar código:** subir `RateLimiting__AuthenticationPermitLimit` (por ejemplo a 60). El bloqueo por cuenta, de 5 intentos fallidos y 5 minutos, sigue protegiendo cada cuenta.
- **Propuesta** (cambia el contrato entre frontend y API):
  - El frontend envía la IP del cliente en un encabezado junto con una clave compartida `INTERNAL_PROXY_KEY`, variable de servidor en Vercel y en MonsterASP.
  - La API usa ese encabezado para el limitador solo si la clave coincide.
- **No implementado.**

### 7.2 Aprobación de cuentas

No se envía correo. Un administrador o gerente debe revisar cada solicitud y asignar un local antes de aprobarla.

### 7.3 Otras decisiones

- **Swagger y OpenAPI** quedan públicos en producción (`/swagger`, `/openapi/v1.json`). No exponen datos sin token, pero publican el contrato. Decidir si se limitan a Development.
- **Contraseñas:** la regla actual es solo de longitud (12 a 256 caracteres) y acepta, por ejemplo, 12 letras iguales. Decidir si se agrega una lista de contraseñas comunes o requisitos de composición.
- **Plan Hobby de Vercel:** confirmar que el uso académico entra en sus términos.
