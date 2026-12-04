# Inventory.Api

API académica de inventario de repuestos para un taller de transporte, con datos ficticios. Implementa registro, autenticación y gestión inicial de usuarios y roles; no incluye pantallas ni funcionalidades de inventario.

Coordinación: [PLAN_TRABAJO.md](PLAN_TRABAJO.md). Reglas: [AGENTS.md](AGENTS.md).

## Inicio en Windows y Visual Studio

Requisitos: .NET SDK 10 indicado en `global.json` y MongoDB local instalado. Para Visual Studio, instale la carga ASP.NET. No se necesita Docker ni crear colecciones o índices manualmente.

Desde PowerShell, en la raíz del repositorio:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\setup-development.ps1
dotnet restore
```

El script guarda una clave JWT aleatoria en user-secrets solo si no existe; no la imprime ni reemplaza. Si es inválida, corríjala manualmente. User-secrets se carga en Development y no está cifrado: proteja su cuenta de Windows y no comparta secretos.

### MongoDB local

Inicie el servicio local ya instalado. Compruebe su estado sin modificarlo:

```powershell
Get-Service MongoDB
mongosh "mongodb://localhost:27017" --eval "db.runCommand({ ping: 1 })"
```

Si el servicio está detenido, inícielo desde Servicios de Windows o solicite ayuda al administrador. Development apunta a `mongodb://localhost:27017/?replicaSet=rs0`: el servidor debe tener configurado e iniciado `rs0`. Puede comprobarlo con `mongosh "mongodb://localhost:27017" --eval "db.hello()"`; busque `setName: 'rs0'` e `isWritablePrimary: true`. Si su instalación es standalone, seleccione explícitamente la conexión local sin replica set:

```powershell
dotnet user-secrets set "Mongo:ConnectionString" "mongodb://localhost:27017" --project .\src\Inventory.Api
```

Autenticación y usuarios funcionan en standalone, pero las futuras transacciones de inventario y su prueba requieren replica set. Para preparar `rs0` en otro equipo, siga la [documentación oficial de MongoDB](https://www.mongodb.com/docs/manual/tutorial/deploy-replica-set/) con el responsable del equipo; no cambie un servicio o datos existentes sin revisarlos. El script anterior `scripts\setup-mongodb.ps1` instala paquetes, eleva permisos y modifica el servicio sin comprobar todos los errores: no lo ejecute como procedimiento de arranque. Se conserva para revisión del líder.

### Conexión alternativa

Atlas sigue siendo compatible, pero no es requisito ni entorno de demostración. Si se usa, configure permisos y acceso de red y guarde la URI sin escribir credenciales en el historial:

```powershell
$secureUri = Read-Host "URI de MongoDB Atlas" -AsSecureString
$uri = [System.Net.NetworkCredential]::new('', $secureUri).Password
try {
    @{ 'Mongo:ConnectionString' = $uri } | ConvertTo-Json -Compress | dotnet user-secrets set --project .\src\Inventory.Api
} finally {
    Remove-Variable secureUri, uri
}
```

User-secrets prevalece sobre `appsettings.Development.json`; para volver al valor local ejecute `dotnet user-secrets remove "Mongo:ConnectionString" --project .\src\Inventory.Api`. Atlas no se ha verificado en este entorno.

### Abrir la API

En Visual Studio abra `Inventory.Api.slnx`, establezca `Inventory.Api` como proyecto de inicio y seleccione el perfil `http`; ejecútelo con F5. Alternativamente:

```powershell
dotnet run --project .\src\Inventory.Api
```

El perfil inicia Development en `http://localhost:5080`; abra `http://localhost:5080/swagger`. Si el puerto está ocupado, detenga su proceso anterior o cambie el puerto del perfil.

## Configuración

| Variable de entorno | Uso |
|---|---|
| `Jwt__Key` | Obligatoria. Clave secreta aleatoria de al menos 32 bytes UTF-8; el ejemplo genera 48 bytes aleatorios codificados en Base64. Se usa el texto completo como clave HS256. |
| `Jwt__Issuer` | Emisor validado. Predeterminado: `Inventory.Api`. |
| `Jwt__Audience` | Audiencia validada. Predeterminada: `Inventory.Web`. |
| `Jwt__DurationMinutes` | Entre 1 y 120. Predeterminado: **30 minutos**. |
| `Mongo__ConnectionString` | Obligatoria fuera de Development. En Development se usa la conexión local `rs0`, salvo que user-secrets la reemplace. Atlas y standalone son compatibles. |
| `Mongo__DatabaseName` | Predeterminada: `TransportWorkshop`. |
| `Cors__AllowedOrigins__0` | Origen exacto del frontend. En Development: `http://localhost:5173`. Agregar índices para otros orígenes. |
| `ASPNETCORE_ENVIRONMENT` | `Development` carga configuración local y user-secrets; no usarlo como entorno público. |

Se valida la configuración al iniciar. Si MongoDB está caído, health sigue respondiendo, readiness devuelve 503 y la preparación reintenta cada 10 segundos. No se informa una base creada si el servidor no responde.

| Endpoint | Uso |
|---|---|
| `GET /api/health` | Público. Proceso vivo; no consulta MongoDB. |
| `GET /api/ready` | Público. Verifica conexión y preparación de colecciones, índices y roles básicos; 503 con ProblemDetails si falla. `replicaSet` es `null` en standalone. |
| `GET /swagger` | Swagger UI. En **Authorize**, pegar solo el JWT, sin el prefijo `Bearer`. |
| `GET /openapi/v1.json` | Contrato OpenAPI con esquema Bearer JWT y operaciones protegidas. |

## Crear el administrador inicial

No existe un endpoint público para crear administradores ni se crean usuarios automáticamente al iniciar HTTP. Un administrador existente puede crear otros mediante la gestión de usuarios. Para crear el primero, ejecute explícitamente el comando en un equipo autorizado, con MongoDB configurado. No pase contraseñas como argumentos ni las escriba literalmente en el historial:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:BootstrapAdmin__Email = Read-Host "Correo del administrador"
$env:BootstrapAdmin__DisplayName = Read-Host "Nombre visible"
$env:BootstrapAdmin__UserName = Read-Host "Nombre de usuario"
$securePassword = Read-Host "Contraseña nueva (12 a 256 caracteres)" -AsSecureString
$env:BootstrapAdmin__Password = [System.Net.NetworkCredential]::new('', $securePassword).Password
try {
    dotnet run --project src\Inventory.Api --no-launch-profile -- --initialize-admin
} finally {
    Remove-Item Env:BootstrapAdmin__Email, Env:BootstrapAdmin__DisplayName, Env:BootstrapAdmin__UserName, Env:BootstrapAdmin__Password
    Remove-Variable securePassword
}
```

El comando selecciona Development y crea un usuario habilitado con rol `Administrator` sin iniciar HTTP. Si el correo ya existe, termina con código 0 sin modificarlo ni convertirlo en administrador: compruebe que esa cuenta esté habilitada y tenga el rol. Si otro usuario tiene el nombre solicitado, la configuración es inválida o falla MongoDB, termina con error. Las variables temporales se eliminan al terminar.

Correo y nombre de usuario se normalizan con `ToUpperInvariant`. La inicialización crea idempotentemente las colecciones `users` y `roles`, índices únicos de correo, nombre de usuario y nombre de rol normalizados, y los roles `Administrator` y `User`. El índice de nombre de usuario es parcial para conservar cuentas antiguas sin ese campo. Nunca se reemplazan usuarios ni roles existentes. Duplicados previos, permisos insuficientes o un nombre incompatible de un rol básico impiden la preparación: `/api/ready` devuelve 503. Resuelva el conflicto con el responsable de datos sin borrar registros.

Las contraseñas solo se persisten como hash salado PBKDF2 mediante `PasswordHasher<User>` de ASP.NET Core Identity. No se registran contraseñas ni tokens. El hash se actualiza al autenticar si Identity lo requiere. No hay recuperación de contraseña ni refresh tokens.

### Datos anteriores y relación con roles

Cada documento de `roles` contiene nombre único inmutable y descripción; `users.roles` contiene solo nombres que lo referencian, no copias de la definición. Los nombres se resuelven sin distinguir mayúsculas al asignarlos. No hay eliminación ni deshabilitación de roles. Usuarios anteriores sin `userName` siguen pudiendo iniciar sesión por correo y muestran `userName: null`; un administrador puede asignarles uno al actualizar sus datos. Los campos adicionales existentes se conservan. Los nombres de roles anteriores que no tengan documento correspondiente se conservan en MongoDB y en la gestión administrativa, pero no conceden autorización ni aparecen en `/api/auth/me`: un administrador debe crear el rol con el mismo nombre exacto o reasignar roles válidos. Revise previamente duplicados, roles desconocidos y copias de seguridad con el responsable; no se migran ni borran datos automáticamente.

## Contrato de autenticación para frontend

### Registro

`POST /api/auth/register` es público y recibe `displayName`, `userName`, `email` y `password`:

```json
{
  "displayName": "Persona de ejemplo",
  "userName": "persona.ejemplo",
  "email": "persona@example.test",
  "password": "Ejemplo-ficticio-no-utilizar"
}
```

Devuelve **201** con el objeto de usuario del login, con rol `User`, sin token ni contraseña; después se debe iniciar sesión. No se aceptan propiedades adicionales como `roles`. El correo y el nombre de usuario son únicos sin distinguir mayúsculas; un duplicado devuelve **409**. El nombre de usuario tiene 3–50 caracteres ASCII (`A-Z`, `a-z`, números, punto, guion o guion bajo); nombre visible hasta 100, correo hasta 254 y contraseña de 12–256 caracteres.

### Login

`POST /api/auth/login`, público, `Content-Type: application/json`.

Campos obligatorios: `identifier` (correo o nombre de usuario, hasta 254 caracteres) y `password` (hasta 256 caracteres, sin recortarla ni cambiar mayúsculas). Por compatibilidad se admite `email` en lugar de `identifier`, pero no ambos. El identificador no distingue mayúsculas/minúsculas. Ejemplo exclusivamente ficticio, que no crea un usuario:

```json
{
  "identifier": "admin@example.test",
  "password": "Ejemplo-ficticio-no-utilizar"
}
```

Respuesta **200**:

```json
{
  "accessToken": "<JWT firmado>",
  "tokenType": "Bearer",
  "expiresAt": "2026-12-03T23:30:00+00:00",
  "user": {
    "id": "507f1f77bcf86cd799439011",
    "email": "admin@example.test",
    "displayName": "Administrador académico",
    "roles": ["Administrator"],
    "userName": "admin"
  }
}
```

`expiresAt` es un instante UTC ISO 8601 con la misma precisión de segundos que `exp` del JWT. El identificador es un string ObjectId, no un número. No se devuelven hashes ni estado interno de la cuenta.

### Solicitudes protegidas

Enviar el encabezado en cada solicitud:

```http
Authorization: Bearer <token>
```

- `GET /api/auth/me`: **200**, devuelve exactamente el objeto `user` del ejemplo, con datos y roles actuales de MongoDB.
- `GET /api/auth/admin-check`: **204** sin cuerpo para `Administrator`; **403** con ProblemDetails para usuarios autenticados sin ese rol. Sirve únicamente para comprobar autorización.
- Sin token, con token inválido/expirado, o con usuario eliminado/deshabilitado: **401** con ProblemDetails.

Se validan firma HS256, emisor, audiencia y expiración sin tolerancia adicional. El JWT contiene el identificador de usuario, sin contraseña, hash, correo ni nombre. **Cada solicitud con JWT válido consulta al usuario y roles en MongoDB** y usa sus roles actuales; deshabilitarlo o quitarle el rol afecta la siguiente solicitud que consulte ese cambio, no una operación ya autorizada. Si MongoDB falla, se devuelve 503, nunca se autoriza con datos antiguos. La salud pública sigue disponible sin token aunque MongoDB no responda.

La gestión de usuarios se realiza mediante los endpoints administrativos descritos más abajo; no edite manualmente correos normalizados ni hashes.

El JWT **no es una sesión revocable individualmente**: no hay lista de revocación ni cierre de sesión en servidor. El frontend debe eliminarlo al cerrar sesión o recibir 401, limpiar sus datos de autenticación y volver al login; no debe reintentar indefinidamente ni usar un refresh token inexistente. Al vencer los 30 minutos, se requiere un nuevo login. Deshabilitar una cuenta bloquea sus tokens mientras siga deshabilitada; rehabilitarla permite reutilizar un token todavía vigente. Cambiar una contraseña no invalida tokens ya emitidos. Rotar la clave invalida todos los JWT anteriores.

Use preferentemente memoria para guardar el token; no registre su contenido ni lo incluya en URLs. La persistencia entre recargas y la UX requieren acuerdo con el líder técnico. CORS permite el encabezado Authorization, no usa cookies y no requiere `credentials: include`. El frontend puede seguir usando su proxy Vite.

### Errores

Todos los errores HTTP usan `application/problem+json`. Ejemplo de credenciales incorrectas:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.2",
  "title": "Credenciales incorrectas",
  "status": 401
}
```

Pueden aparecer `traceId` o `instance`; no depender de esos campos para decidir el flujo.

| Estado | Significado y acción |
|---|---|
| 400 | JSON o campos inválidos: ValidationProblemDetails con `errors`; un rol inexistente también produce ProblemDetails 400. |
| 401 en login | Identificador desconocido, contraseña incorrecta y cuenta deshabilitada producen el mismo mensaje. |
| 401 en endpoints protegidos | Falta token, expiró, no es válido o la cuenta no está disponible. Limpiar autenticación y volver al login. |
| 403 | Usuario autenticado sin el rol requerido. No implica volver a autenticar. |
| 404 | Usuario no encontrado o identificador inválido. |
| 409 | Correo, nombre de usuario o rol duplicado, o intento de deshabilitar un administrador o quitarle ese rol. |
| 429 | Límite compartido de 10 intentos de registro/login por IP por ventana fija de un minuto; esperar antes de intentar nuevamente. |
| 503 | MongoDB no disponible; no confundirlo con credenciales inválidas. |
| 500 | Error interno sin detalles técnicos para el cliente. |

El límite vive en memoria por instancia y no confía en encabezados de IP reenviados.

Decisiones a revisar con el líder: contratos JSON y registro público, rol básico `User`, restricción conservadora de administradores, duración de 30 minutos y dependencia oficial `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15. La matriz de permisos de negocio sigue pendiente; no hay pantallas ni funcionalidad de negocio terminadas.

## Gestión inicial de usuarios para Jonathan

Todas las rutas requieren JWT de un usuario habilitado con rol exacto `Administrator`; otro rol recibe 403. No se incluye `password` ni `passwordHash` en las respuestas. Los ejemplos son ficticios:

| Método y ruta | Entrada / resultado |
|---|---|
| `GET /api/users?page=1&pageSize=20` | 200 con `{ "items": [...], "page": 1, "pageSize": 20, "total": 2 }`; página 1–100000, tamaño 1–100; orden por correo normalizado. |
| `GET /api/users/{id}` | 200 con usuario; 404 si no existe o el ObjectId es inválido. |
| `POST /api/users` | Crea y devuelve usuario con 201 y encabezado `Location`; 400 por roles inválidos y 409 por correo o nombre de usuario duplicado. |
| `PUT /api/users/{id}` | Reemplaza correo, nombre visible, nombre de usuario y roles; 204, 400, 404 o 409. |
| `PUT /api/users/{id}/status` | `{ "isEnabled": false }` o `true`; 204, 404 o 409. |
| `PUT /api/users/{id}/password` | `{ "password": "<contraseña nueva>" }`; 204 o 404. |

Creación:

```json
{
  "details": {
    "email": "operador@example.test",
    "userName": "operador",
    "displayName": "Operador de ejemplo",
    "roles": ["User"]
  },
  "password": "Ejemplo-ficticio-no-utilizar"
}
```

Respuesta 201 (también es la forma de cada elemento de `items`):

```json
{
  "id": "507f1f77bcf86cd799439011",
  "email": "operador@example.test",
  "displayName": "Operador de ejemplo",
  "roles": ["User"],
  "isEnabled": true,
  "userName": "operador"
}
```

Para `PUT /api/users/{id}`, envíe el objeto interno `details` directamente, con `email`, `userName`, `displayName` y `roles`. Se aplican las mismas restricciones de registro; `roles` contiene 1–5 nombres únicos de roles existentes. La asignación no distingue mayúsculas y usa el nombre canónico. Solo `Administrator` concede permisos administrativos. Los roles de negocio deben acordarse con el líder y no conceden permisos adicionales por sí solos.

Para evitar dejar el sistema sin administrador aun con cambios concurrentes, la API no permite deshabilitar ninguna cuenta con rol `Administrator` ni quitarle dicho rol, incluso si hay otros administradores. Es una restricción conservadora, no un mecanismo de recuperación ante cambios externos a la API. Cambiar una contraseña no invalida JWT vigentes. Todos los errores son ProblemDetails y entradas inválidas devuelven 400. La paginación no es una instantánea ante cambios concurrentes.

### Gestión de roles

Todas estas rutas requieren token y rol `Administrator`:

| Método y ruta | Entrada / resultado |
|---|---|
| `GET /api/roles` | 200 con arreglo de roles `{ "id", "name", "description" }`. |
| `GET /api/roles/{id}` | 200 con rol o 404. |
| `POST /api/roles` | `{ "name": "Mechanic", "description": "Mecánico" }`; 201 y `Location`, 400 o 409 por nombre duplicado. |
| `PUT /api/roles/{id}` | `{ "description": "Descripción actualizada" }`; 204, 400 o 404. |

El nombre tiene 1–50 letras ASCII, números, guiones o guiones bajos; la descripción es obligatoria y tiene hasta 200 caracteres. Los nombres son inmutables y únicos sin distinguir mayúsculas. No se implementan eliminación, deshabilitación ni permisos granulares de roles.

## Diagnóstico

- `Jwt:Key` ausente: ejecute `scripts\setup-development.ps1` desde la raíz y seleccione el perfil `http`; no elimine la clave para resolver otros errores.
- `/api/health` 200 y `/api/ready` 503: compruebe servicio, URI efectiva, nombre de base, acceso de red y permisos de lectura/escritura/índice. Revise logs sin publicar credenciales. Atlas requiere IP permitida y DNS/SRV operativo; un standalone no debe usar `replicaSet=rs0`.
- Si había correos, nombres de usuario o nombres de rol normalizados duplicados, o los roles básicos tienen nombres incompatibles, pida al responsable de datos revisar y resolverlos; la API no los modifica. Si MongoDB vuelve, la inicialización reintenta automáticamente.
- Si F5 se detiene por configuración, revise la ventana de salida y las variables de entorno; `--no-launch-profile` requiere seleccionar Development explícitamente.

## Verificación

```powershell
dotnet restore
dotnet build --no-restore -c Release -warnaserror
$env:INVENTORY_TEST_MONGO = "mongodb://localhost:27017/?replicaSet=rs0"
dotnet test --no-build -c Release
```

Las pruebas generan claves y contraseñas efímeras. Sin `INVENTORY_TEST_MONGO`, se omiten las pruebas de MongoDB. Disponibilidad y transacciones usan `TransportWorkshopTests` y eliminan sus colecciones temporales; autenticación y gestión crean bases aisladas con identificadores aleatorios y las eliminan al terminar. Use una instancia autorizada para crear y eliminar datos de prueba. La prueba de transacciones requiere replica set; use el de CI o `rs0` local.

La suite cubre autenticación, permisos, configuración, errores, CRUD inicial, reinicialización, índice y pruebas contra el driver real. Swagger describe Bearer y las rutas protegidas. La CI existente prepara su replica set.
