# Instrucciones para agentes y asistentes de código

Proyecto: Inventory.Api, la API de gestión de inventario de repuestos de un taller de transporte. Es un proyecto académico con datos ficticios.

## Stack

- .NET 10, C# 14, ASP.NET Core Web API con Controllers.
- MongoDB.Driver.
- xUnit v3 con Microsoft.Testing.Platform y `WebApplicationFactory`.
- MongoDB Community Server local en Windows, replica set `rs0` de un solo nodo y base `TransportWorkshop`. Sin Docker.

## Reglas obligatorias de código

- Absolutamente ningún comentario de código: ni de línea, ni de bloque, ni XML doc. Solo se admiten directivas técnicas imprescindibles, como `#pragma`.
- Eliminar los comentarios que generan las plantillas o las herramientas.
- No usar TODO, FIXME, `#region` ni dejar código muerto.
- Código, clases, métodos, propiedades y variables en inglés.
- Mensajes para el usuario, como el `title` de ProblemDetails, en español.
- Máxima simplicidad y código autoexplicativo. Aplicar SOLID, KISS, DRY y YAGNI con criterio.
- Sin abstracciones prematuras, sin MediatR, sin CQRS, sin microservicios y sin repositorios genéricos.
- Crear interfaces solo cuando exista más de una implementación real o lo exija una prueba.
- Sin dependencias innecesarias. Toda dependencia nueva se coordina con el líder técnico.
- Sin funcionalidades ficticias y sin duplicar lógica. No anticipar necesidades futuras.
- No incorporar código, configuraciones, secretos ni conexiones de otros proyectos.

## Arquitectura

- Un único proyecto de aplicación, `src/Inventory.Api`, y un proyecto de pruebas, `tests/Inventory.Api.Tests`.
- Las carpetas se organizan por funcionalidad cuando hagan falta, por ejemplo `Parts/` con su controlador, modelo y servicio.
- Errores: usar ProblemDetails (`Problem(...)`, `ValidationProblem(...)`). No devolver texto plano.
- Configuración: usar `IOptions<T>` con validación. Los secretos van en user-secrets o en variables de entorno. Nunca en Git.
- Los cambios en contratos API, modelos compartidos, dependencias o arquitectura se coordinan con el líder técnico.

## Flujo de trabajo

- Ramas: `feature/nombre-tarea` o `fix/nombre-tarea` desde `main`. Pull Request obligatorio con revisión.
- Implementar exclusivamente la tarea asignada en `PLAN_TRABAJO.md`.
- Antes de abrir un PR: `dotnet build` sin advertencias y `dotnet test` en verde.
- Toda funcionalidad nueva incluye pruebas de los endpoints.
