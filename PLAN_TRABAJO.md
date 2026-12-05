# Plan de trabajo: Inventario de Repuestos

Este archivo es la referencia diaria del equipo. El líder técnico lo actualiza al cierre de cada jornada.

## Objetivo general

Construir un sistema web para gestionar el inventario de repuestos de un taller de transporte. El sistema debe registrar el catálogo, los movimientos de stock asociados a vehículos y órdenes de trabajo, el historial y las alertas de stock mínimo. Por ahora se ejecuta solo en local, sin infraestructura online, y las demostraciones se hacen desde el equipo del líder técnico.

## Adaptación a la consigna del proyecto final

La consigna requiere Next.js con TypeScript y Tailwind; una API .NET por capas con EF Core, migraciones, Identity y JWT; SQL Server o PostgreSQL; y una aplicación desplegada. El líder eligió SQL Server. La versión con Vite y MongoDB fue reemplazada en las ramas `feature/sqlserver-nextjs` (API) y `feature/nextjs` (Web), todavía sin commits.

- [x] Líder: elegir SQL Server.
- [x] Backend: solución por capas (Entities, Data, Services, Api) con EF Core, Identity, JWT y migración inicial.
- [x] Backend: autenticación, usuarios y roles, catálogo, flota, movimientos transaccionales y dashboard, con pruebas contra SQL Server.
- [x] Frontend: Next.js App Router con registro y login por Server Actions, cookie httpOnly, rutas protegidas y pantallas de todos los módulos.
- [x] Equipo: integración local verificada de punta a punta.
- [ ] Líder: revisar contratos, permisos y reglas listados abajo.
- [ ] Líder: revisar los cambios, crear commits y PR.
- [ ] Líder: decidir y autorizar los servicios de despliegue; luego publicar.
- [ ] Líder: registrar avances, verificar fechas de entrega y coordinar la demostración.

No se migraron datos de MongoDB; la estrategia está en el README. No se crearon servicios de despliegue.

## Avance actual

Implementado y probado en local: registro, login con correo o usuario, `/api/auth/me`, gestión administrativa de usuarios y roles con protección del último administrador, categorías, repuestos, vehículos, órdenes de trabajo, entradas, salidas, ajustes, reversiones, historial, alertas de stock mínimo y dashboard. El frontend consume la API real desde el servidor de Next.js.

Pendiente de revisión del líder:

- Permisos: hoy solo el administrador registra movimientos y edita catálogo, vehículos y órdenes; el rol `User` solo consulta.
- Registro público con rol `User`, contraseña mínima de 12 caracteres y JWT de 30 minutos sin renovación.
- El registro responde 409 si el correo o el usuario ya existen, lo que revela que la cuenta existe; el login no lo revela.
- El límite de intentos se aplica por IP; detrás del servidor de Next.js todas las solicitudes llegan desde la misma IP.
- El frontend todavía no tiene pantallas de gestión de usuarios y roles; esa gestión se hace por API o Swagger.
- La CI de la API usa LocalDB en `windows-2025`; no se ejecutó en GitHub.

### Cambios de contrato respecto de la versión MongoDB

- Identificadores `int` en entidades de negocio y `Guid` en usuarios y roles (antes, cadenas de ObjectId).
- Login: `{ identifier, password }`, con correo o nombre de usuario.
- Movimientos: `GET /api/movements` y `POST /api/movements/{id}/reversal`; el alta sigue en `POST /api/parts/{id}/movements`.
- Paginación: `total` es `int`.
- Enumerados como texto (`Entry`, `Exit`, `Adjustment`, `Reversal`; `Open`, `InProgress`, `Closed`); no se aceptan números.
- Nuevo `DELETE /api/parts/{id}`, solo sin movimientos.
- Se quitó `admin-check`.
- `/api/ready` comprueba conexión y migraciones pendientes.

## Mejora posterior: revisión de PDF con IA

Idea, sin implementar ni presupuestar: un usuario autorizado sube un PDF (por ejemplo, un remito de compra), el sistema propone los datos extraídos (repuestos y cantidades), el usuario los revisa y corrige, y solo al confirmar se registran las entradas con las mismas reglas de stock. Antes de escribir código hay que definir alcance, proveedor, costos y tratamiento de datos, y obtener autorización para servicios externos.

## Alcance

Incluido:

- Autenticación, usuarios, roles y permisos.
- Categorías y catálogo de repuestos.
- Vehículos y órdenes de trabajo.
- Entradas, salidas, ajustes y reversiones de stock.
- Historial de movimientos y alertas de stock mínimo.
- Dashboard con datos reales.

Fuera de alcance:

- Facturación, compras a proveedores, multi-sucursal y aplicaciones móviles nativas.
- Integraciones externas.

El entorno es académico y usa solo datos ficticios.

## Arquitectura acordada

| Pieza | Tecnología | Repositorio | Ejecución local |
|---|---|---|---|
| API | .NET 10, C# 14, ASP.NET Core Controllers, EF Core 10, Identity, JWT, xUnit v3 | Inventory.Api | `dotnet run --project src/Inventory.Api`, en http://localhost:5080 |
| Web | Next.js 16 (App Router), React 19, TypeScript estricto, Tailwind CSS 4, ESLint | Inventory.Web | `npm run dev`, en http://localhost:3000 |
| Datos | SQL Server LocalDB, base `TransportWorkshopInventory` | — | Instancia `MSSQLLocalDB` |
| CI | GitHub Actions | ambos | GitHub Free |

- La API es una solución por capas: Entities, Data, Services y Api. Los controladores usan servicios con interfaz; nunca el `DbContext`.
- Los errores se devuelven con ProblemDetails en español.
- Los contratos se publican en OpenAPI (`/openapi/v1.json`) y se prueban en Swagger UI (`/swagger`) con el botón Authorize.
- El navegador no llama a la API: los Server Components y Server Actions de Next.js lo hacen con el token guardado en una cookie httpOnly.
- Las migraciones se aplican de forma explícita con `dotnet ef`. Los secretos van en user-secrets o variables de entorno, nunca en Git.
- Docker no es requisito local.
- Las reglas de código están en `AGENTS.md` de cada repositorio. Son de cumplimiento obligatorio.

## Responsabilidades

**Líder técnico**
- Organiza y asigna las tareas de este plan.
- Define y aprueba los contratos API, los modelos compartidos y las dependencias.
- Revisa e integra todos los Pull Requests.
- Mantiene el entorno local y la CI; coordina cualquier despliegue futuro si se aprueba.
- Colabora en backend y frontend.
- Actualiza este archivo.

**Equipo backend**
- Implementa los endpoints, entidades, validaciones, índices y migraciones de EF Core.
- Escribe pruebas xUnit por endpoint.
- Mantiene actualizado el contrato OpenAPI.

**Equipo frontend**
- Implementa las pantallas, la navegación, los formularios, las Server Actions y la validación.
- Consume la API según el contrato acordado.
- Mantiene los textos de interfaz en español y la accesibilidad básica.

## Normas de trabajo

- Cada integrante implementa solo las tareas asignadas en este plan.
- Los cambios en contratos API, modelos compartidos, dependencias o arquitectura se acuerdan antes con el líder técnico.
- No se hace merge con la CI en rojo.
- Ningún PR se aprueba a sí mismo.
- Los PR deben ser pequeños, con una tarea por PR.
- Al terminar cada día, cada integrante registra su avance o bloqueo en la sección de registro.
- Nadie hace push directo a `main`. El plan Free no permite proteger ramas en repositorios privados, así que esta norma la controla el líder técnico.

## Repositorios y entornos

| Recurso | Dirección |
|---|---|
| Organización | https://github.com/TransportWorkshop |
| API | https://github.com/TransportWorkshop/Inventory.Api |
| Web | https://github.com/TransportWorkshop/Inventory.Web |

## Flujo de Git

1. `git switch main && git pull`.
2. `git switch -c feature/nombre-tarea` (o `fix/nombre-tarea`).
3. Hacer commits pequeños en imperativo y en inglés, por ejemplo `Add part category endpoint`.
4. `git push -u origin feature/nombre-tarea` y abrir un Pull Request hacia `main` con la plantilla.
5. Revisión del líder técnico, CI en verde y merge con *Squash and merge*.
6. Borrar la rama después del merge.

No se usan ramas permanentes aparte de `main`.

## Entorno local de cada integrante

1. Clonar los repositorios en carpetas separadas. Instalar el SDK de .NET 10, SQL Server LocalDB, `dotnet-ef` 10 y Node.js 24.
2. En Inventory.Api: ejecutar `scripts/setup-development.ps1`, aplicar las migraciones y crear el primer administrador según el README.
3. Ejecutar la API y comprobar `http://localhost:5080/api/ready` y Swagger.
4. En Inventory.Web: copiar `.env.example` a `.env.local`, ejecutar `npm install` y `npm run dev`, y abrir `http://localhost:3000`.

El despliegue online queda preparado pero pospuesto hasta que el líder técnico lo decida y autorice.

## Planificación por jornadas

Secuencia flexible, no fechas límite. BE y FE implementan API y pantallas respectivamente; el líder aprueba contratos, dependencias e índices antes de iniciar cada etapa. Cada endpoint nuevo incluye pruebas.

### Jornada 1: proyectos base, Git y entorno local

- **Líder**: invitar al equipo y asignar integrantes a BE y FE.
- **BE**: preparar LocalDB y API, ejecutar las pruebas y abrir PR de onboarding.
- **FE**: ejecutar el frontend contra la API local y abrir PR de onboarding.
- **Dependencias**: acceso a los repositorios y SQL Server LocalDB.
- **Verificación**: CI en verde, `/api/ready` 200 y login desde el frontend.

### Jornada 2: modelo de datos, contratos y navegación

- **Líder**: definir tablas, campos, índices y contratos de las jornadas 3 a 8.
- **BE**: modelos e índices de las funcionalidades implementadas; revisión del líder pendiente.
- **FE**: definir layout y paleta, y las rutas del App Router sin pantallas simuladas.
- **Dependencias**: aprobación del líder.
- **Verificación**: OpenAPI y navegación funcional en local.

### Jornada 3: autenticación y seguridad

- **BE**: registro, login, JWT, administrador inicial y pruebas implementados.
- **Líder**: revisar contratos, contraseñas, duración del JWT, CORS y seguridad.
- **FE**: integrar login, cookie httpOnly, rutas protegidas, cierre de sesión y respuesta 401.
- **Dependencias**: configuración secreta, administrador inicial y contrato aprobado.
- **Verificación**: pruebas de login válido e inválido, 401 sin token, secretos fuera de Git y flujo integrado local.

### Jornada 4: usuarios, roles, permisos y categorías

- **BE**: gestión de usuarios, roles y categorías con nombre único implementada; pruebas e integración del frontend pendientes de revisión conjunta.
- **Líder**: definir roles de negocio y matriz de permisos; revisar la política conservadora de administradores.
- **FE**: integrar usuarios y roles y crear pantallas de categorías; mostrar acciones según el rol.
- **Dependencias**: autenticación y contratos aprobados.
- **Verificación**: respuestas 403 para accesos no autorizados e integración local.

### Jornada 5: catálogo de repuestos

- **BE**: alta, consulta, edición y filtros de repuestos con código único, categoría, unidad, stock mínimo y ubicación; pruebas con SQL Server real.
- **FE**: listado, búsqueda, paginación, alta, edición y detalle.
- **Líder**: revisar índices y contrato de paginación.
- **Dependencias**: categorías.
- **Verificación**: duplicados y búsqueda por código y nombre.

### Jornada 6: vehículos y órdenes de trabajo

- **BE**: alta, consulta y edición de vehículos y órdenes; transiciones y pruebas implementadas.
- **FE**: pantallas de vehículos y órdenes con detalle de estado.
- **Líder**: revisar transiciones y reglas provisionales para vehículos deshabilitados y órdenes cerradas.
- **Dependencias**: roles aprobados.
- **Verificación**: transiciones inválidas rechazadas con ProblemDetails.

### Jornada 7: inventario, entradas y salidas

- **Líder**: definir movimientos y regla de stock no negativo.
- **BE**: entradas y salidas, estas últimas vinculadas a órdenes; transacciones y pruebas de concurrencia implementadas.
- **FE**: formularios de movimientos y stock actual.
- **Dependencias**: repuestos, vehículos y órdenes.
- **Verificación**: stock no negativo y salidas vinculadas a órdenes.

### Jornada 8: ajustes, reversiones, historial y alertas

- **BE**: ajustes con motivo, reversiones compensatorias, historial filtrable y alertas de stock mínimo implementados con pruebas.
- **FE**: pantallas de ajustes e historial y listado de alertas.
- **Líder**: revisar auditoría de usuario y fecha y reversión de salidas de órdenes cerradas.
- **Dependencias**: movimientos de la jornada 7.
- **Verificación**: la reversión restaura el stock y queda registrada.

### Jornada 9: dashboard e integración

- **BE**: indicadores reales de stock bajo, movimientos recientes y órdenes abiertas o en curso implementados.
- **FE**: dashboard sin datos simulados.
- **Líder**: integración, revisión de rendimiento e índices y datos ficticios.
- **Dependencias**: jornadas 3 a 8 integradas.
- **Verificación**: recorrido completo en el equipo local del líder.

### Jornada 10: pruebas, correcciones y demostración académica

- **Todos**: corregir defectos y ampliar pruebas.
- **BE**: revisar cobertura de endpoints críticos; **FE**: accesibilidad y mensajes.
- **Líder**: ensayar la demostración y preparar el guion.
- **Dependencias**: integración completa.
- **Verificación**: CI en verde y demostración ensayada en local.

## Tareas por integrante

Los integrantes se asignan cuando estén definidos. Formato: `- [ ] J<n> <tarea> — <integrante> — <rama>`.

**Jornada 1**
- [x] J1 Crear organización, repositorios y CI — Líder
- [x] J1 Configurar el motor de base local (MongoDB, luego reemplazado por SQL Server LocalDB) — Líder
- [ ] J1 Invitar al equipo a la organización con rol Member — Líder
- [ ] J1 Onboarding backend — BE — feature/onboarding-be
- [ ] J1 Onboarding frontend — FE — feature/onboarding-fe

## Registro de avances y bloqueos

| Fecha | Integrante | Avance | Bloqueo |
|---|---|---|---|
| 2026-12-02 | Líder | Proyectos base, organización TransportWorkshop, repositorios privados y CI en verde | — |
| 2026-12-02 | Líder | Docker e infraestructura online eliminados. MongoDB local con replica set, persistencia y transacciones verificadas | — |
| 2026-12-03 | BE | Base de autenticación; restore correcto, Release sin advertencias y 40/40 pruebas con MongoDB local, sin omisiones. Comando de administrador y flujo HTTP/Swagger verificados con datos temporales eliminados. | Revisión del líder e integración FE pendientes; sin commits ni pushes. |
| 2026-12-04 | BE | Usuarios protegidos, setup JWT no destructivo, recuperación automática de Mongo standalone, reinicio de API y Swagger Authorize verificados. Restore correcto, Release sin advertencias y 51/51 pruebas con replica set local. | Atlas sin credenciales de prueba; contrato y roles pendientes de revisión del líder. |
| 2026-12-04 | BE | Categorías, repuestos, vehículos, órdenes, inventario transaccional y dashboard implementados sobre MongoDB. | Reemplazado el mismo día por la versión SQL Server. |
| 2026-12-04 | Líder | Migración a SQL Server (EF Core, Identity, JWT) y a Next.js. Release sin advertencias y 45/45 pruebas contra LocalDB; typecheck, lint y build del frontend correctos; recorrido completo verificado en navegador. MongoDB intacto; datos no migrados. | Revisión de contratos y permisos, commits, PR y despliegue pendientes. CI no ejecutada en GitHub. |

## Preparación de demostraciones

Antes de cada demo:

- Actualizar `main` en ambos repositorios y confirmar que la CI está en verde.
- Levantar LocalDB, la API y el frontend, y comprobar `/api/ready` y el login.
- Usar solo datos ficticios.

Guion breve:

1. Objetivo.
2. Avance de la jornada.
3. Demostración en vivo.
4. Próximos pasos.
