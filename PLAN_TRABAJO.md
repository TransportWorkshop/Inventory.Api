# Plan de trabajo: Inventario de Repuestos

Este archivo es la referencia diaria del equipo. El líder técnico lo actualiza al cierre de cada jornada.

## Objetivo general

Construir un sistema web para gestionar el inventario de repuestos de un taller de transporte. El sistema debe registrar el catálogo, los movimientos de stock asociados a vehículos y órdenes de trabajo, el historial y las alertas de stock mínimo. Se publica en una URL pública para mostrar avances a los profesores.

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

| Pieza | Tecnología | Repositorio | Hosting |
|---|---|---|---|
| API | .NET 10, C# 14, ASP.NET Core Controllers, MongoDB.Driver, xUnit v3 | Inventory.Api | Render Free (Docker) |
| Web | React 19, TypeScript estricto, Vite, ESLint | Inventory.Web | Cloudflare Pages Free |
| Datos | MongoDB 8 (replica set local con Docker Compose) | — | MongoDB Atlas Free (M0) |
| CI | GitHub Actions | ambos | GitHub Free |

- La API es un único proyecto de aplicación, organizado por carpetas de funcionalidad cuando hagan falta.
- Los errores se devuelven con ProblemDetails.
- Los contratos se publican en OpenAPI (`/openapi/v1.json`) y se prueban en Swagger UI (`/swagger`).
- El frontend accede a la API solo a través de `src/api/client.ts`.
- En local, el frontend usa el proxy de Vite. En producción usa `VITE_API_BASE_URL`.
- Los secretos se guardan en user-secrets (local), variables de Render y secretos de GitHub. Nunca en Git.
- Las reglas de código están en `AGENTS.md` de cada repositorio. Son de cumplimiento obligatorio.

## Responsabilidades

**Líder técnico**
- Organiza y asigna las tareas de este plan.
- Define y aprueba los contratos API, los modelos compartidos y las dependencias.
- Revisa e integra todos los Pull Requests.
- Mantiene la infraestructura, la CI y los despliegues.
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
| API publicada | https://transportworkshop-inventory-api.onrender.com |
| Web publicada | https://transportworkshop-inventory.pages.dev |

## Flujo de Git

1. `git switch main && git pull`.
2. `git switch -c feature/nombre-tarea` (o `fix/nombre-tarea`).
3. Hacer commits pequeños en imperativo y en inglés, por ejemplo `Add part category endpoint`.
4. `git push -u origin feature/nombre-tarea` y abrir un Pull Request hacia `main` con la plantilla.
5. Revisión del líder técnico, CI en verde y merge con *Squash and merge*.
6. Borrar la rama después del merge.

No se usan ramas permanentes aparte de `main`.

## Procedimiento de despliegue

- **API**: cada merge a `main` dispara la CI. Si los checks pasan, Render despliega automáticamente (Auto-Deploy *After CI Checks Pass*). Health check: `/api/health`.
- **Web**: cada merge a `main` dispara la CI. Si compila, el job `deploy` publica `dist/` en Cloudflare Pages.
- **Verificación posterior**: abrir la URL de Pages y confirmar el estado «API y base de datos operativas». La primera carga puede tardar cerca de un minuto por la suspensión de Render Free.
- **Rollback**: usar *Rollback* en el panel de Render o *Rollback to this deployment* en Cloudflare Pages, y luego revertir el commit en `main`.
- Los pasos detallados de configuración están en el README de cada repositorio.

## Planificación por jornadas

Las jornadas son una secuencia flexible, no fechas límite. «Líder» se refiere al líder técnico. BE es backend y FE es frontend.

### Jornada 1: proyectos base, Git, infraestructura y primer despliegue

- **Líder**: crear la organización y los repositorios privados, y dar acceso al equipo.
- **Líder**: crear Atlas M0, el servicio de Render y el proyecto de Cloudflare Pages, y cargar las variables y secretos.
- **Líder**: hacer el primer despliegue y verificar la URL pública.
- **Líder**: asignar integrantes a BE y FE en este archivo.
- **BE**: clonar Inventory.Api, levantar Mongo con Docker Compose y ejecutar la API y las pruebas.
- **BE**: abrir un PR de prueba (`feature/onboarding-be`) que agregue su nombre al registro.
- **FE**: clonar Inventory.Web, ejecutar contra la API local y confirmar el indicador de estado.
- **FE**: abrir un PR de prueba (`feature/onboarding-fe`).
- **Dependencias**: las tareas de BE y FE requieren que el líder haya creado los repositorios y dado acceso.
- **Resultado**: los dos proyectos se ejecutan en local para todos y la URL pública muestra el estado real de la API.
- **Verificación**:
  - CI en verde en ambos repositorios.
  - `/api/ready` devuelve 200 en Render.
  - El indicador muestra el estado verde en Pages.

### Jornada 2: modelo de datos, contratos API, diseño visual y navegación

- **Líder**: definir las colecciones, los campos e índices iniciales, y redactar los contratos (rutas, DTO y códigos de error) de las jornadas 3 a 8 en este archivo.
- **BE**:
  - Revisar el modelo y proponer índices.
  - Configurar el mapeo BSON (convenciones camelCase y enums como string).
  - Crear la inicialización de índices al arrancar.
- **FE**:
  - Definir el layout base (cabecera, menú lateral y contenido) y la paleta.
  - Incorporar React Router con las rutas vacías acordadas, sin pantallas simuladas.
- **Dependencias**: BE y FE dependen del modelo y los contratos del líder.
- **Resultado**: modelo y contratos aprobados, y navegación base desplegada.
- **Verificación**: revisión del contrato en OpenAPI y navegación funcional en Pages.

### Jornada 3: autenticación y seguridad

- **Líder**:
  - Decidir el esquema: JWT con contraseñas hasheadas.
  - Definir la duración del token y la política de contraseñas.
  - Revisar CORS y los encabezados de seguridad.
- **BE**:
  - Implementar `POST /api/auth/login` y el hash de contraseñas.
  - Implementar la emisión y validación de JWT.
  - Crear el usuario administrador inicial por variable de entorno.
  - Escribir las pruebas.
- **FE**:
  - Crear la pantalla de inicio de sesión.
  - Guardar la sesión e incluir el token en el cliente HTTP.
  - Proteger las rutas y cerrar sesión.
  - Manejar la respuesta 401.
- **Dependencias**: FE necesita el contrato de login y el endpoint de BE.
- **Resultado**: acceso autenticado de punta a punta.
- **Verificación**:
  - Pruebas de login válido e inválido.
  - Las rutas protegidas sin token devuelven 401.
  - No hay secretos en el repositorio.

### Jornada 4: usuarios, roles, permisos y categorías

- **Líder**: definir los roles (por ejemplo Administrador, Pañolero y Mecánico) y la matriz de permisos.
- **BE**:
  - Crear el CRUD de usuarios y la asignación de roles.
  - Crear políticas de autorización por endpoint.
  - Crear el CRUD de categorías con nombre único.
  - Escribir las pruebas.
- **FE**:
  - Crear las pantallas de usuarios y categorías.
  - Mostrar u ocultar acciones según el rol.
- **Dependencias**: la autenticación de la jornada 3.
- **Resultado**: administración de usuarios y categorías con permisos efectivos.
- **Verificación**: las pruebas de autorización por rol devuelven 403 donde corresponde.

### Jornada 5: catálogo de repuestos

- **BE**:
  - Crear el CRUD de repuestos (código único, nombre, categoría, unidad, stock mínimo y ubicación).
  - Implementar búsqueda y paginación.
  - Escribir las pruebas.
- **FE**:
  - Crear el listado con búsqueda y paginación.
  - Crear el formulario de alta y edición, y el detalle.
- **Líder**: revisar los índices y el contrato de paginación.
- **Dependencias**: las categorías de la jornada 4.
- **Resultado**: catálogo operativo.
- **Verificación**:
  - Validaciones de duplicados.
  - Búsqueda por código y nombre.

### Jornada 6: vehículos y órdenes de trabajo

- **BE**:
  - Crear el CRUD de vehículos (patente única, interno, marca y modelo).
  - Crear las órdenes de trabajo con sus estados (abierta, en curso y cerrada).
  - Escribir las pruebas.
- **FE**:
  - Crear las pantallas de vehículos y órdenes.
  - Mostrar el detalle de orden con su estado.
- **Líder**: definir las transiciones de estado válidas.
- **Dependencias**: los roles de la jornada 4.
- **Resultado**: vehículos y órdenes gestionables.
- **Verificación**: las transiciones inválidas se rechazan con ProblemDetails.

### Jornada 7: inventario, entradas y salidas

- **Líder**: definir el modelo de movimiento y la regla de stock no negativo.
- **BE**:
  - Registrar entradas, y salidas asociadas a una orden de trabajo.
  - Actualizar el stock de forma atómica con transacciones del replica set.
  - Escribir las pruebas de concurrencia básica.
- **FE**:
  - Crear los formularios de entrada y salida.
  - Mostrar el stock actual por repuesto.
- **Dependencias**: las jornadas 5 y 6.
- **Resultado**: los movimientos se reflejan en el stock.
- **Verificación**:
  - No se puede dejar stock negativo.
  - Cada salida queda vinculada a una orden.

### Jornada 8: ajustes, reversiones, historial y alertas

- **BE**:
  - Implementar los ajustes con motivo y la reversión de movimientos (un movimiento compensatorio, sin borrado).
  - Implementar el historial filtrable.
  - Implementar el endpoint de alertas de stock mínimo.
- **FE**:
  - Crear las pantallas de ajuste e historial.
  - Mostrar el listado de alertas.
- **Líder**: revisar la auditoría (usuario y fecha en cada movimiento).
- **Dependencias**: la jornada 7.
- **Resultado**: trazabilidad completa del stock.
- **Verificación**: una reversión restaura el stock y queda registrada.

### Jornada 9: dashboard e integración

- **BE**: crear los endpoints de indicadores reales (stock bajo, movimientos recientes y órdenes abiertas).
- **FE**: crear el dashboard con esos indicadores, sin datos simulados.
- **Líder**:
  - Hacer la integración de punta a punta.
  - Revisar el rendimiento y los índices.
  - Cargar datos ficticios de demostración.
- **Dependencias**: las jornadas 3 a 8.
- **Resultado**: sistema integrado en producción.
- **Verificación**: recorrido completo en la URL pública.

### Jornada 10: pruebas, correcciones y demostración académica

- **Todos**: corregir los defectos y ampliar las pruebas.
- **Líder**: congelar `main`, ensayar la demo y preparar el guion.
- **BE**: revisar la cobertura de los endpoints críticos.
- **FE**: hacer la revisión visual, la accesibilidad básica y los mensajes de error.
- **Resultado**: versión estable desplegada.
- **Verificación**:
  - CI en verde.
  - Demo ensayada en la URL pública.

## Tareas por integrante

Los integrantes se asignan cuando estén definidos. Formato: `- [ ] J<n> <tarea> — <integrante> — <rama>`.

**Jornada 1**
- [x] J1 Crear organización, repositorios y CI — Líder
- [ ] J1 Crear Atlas M0: usuario `inventory-app` y acceso de red `0.0.0.0/0` — Líder
- [ ] J1 Crear el servicio de Render y cargar `Mongo__ConnectionString` y `Cors__AllowedOrigins__0` — Líder
- [ ] J1 Crear el proyecto de Cloudflare Pages y cargar los secretos y variables de Actions en Inventory.Web — Líder
- [ ] J1 Verificar el primer despliegue público — Líder
- [ ] J1 Invitar al equipo a la organización con rol Member — Líder
- [ ] J1 Onboarding backend — BE
- [ ] J1 Onboarding frontend — FE

## Registro de avances y bloqueos

| Fecha | Integrante | Avance | Bloqueo |
|---|---|---|---|
| 2026-12-02 | Líder | Proyectos base, organización TransportWorkshop, repositorios privados y CI en verde (incluye MongoDB real y Docker) | Faltan las cuentas de Atlas, Render y Cloudflare |

## Preparación de demostraciones

Antes de cada demo:

- Abrir la URL de la API (`/api/health`) unos minutos antes para despertar Render.
- Confirmar que la CI de `main` está en verde y que el último despliegue corresponde al último merge.
- Usar solo datos ficticios.

Guion breve:

1. Objetivo.
2. Avance de la jornada.
3. Demostración en vivo.
4. Próximos pasos.
