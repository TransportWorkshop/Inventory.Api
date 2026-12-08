# Inventory.Api

API de gestión de inventario de repuestos para un taller de transporte. Es un proyecto académico con datos ficticios.

El frontend está en el repositorio independiente **Inventory.Web**. La coordinación del equipo está en [PLAN_TRABAJO.md](PLAN_TRABAJO.md) y las reglas de código en [AGENTS.md](AGENTS.md).

## Arquitectura

| Proyecto | Responsabilidad |
|---|---|
| `src/Inventory.Entities` | Entidades (`Part`, `Category`, `Vehicle`, `WorkOrder`, `StockMovement`, `AppUser`, `AppRole`) y contratos DTO con validaciones en español. |
| `src/Inventory.Data` | `InventoryDbContext` (EF Core + Identity), índices, restricciones, colaciones, migraciones y repositorios con interfaz (`ICategoryRepository`, `IPartRepository`, `IVehicleRepository`, `IWorkOrderRepository`, `IStockMovementRepository`, `IAccountRepository`, `IDatabaseRepository`). |
| `src/Inventory.Services` | Reglas de negocio detrás de interfaces (`IPartService`, `IStockService`, etc.). Usan solo repositorios. Todo se registra por constructor en `AddInventoryServices`, llamado desde `Program.cs`. |
| `src/Inventory.Api` | Controladores, JWT, Swagger, CORS, límites de intentos y ProblemDetails. |
| `tests/Inventory.Api.Tests` | Pruebas de integración con `WebApplicationFactory` contra SQL Server real. |

Dependencias: Api → Services → Data → Entities. Los controladores usan servicios y los servicios usan repositorios; ninguno recibe el `DbContext`. Los repositorios son específicos por agregado, no genéricos, y comparten el `DbContext` del request: una transacción abierta con `IDatabaseRepository` cubre a todos, lo que mantiene atómicos el cambio de stock y su movimiento.

Reglas de datos aplicadas en la base:

- Código de repuesto, nombre de categoría y patente únicos, sin distinguir mayúsculas.
- Correo y nombre de usuario únicos.
- `Stock >= 0`, `MinimumStock >= 0` y `Quantity <> 0` como restricciones `CHECK`.
- Índice único filtrado sobre `ReversesId`: un movimiento solo puede revertirse una vez.
- Claves foráneas sin borrado en cascada sobre datos con historial.

## Requisitos

- SDK de .NET 10 (ver `global.json`).
- SQL Server LocalDB (se instala con Visual Studio, carga de trabajo "Desarrollo de ASP.NET y web") u otra instancia de SQL Server 2019 o superior.
- Herramienta de EF Core: `dotnet tool install --global dotnet-ef --version 10.0.0`.
- Docker no es necesario.

## Puesta en marcha local

Todos los comandos se ejecutan desde la raíz del repositorio.

1. Comprobar LocalDB:

   ```powershell
   sqllocaldb info MSSQLLocalDB
   sqllocaldb start MSSQLLocalDB
   ```

2. Crear la clave de firma JWT en user-secrets. El script no muestra la clave y no reemplaza una existente:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\setup-development.ps1
   ```

3. Aplicar las migraciones. Crea la base `TransportWorkshopInventory` si no existe; no borra datos:

   ```powershell
   dotnet ef database update --project src/Inventory.Data --startup-project src/Inventory.Api
   ```

4. Crear el primer administrador (ver la sección siguiente).

5. Ejecutar la API:

   ```powershell
   dotnet run --project src/Inventory.Api --launch-profile http
   ```

   Queda en `http://localhost:5080`. Swagger UI en `/swagger` y OpenAPI en `/openapi/v1.json`.

La cadena de conexión de desarrollo está en `appsettings.Development.json` y usa autenticación integrada de Windows, sin usuario ni contraseña. Para otra instancia, sobrescribirla con user-secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:Inventory" "<cadena de conexión>" --project src/Inventory.Api
```

## Configuración

| Clave | Dónde | Descripción |
|---|---|---|
| `ConnectionStrings:Inventory` | Development: `appsettings.Development.json`; despliegue: variable `ConnectionStrings__Inventory` | Obligatoria. La API no arranca sin ella. |
| `Jwt:Key` | user-secrets o variable `Jwt__Key` | Obligatoria, al menos 32 bytes. En `appsettings.json` figura vacía solo como referencia del nombre; el valor nunca va en Git. |
| `Jwt:Issuer`, `Jwt:Audience` | `appsettings.json` | `Inventory.Api` e `Inventory.Web`. Se validan en cada solicitud. |
| `Jwt:DurationMinutes` | `appsettings.json` | Vigencia del token, 30 minutos. |
| `Cors:AllowedOrigins` | `appsettings.*.json` o `Cors__AllowedOrigins__0` | Orígenes del navegador permitidos. En desarrollo, `http://localhost:3000`. |
| `RateLimiting:AuthenticationPermitLimit` | `appsettings.json` | Intentos por minuto y por IP en registro y login. 10 por defecto. |
| `BootstrapAdmin:*` | user-secrets o variables de entorno | Solo para `--initialize-admin`. |
| `AccountEmail:FrontendUrl` | `appsettings.*.json` o `AccountEmail__FrontendUrl` | Obligatoria. Base del enlace de confirmación (`{FrontendUrl}/confirmar?usuario=…&codigo=…`). En desarrollo, `http://localhost:3000`. |
| `Email:From` | `appsettings.*.json` o `Email__From` | Obligatoria. Remitente de los correos. |
| `Email:PickupDirectory` | `appsettings.Development.json` | En desarrollo los correos no se envían: quedan como archivos `.eml` en `artifacts/mail`. |
| `Email:Host`, `Email:Port`, `Email:EnableSsl`, `Email:UserName`, `Email:Password` | user-secrets o variables `Email__*` | SMTP real cuando no hay `PickupDirectory`. Puerto 587 y SSL por defecto. La contraseña nunca va en Git. |
| `DataProtection:KeysPath` | Variable `DataProtection__KeysPath` en despliegue | Opcional. Carpeta donde se guardan las claves de Data Protection; sin ella los enlaces de confirmación pendientes dejan de servir al reiniciar en hostings que no cargan el perfil del usuario. |

## Migraciones

- Las migraciones están en `src/Inventory.Data/Migrations`. La inicial es `InitialCreate`: tablas de Identity, catálogo, flota, movimientos, índices, restricciones y los roles `Administrator` y `User`.
- La API no aplica migraciones al iniciar. `/api/ready` responde 503 si hay migraciones pendientes.
- `OrganizationAuditAndClients` agrega empresas, locales, acceso de usuarios por local, clientes, auditoría, los roles `Manager`, `StoreKeeper`, `WorkshopChief` y `Mechanic`, y el cierre de órdenes (`ClosedById`, `ClosedAt`). Asigna los repuestos y vehículos existentes al "Local inicial" de la "Empresa inicial" y da acceso a ese local a todas las cuentas existentes.
- `WorkOrderStartedBy` agrega `StartedById` y `StartedAt` a las órdenes y los completa desde la auditoría para las órdenes ya iniciadas.
- Crear una migración nueva:

  ```powershell
  dotnet ef migrations add <NombreEnIngles> --project src/Inventory.Data --startup-project src/Inventory.Api
  ```

  Luego quitar de los archivos generados los comentarios XML `/// <inheritdoc />`, conservando `// <auto-generated />`.
- Para despliegue, generar un script idempotente, revisarlo y aplicarlo con una cuenta que tenga permisos de esquema:

  ```powershell
  dotnet ef migrations script --idempotent --project src/Inventory.Data --startup-project src/Inventory.Api --output artifacts/migrate.sql
  ```

- Nunca borrar ni recrear una base existente para resolver errores de migración.

## Primer administrador

El registro público siempre asigna el rol `User`. El primer administrador se crea con un comando explícito e idempotente:

```powershell
dotnet user-secrets set "BootstrapAdmin:Email" "admin@taller.test" --project src/Inventory.Api
dotnet user-secrets set "BootstrapAdmin:UserName" "admin" --project src/Inventory.Api
dotnet user-secrets set "BootstrapAdmin:DisplayName" "Administración del taller" --project src/Inventory.Api
dotnet user-secrets set "BootstrapAdmin:Password" "<contraseña de al menos 12 caracteres>" --project src/Inventory.Api
dotnet run --project src/Inventory.Api -- --initialize-admin
```

- Si ya existe algún administrador, no modifica ningún usuario e informa "Ya existe un administrador".
- Si el correo o el usuario ya pertenecen a otra cuenta, no la modifica y termina con error.
- Después de crearlo conviene borrar la contraseña de user-secrets: `dotnet user-secrets remove "BootstrapAdmin:Password" --project src/Inventory.Api`.
- En despliegue se ejecuta una vez con variables `BootstrapAdmin__*` y luego se eliminan.

El sistema no permite quedarse sin administradores: un administrador no puede quitarse el rol ni deshabilitarse a sí mismo, y no se puede deshabilitar ni quitar el rol al último administrador habilitado. La comprobación usa un bloqueo de aplicación de SQL Server para evitar carreras.

## Autenticación

- `POST /api/auth/register` con `{ displayName, userName, email, password }`. Contraseña de 12 a 256 caracteres. Responde 201 con `UserResponse`. El rol lo asigna el servidor. La cuenta queda sin confirmar y se envía un correo con el enlace de confirmación, que vence en 24 horas.
- `POST /api/auth/confirm-email` con `{ userId, code }`: 204 si el código es válido; 400 "El enlace de confirmación no es válido o venció. Pida uno nuevo." si no.
- `POST /api/auth/resend-confirmation` con `{ email }`: siempre 202, exista o no la cuenta. Solo envía si la cuenta está habilitada y sin confirmar.
- Login de una cuenta sin confirmar, con la contraseña correcta: 403 "Confirme su correo antes de ingresar…". Las cuentas que crea un administrador o gerente quedan confirmadas. La migración `ConfirmExistingAccounts` marcó como confirmadas las cuentas que ya existían.
- `POST /api/auth/login` con `{ identifier, password }`, donde `identifier` es correo o nombre de usuario. Responde `{ accessToken, tokenType: "Bearer", expiresAt, user }`.
- `GET /api/auth/me` con `Authorization: Bearer <token>` devuelve el usuario actual con sus roles.
- Credenciales incorrectas, cuenta inexistente o deshabilitada: siempre 401 "Credenciales incorrectas". Tras 5 intentos fallidos la cuenta se bloquea 5 minutos.
- El token se firma con HS256 y se validan firma, emisor, audiencia y vencimiento. En cada solicitud la API comprueba en la base que el usuario siga habilitado y que su sello de seguridad no haya cambiado; los roles se leen de la base, no del token.
- Vencimiento y cierre de sesión: el token dura 30 minutos y no se renueva. El cierre de sesión borra el token en el cliente (la cookie del frontend). No existe revocación individual de tokens: un token copiado sigue siendo válido hasta vencer, salvo que el usuario cambie de contraseña o sea deshabilitado, porque eso invalida todos sus tokens.
- Swagger UI tiene el botón **Authorize** para pegar el token.

## Permisos

Políticas en `AuthSetup`. Cualquier cuenta autenticada consulta los datos de su local activo.

| Acción | Roles |
|---|---|
| Repuestos, categorías, entradas, ajustes y reversiones (`Catalog`) | `Administrator`, `Manager`, `StoreKeeper` |
| Salidas a órdenes (`StockExit`) | `Catalog` más `WorkshopChief` y `Mechanic`. El mecánico solo registra salidas en órdenes que él pasó a En curso (403 en otro caso). |
| Vehículos, órdenes, cierre de órdenes y clientes (`Fleet`) | `Administrator`, `Manager`, `WorkshopChief` |
| Pasar una orden a En curso (`WorkProgress`) | `Fleet` más `Mechanic` |
| Auditoría, usuarios y consulta de roles y empresas (`Management`) | `Administrator`, `Manager`. El gerente no asigna los roles `Administrator` ni `Manager` ni modifica esas cuentas (403). |
| Alta y edición de roles, empresas y locales (`Administrator`) | `Administrator` |

Sin token o con token inválido: 401. Sin el rol: 403.

## Empresas y locales

- Cada local tiene su propio catálogo de repuestos, stock, vehículos y órdenes. Los filtros globales de `InventoryDbContext` aplican el local activo de la petición; si no hay local, no devuelven nada.
- El local activo sale del encabezado `X-Branch-Id`. El middleware `UseBranchContext` lo valida contra los locales de la cuenta: administradores y gerentes acceden a todos los habilitados, el resto a los asignados en `UserBranches`. Si falta o no corresponde, usa el primero accesible.
- Un registro de otro local responde 404. Categorías y clientes son compartidos entre locales.
- Las cuentas creadas desde el registro público no tienen local hasta que un administrador se lo asigne.

## Auditoría

- `AuditEntries` registra quién, cuándo, qué acción y sobre qué registro, con un resumen sin contraseñas. Se escribe desde los servicios.
- Cubre usuarios (alta, edición, habilitación, contraseña), roles, repuestos (alta, edición, eliminación), categorías, vehículos, órdenes (alta, edición, cambio de estado), clientes, empresas y locales. Los movimientos de stock conservan su propio historial.

## Endpoints

Los listados aceptan `page` (desde 1) y `pageSize` (1 a 100, 20 por defecto) y devuelven `{ items, page, pageSize, total }`.

| Método y ruta | Descripción |
|---|---|
| `GET /api/health` | La API responde. |
| `GET /api/ready` | Conexión a SQL Server y migraciones al día; 503 si no. |
| `GET /api/categories?search&isEnabled` | Listado. |
| `GET /api/categories/{id}` | Detalle. |
| `POST /api/categories`, `PUT /api/categories/{id}` | `{ name }`. Nombre único. |
| `PUT /api/categories/{id}/status` | `{ isEnabled }`. |
| `GET /api/parts?search&categoryId&isEnabled&lowStock` | Búsqueda por código o nombre; `lowStock=true` filtra habilitados con stock menor o igual al mínimo. |
| `GET /api/parts/{id}` | Detalle con `stock`, `isLowStock` y `categoryName`. |
| `POST /api/parts`, `PUT /api/parts/{id}` | `{ code, name, description, categoryId, unit, location, minimumStock, isEnabled }`. El stock no se edita aquí; un repuesto nuevo empieza en 0. |
| `DELETE /api/parts/{id}` | Solo sin movimientos; si tiene, 409 y se recomienda deshabilitarlo. |
| `POST /api/parts/{id}/movements` | `{ type, quantity, reason, workOrderId }`. |
| `GET /api/movements?partId&type&workOrderId` | Historial, del más reciente al más antiguo. |
| `POST /api/movements/{id}/reversal` | `{ reason }`. Registra el movimiento compensatorio. |
| `GET /api/vehicles?search&isEnabled&clientId`, `GET /api/vehicles/{id}` | Vehículos, con `clientId` y `clientName`. |
| `POST /api/vehicles`, `PUT /api/vehicles/{id}` | `{ plate, internalNumber, brand, model, isEnabled, clientId }`. Patente única; sin `clientId` es flota propia. |
| `GET /api/work-orders?vehicleId&clientId&status`, `GET /api/work-orders/{id}` | Órdenes, con `closedByName`, `closedAt` y `clientName`. |
| `POST /api/work-orders` | `{ vehicleId, description }`. El vehículo debe estar habilitado. |
| `PUT /api/work-orders/{id}` | `{ description }`. No se modifica una orden cerrada. |
| `PUT /api/work-orders/{id}/status` | `{ status }`. Transiciones: `Open` → `InProgress` → `Closed`. |
| `GET /api/dashboard` | `{ partCount, lowStockParts, recentMovements, openOrders, inProgressOrders }`. |
| `GET/POST /api/users`, `GET/PUT /api/users/{id}` | Gestión de cuentas (administrador y gerente; el gerente no toca cuentas ni roles de administrador o gerente). |
| `PUT /api/users/{id}/status`, `PUT /api/users/{id}/password` | Habilitar o deshabilitar y cambiar contraseña. |
| `GET/POST /api/roles`, `GET/PUT /api/roles/{id}` | Consulta de roles (administrador y gerente); alta y edición solo administrador. |
| `GET /api/branches/mine` | `{ activeBranchId, branches }` de la cuenta actual. |
| `GET/POST /api/companies`, `PUT /api/companies/{id}` | Empresas con sus locales: consulta administrador y gerente; alta y edición solo administrador. |
| `POST /api/companies/{id}/branches`, `PUT /api/branches/{id}` | `{ name, address, isEnabled }` (administrador). |
| `GET /api/clients?search&isEnabled`, `GET /api/clients/{id}` | Clientes de servicios a terceros. |
| `POST /api/clients`, `PUT /api/clients/{id}` | `{ name, taxId, contact, isEnabled }`. Nombre único. |
| `GET /api/audit?entityType&entityId` | Auditoría, de la más reciente a la más antigua (administrador y gerente). |

`POST` y `PUT` de `/api/users` aceptan además `branchIds`, y las respuestas de usuarios lo incluyen.

Los enumerados se envían y reciben como texto: `MovementType` = `Entry`, `Exit`, `Adjustment`, `Reversal`; `WorkOrderStatus` = `Open`, `InProgress`, `Closed`. Los identificadores de negocio son `int`; los de usuarios y roles, `Guid`.

## Movimientos de stock

- `Entry`: cantidad positiva, sin orden.
- `Exit`: cantidad positiva que se descuenta; requiere una orden abierta o en curso.
- `Adjustment`: cantidad con signo, distinta de cero, por conteo físico.
- `Reversal`: solo mediante `/api/movements/{id}/reversal`; invierte la cantidad del original. Una reversión no se revierte y un movimiento se revierte una sola vez.
- Cada movimiento guarda `stockAfter`, el usuario y la fecha.
- La actualización de stock y el registro del movimiento ocurren en una transacción SQL. La actualización es condicional (`Stock + cantidad >= 0`), así que dos salidas simultáneas nunca dejan stock negativo; la que no alcanza recibe 409 "Stock insuficiente para registrar el movimiento".

## Errores

Todas las respuestas de error son ProblemDetails con `title` en español:

| Código | Caso |
|---|---|
| 400 | Validación (`errors` por campo) o JSON inválido. |
| 401 | Sin token, token inválido o credenciales incorrectas. |
| 403 | Sin permisos. |
| 404 | Recurso inexistente. |
| 409 | Duplicados, stock insuficiente, reversión repetida, transición inválida, último administrador. |
| 429 | Demasiados intentos de registro o login. |
| 503 | Base de datos no disponible. |

## Datos de demostración

`scripts/demo-data.mjs` carga datos ficticios a través de la API, con sus reglas y su auditoría: dos locales más en la empresa inicial y una segunda empresa, clientes, cuentas para cada rol, categorías, repuestos, compras, ajustes, vehículos, órdenes en los tres estados, salidas y devoluciones. Si la empresa "Transportes Cordillera" ya existe, no hace nada. Las fechas quedan en el momento de la carga. En la base local, las fechas de los datos de demostración se redistribuyeron después entre agosto y diciembre de 2026 con un script SQL fuera del repositorio, para que los reportes muestren varios meses.

```powershell
$env:DEMO_ADMIN_USER = '<administrador>'; $env:DEMO_ADMIN_PASSWORD = '<contraseña>'; $env:DEMO_PASSWORD = '<contraseña para las cuentas nuevas>'
node scripts/demo-data.mjs
```

## Pruebas

```powershell
dotnet restore
dotnet build -c Release -warnaserror
dotnet test
```

Las pruebas crean una base temporal `InventoryTests_<guid>` en LocalDB, aplican las migraciones y la eliminan al terminar. Para otra instancia, definir la variable `INVENTORY_TEST_SQLSERVER` con una cadena de conexión a un servidor de pruebas; el nombre de la base lo genera la prueba.

Cubren registro y login, JWT, 401 y 403, usuarios y protección del último administrador, catálogo, vehículos y órdenes, movimientos, reversiones, concurrencia de salidas y reversiones simultáneas, dashboard, Swagger, salud, aislamiento por local, matriz de roles, auditoría y clientes.

## Despliegue

Preparado, no ejecutado. La guía completa para MonsterASP (API y SQL Server) y Vercel (frontend) está en [`docs/DESPLIEGUE_MONSTERASP_VERCEL.md`](docs/DESPLIEGUE_MONSTERASP_VERCEL.md). Cubre compatibilidad de planes, variables de entorno, HTTPS, JWT, CORS, correo, claves de Data Protection (`DataProtection:KeysPath`), migraciones, publicación, controles posteriores y el traslado de los datos de prueba con `scripts/transfer/`.

## Datos de la versión con MongoDB

La versión anterior usaba MongoDB. No se borraron ni modificaron bases de MongoDB, y **no se migraron datos** a SQL Server. El código anterior quedó respaldado fuera de los repositorios. Si se necesitan esos datos, la estrategia propuesta es:

1. Exportar en modo lectura cada colección (`mongoexport --jsonArray`) a archivos locales fuera de Git.
2. Escribir un importador puntual que cargue, en este orden, categorías, repuestos (con stock en 0), vehículos y órdenes, y que reconstruya el stock registrando los movimientos históricos a través de los servicios, para conservar las validaciones.
3. Usuarios: no se pueden trasladar los hashes de contraseña; crear las cuentas y pedir restablecimiento.
4. Ejecutarlo primero contra una base de prueba y comparar totales de stock por repuesto antes de aplicarlo.
