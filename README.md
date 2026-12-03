# Inventory.Api

API de gestión de inventario de repuestos para un taller de transporte. Es un proyecto académico.

La coordinación del equipo se lleva en [PLAN_TRABAJO.md](PLAN_TRABAJO.md) y las reglas de código en [AGENTS.md](AGENTS.md).

## Requisitos

- Windows con .NET SDK 10. La versión está fijada en `global.json`.
- MongoDB Community Server, MongoDB Shell y MongoDB Compass. Los instala el script de configuración.

## Configuración inicial (una sola vez)

```powershell
powershell -ExecutionPolicy Bypass -File scripts/setup-mongodb.ps1
```

El script pide permisos de administrador y hace lo siguiente:
- Instala con winget los paquetes oficiales que falten.
- Configura el servicio `MongoDB` como replica set `rs0` de un solo nodo, necesario para las transacciones.
- Lo inicializa en `mongodb://localhost:27017`.

Se puede ejecutar de nuevo sin riesgo. Para administrar la base, abre MongoDB Compass y conéctate a `mongodb://localhost:27017/?replicaSet=rs0`.

## Ejecución

```powershell
dotnet run --project src/Inventory.Api
```

La API queda en `http://localhost:5080` y abre Swagger:

| Endpoint | Uso |
|---|---|
| `GET /api/health` | Indica que el proceso está vivo. No consulta la base de datos. |
| `GET /api/ready` | Consulta MongoDB. Devuelve 503 con ProblemDetails si no responde o si no es un replica set. |
| `GET /swagger` | Swagger UI para probar los endpoints. |
| `GET /openapi/v1.json` | Contrato OpenAPI. |

La base de datos `TransportWorkshop` se crea sola al guardar el primer documento.

## Pruebas

```powershell
dotnet test
```

Las pruebas contra MongoDB (disponibilidad, persistencia y transacciones) usan la base `TransportWorkshopTests` y solo se ejecutan si la variable está definida:

```powershell
$env:INVENTORY_TEST_MONGO = "mongodb://localhost:27017/?replicaSet=rs0"; dotnet test
```

## Configuración

`appsettings.Development.json` ya apunta a MongoDB local. Cualquier valor se puede reemplazar con variables de entorno o con user-secrets:

| Variable | Descripción |
|---|---|
| `Mongo__ConnectionString` | Cadena de conexión. |
| `Mongo__DatabaseName` | Nombre de la base. Por defecto `TransportWorkshop`. |
| `Cors__AllowedOrigins__0` | Origen permitido del frontend. Por defecto `http://localhost:5173`. |

Las cadenas de conexión con credenciales no se guardan en Git. Se usa:

```powershell
dotnet user-secrets set "Mongo:ConnectionString" "mongodb://..." --project src/Inventory.Api
```
