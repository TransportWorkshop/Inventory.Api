# Plan de trabajo: actual Inventario de Repuestos

Este archivo es la referencia diaria del equipo. El líder técnico lo actualiza al cierre de cada jornada.

## Objetivo general

Construir un sistema web para gestionar el inventario de repuestos de un taller de transporte. El sistema debe registrar el catálogo, los movimientos de stock asociados a vehículos y órdenes de trabajo, el historial y las alertas de stock mínimo. Por ahora se ejecuta solo en local, sin infraestructura online, y las demostraciones se hacen desde el equipo del líder técnico.

## Avance actual

Registro, login, consulta del usuario actual, gestión administrativa de usuarios y roles, JWT, Swagger y preparación idempotente de MongoDB están implementados. Los contratos y la configuración están en el [README](README.md) y OpenAPI. No se ha verificado la integración con el frontend.

Pendiente de revisión del líder: contratos, registro público, rol básico, política conservadora de administradores, contraseñas, duración del JWT, dependencia JwtBearer y el comportamiento de `/api/ready` con MongoDB standalone.
- [x] BE: Bearer en Swagger, ProblemDetails en español y límite de intentos de login.
Jonathan debe integrar el contrato documentado en README. La política actual no permite deshabilitar ninguna cuenta administradora ni quitarle ese rol. La compatibilidad con datos anteriores está documentada en README. Inventario y demás funciones de negocio siguen pendientes.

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
| API | .NET 10, C# 14, ASP.NET Core Controllers, MongoDB.Driver, xUnit v3 | Inventory.Api | `dotnet run`, en http://localhost:5080 |
| Web | React 19, TypeScript estricto, Vite, ESLint | Inventory.Web | `npm run dev`, en http://localhost:5173 |
| Datos | MongoDB local, replica set `rs0` de un nodo, base `TransportWorkshop` por defecto | — | Servicio local de Windows |
| CI | GitHub Actions | ambos | GitHub Free |

- La API es un único proyecto de aplicación, organizado por carpetas de funcionalidad cuando hagan falta.
- Los errores se devuelven con ProblemDetails.
- Los contratos se publican en OpenAPI (`/openapi/v1.json`) y se prueban en Swagger UI (`/swagger`).
- El frontend accede a la API solo a través de `src/api/client.ts`.
- El frontend llega a la API a través del proxy de Vite.
- La configuración de MongoDB está en `appsettings.Development.json` y se puede reemplazar con variables de entorno o user-secrets. Los secretos nunca van en Git.
- Docker no es requisito local. Replica set es obligatorio para las transacciones futuras y su prueba; Atlas sigue siendo una opción de configuración, no la infraestructura acordada para la demostración.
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
- Implementa los endpoints, modelos, validaciones e índices de MongoDB.
- Escribe pruebas xUnit por endpoint.
- Mantiene actualizado el contrato OpenAPI.

**Equipo frontend**
- Implementa las pantallas, la navegación, los formularios y la validación en cliente.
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

1. Clonar los repositorios en carpetas separadas y contar con MongoDB local instalado.
2. En la raíz de Inventory.Api, ejecutar `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\setup-development.ps1`; configurar MongoDB local según README.
3. Crear el administrador explícitamente según README; abrir `Inventory.Api.slnx` y ejecutar el perfil `http` en Visual Studio o `dotnet run --project .\src\Inventory.Api`.
4. Comprobar `http://localhost:5080/api/ready` y Swagger. En Inventory.Web, ejecutar `npm install` y `npm run dev` cuando la integración esté preparada.

El despliegue online queda pospuesto hasta que el líder técnico lo decida.

## Planificación por jornadas

Secuencia flexible, no fechas límite. BE y FE implementan API y pantallas respectivamente; el líder aprueba contratos, dependencias e índices antes de iniciar cada etapa. Cada endpoint nuevo incluye pruebas.

### Jornada 1: proyectos base, Git y entorno local

- **Líder**: invitar al equipo y asignar integrantes a BE y FE.
- **BE**: preparar MongoDB y API, ejecutar pruebas con `INVENTORY_TEST_MONGO` y abrir PR de onboarding.
- **FE**: ejecutar el frontend contra la API local y abrir PR de onboarding.
- **Dependencias**: acceso a los repositorios y MongoDB local.
- **Verificación**: CI en verde, `/api/ready` 200 e indicador del frontend en verde.

### Jornada 2: modelo de datos, contratos y navegación

- **Líder**: definir colecciones, campos, índices y contratos de las jornadas 3 a 8.
- **BE**: revisar el modelo y los índices; están implementados usuarios BSON camelCase, quedan pendientes los demás modelos y enums.
- **FE**: definir layout y paleta, e incorporar React Router sin pantallas simuladas.
- **Dependencias**: aprobación del líder.
- **Verificación**: OpenAPI y navegación funcional en local.

### Jornada 3: autenticación y seguridad

- **BE**: registro, login, JWT, administrador inicial y pruebas implementados.
- **Líder**: revisar contratos, contraseñas, duración del JWT, CORS y seguridad.
- **FE**: integrar login, token, rutas protegidas, cierre local y respuesta 401.
- **Dependencias**: configuración secreta, administrador inicial y contrato aprobado.
- **Verificación**: pruebas de login válido e inválido, 401 sin token, secretos fuera de Git y flujo integrado local.

### Jornada 4: usuarios, roles, permisos y categorías

- **BE**: gestión de usuarios y roles implementada; categorías con nombre único pendientes.
- **Líder**: definir roles de negocio y matriz de permisos; revisar la política conservadora de administradores.
- **FE**: integrar usuarios y roles y crear pantallas de categorías; mostrar acciones según el rol.
- **Dependencias**: autenticación y contratos aprobados.
- **Verificación**: respuestas 403 para accesos no autorizados e integración local.

### Jornada 5: catálogo de repuestos

- **BE**: CRUD con código único, categoría, unidad, stock mínimo y ubicación; búsqueda, paginación y pruebas.
- **FE**: listado, búsqueda, paginación, alta, edición y detalle.
- **Líder**: revisar índices y contrato de paginación.
- **Dependencias**: categorías.
- **Verificación**: duplicados y búsqueda por código y nombre.

### Jornada 6: vehículos y órdenes de trabajo

- **BE**: CRUD de vehículos con patente única y órdenes con estados; escribir pruebas.
- **FE**: pantallas de vehículos y órdenes con detalle de estado.
- **Líder**: definir transiciones válidas.
- **Dependencias**: roles aprobados.
- **Verificación**: transiciones inválidas rechazadas con ProblemDetails.

### Jornada 7: inventario, entradas y salidas

- **Líder**: definir movimientos y regla de stock no negativo.
- **BE**: entradas y salidas asociadas a órdenes; actualización atómica con transacciones y pruebas de concurrencia.
- **FE**: formularios de movimientos y stock actual.
- **Dependencias**: repuestos, vehículos, órdenes y replica set.
- **Verificación**: stock no negativo y salidas vinculadas a órdenes.

### Jornada 8: ajustes, reversiones, historial y alertas

- **BE**: ajustes con motivo, reversiones compensatorias, historial filtrable y alertas de stock mínimo.
- **FE**: pantallas de ajustes e historial y listado de alertas.
- **Líder**: revisar auditoría de usuario y fecha.
- **Dependencias**: movimientos de la jornada 7.
- **Verificación**: la reversión restaura el stock y queda registrada.

### Jornada 9: dashboard e integración

- **BE**: indicadores reales de stock bajo, movimientos recientes y órdenes abiertas.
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
- [x] J1 Configurar MongoDB local con replica set y verificar transacciones — Líder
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
| Actual | BE | Registro, login por usuario o correo y gestión de roles; datos anteriores, reinicialización y protección de administradores probados con MongoDB local. Restore correcto, Release sin advertencias y 54/54 pruebas; API, readiness, Swagger y OpenAPI respondieron. | Aprobar contratos y política de administradores; Atlas y frontend no verificados. |

## Preparación de demostraciones

Antes de cada demo:

- Actualizar `main` en ambos repositorios y confirmar que la CI está en verde.
- Levantar MongoDB, la API y el frontend, y comprobar el indicador en verde.
- Usar solo datos ficticios.

Guion breve:

1. Objetivo.
2. Avance de la jornada.
3. Demostración en vivo.
4. Próximos pasos.
