# Inventory.Api

API de gestión de inventario de repuestos para un taller de transporte. Es un proyecto académico.

La coordinación del equipo se lleva en [PLAN_TRABAJO.md](PLAN_TRABAJO.md) y las reglas de código en [AGENTS.md](AGENTS.md).

## Requisitos

- .NET SDK 10. La versión está fijada en `global.json`.
- MongoDB con replica set. Usar Docker Desktop con `docker-compose.yml` o una base de MongoDB Atlas.

## Ejecución local

```bash
docker compose up -d mongo
dotnet run --project src/Inventory.Api
```

La API queda en `http://localhost:5080`:

| Endpoint | Uso |
|---|---|
| `GET /api/health` | Indica que el proceso está vivo. No consulta la base de datos. |
| `GET /api/ready` | Hace un ping a MongoDB. Devuelve 503 con ProblemDetails si no responde. |
| `GET /swagger` | Swagger UI para probar los endpoints. |
| `GET /openapi/v1.json` | Contrato OpenAPI. |

Para levantar la API y Mongo en contenedores:

```bash
docker compose --profile api up --build
```

Sin Docker se puede usar una base propia de Atlas con user-secrets. La cadena de conexión nunca va en Git:

```bash
dotnet user-secrets set "Mongo:ConnectionString" "mongodb+srv://..." --project src/Inventory.Api
```

## Pruebas

```bash
dotnet test
```

La prueba contra MongoDB real solo se ejecuta si existe la variable `INVENTORY_TEST_MONGO`. En CI se define automáticamente.

## Configuración

| Variable | Descripción |
|---|---|
| `Mongo__ConnectionString` | Cadena de conexión. Obligatoria. |
| `Mongo__DatabaseName` | Nombre de la base. Por defecto `inventory`. |
| `Cors__AllowedOrigins__0` | Origen permitido del frontend. Para agregar más, usar `__1`, `__2`, etc. |
| `ASPNETCORE_ENVIRONMENT` | `Development` o `Production`. |

`.env.example` muestra el formato de las variables de producción.

## Despliegue en Render (plan Free)

1. Crear un **Web Service** llamado `transportworkshop-inventory-api` desde el repositorio, con runtime **Docker**, plan **Free** y rama `main`. También se puede crear con el Blueprint `render.yaml`. Si el Blueprint pide tarjeta, crear el servicio manualmente.
2. Configurar las siguientes opciones:
   - Health Check Path: `/api/health`.
   - Auto-Deploy: **After CI Checks Pass**.
3. Cargar las variables `Mongo__ConnectionString` y `Cors__AllowedOrigins__0` desde el panel de Render. Para `Cors__AllowedOrigins__0` usar la URL de Cloudflare Pages.
4. Preparar MongoDB Atlas en el plan Free (M0):
   - Crear un usuario exclusivo con una contraseña fuerte.
   - En Network Access, permitir `0.0.0.0/0`, porque Render Free no tiene IP fija.
   - La conexión usa TLS (`mongodb+srv`).

El plan Free de Render suspende el servicio tras 15 minutos sin tráfico y la primera petición tarda cerca de un minuto. El frontend muestra el estado «Iniciando el servidor» mientras espera.
