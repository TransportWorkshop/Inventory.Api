# Propuesta para revisión: gestiones, empresas y locales, auditoría y servicios a terceros

Estado: implementado el 2026-12-07 a pedido del usuario, pendiente de revisión del líder técnico. Las decisiones tomadas para las preguntas del final:

- Gestiones: Pañol, Taller y Servicios a terceros. El menú muestra a cada rol solo lo que puede usar; no se agregó un selector de gestión aparte.
- Roles y matriz: implementados como en el punto 3, con políticas por rol en lugar de permisos dentro del token. Diferencias: "órdenes propias" del mecánico son las que él pasó a En curso; el gerente administra cuentas salvo las de administradores y gerentes, y no crea roles, empresas ni locales; ni la auditoría ni los usuarios se filtran por empresa.
- Empresas y locales: catálogo, stock, vehículos y órdenes por local (no hay `PartStock` compartido ni transferencias). El local activo viaja en el encabezado `X-Branch-Id`, validado en cada petición, en lugar de un token por contexto. Una cuenta tiene un rol global y una lista de locales, no un rol por local. Los datos existentes pasaron al "Local inicial".
- Servicios a terceros: tabla `Clients` y `ClientId` opcional en vehículos. Una orden de un vehículo de cliente es un servicio a terceros; no hay `ServiceOrders`, precios ni comprobantes.
- Auditoría: `AuditEntries` con `ClosedAt` y `ClosedById` en órdenes. También se registran altas, ediciones y bajas de repuestos, categorías y vehículos. No se registran inicios de sesión. No se restringieron permisos de `UPDATE`/`DELETE` en la base ni se definió retención.

El resto del documento conserva la propuesta original como referencia.

## 1. Qué existe hoy

- **Roles:** `Administrator` y `User`. La API tiene una sola política (`Administrator`). Cualquier rol nuevo que se cree desde `/admin/roles` solo agrupa cuentas y tiene acceso de consulta.
- **Empresas y locales:** no existen. No hay `CompanyId` ni `BranchId` en usuarios, repuestos, stock, vehículos, órdenes ni movimientos. Todos los usuarios ven todos los datos.
- **Auditoría:** solo hay historial de stock. Cada movimiento guarda el usuario (`UserId`), la fecha (`CreatedAt`), el tipo, la cantidad, el stock resultante, el motivo, la orden y, si es una reversión, el movimiento que anula. Las órdenes guardan quién las abrió y cuándo.
- **Lo que no se registra:**
  - Cambios de estado de órdenes (quién y cuándo pasó a En curso o Cerrada). No hay fecha de cierre.
  - Edición de órdenes, repuestos, categorías y vehículos.
  - Altas, ediciones, habilitación y cambios de contraseña de usuarios.
  - Altas y ediciones de roles.
  - Inicios de sesión fallidos y exitosos.
- **Vehículos y órdenes:** con los contratos actuales ya se puede armar el historial por vehículo (`GET /api/work-orders?vehicleId=`) y los repuestos por orden (`GET /api/movements?workOrderId=`). El frontend ya lo muestra. Falta la fecha de cierre para saber cuándo terminó una reparación.

## 2. Auditoría

### Propuesta

Tabla `AuditEntries`, de solo inserción:

| Campo | Tipo | Uso |
|---|---|---|
| `Id` | `bigint` | Identificador. |
| `OccurredAt` | `datetimeoffset` | Fecha y hora UTC. |
| `UserId` | `uniqueidentifier` | Quién lo hizo. |
| `Action` | `nvarchar(50)` | Por ejemplo `User.Created`, `User.RolesChanged`, `WorkOrder.StatusChanged`. |
| `EntityType`, `EntityId` | `nvarchar` | Sobre qué registro se actuó. |
| `Summary` | `nvarchar(500)` | Cambio legible, sin contraseñas ni tokens. |
| `CompanyId`, `BranchId` | `int?` | Si se aprueba el modelo de empresas y locales. |

- Se escribe desde los servicios, dentro de la misma transacción que el cambio, con un `IAuditRepository`. Así un cambio no queda sin su registro.
- Endpoint `GET /api/audit`, solo para administradores, con filtros por usuario, entidad, acción y fechas.
- En la base, el usuario de la aplicación no tiene permisos de `UPDATE` ni `DELETE` sobre la tabla.
- Se agrega `ClosedAt` y `ClosedByUserId` a `WorkOrders`.
- El historial de stock sigue igual. La pantalla `/movimientos` ya aclara que no es una auditoría completa.

## 3. Gestiones y matriz de acceso

### Propuesta de las tres gestiones

Es una suposición para validar.

1. **Pañol:** repuestos, categorías, stock, movimientos y reposición.
2. **Taller:** vehículos, órdenes de trabajo y repuestos usados por orden.
3. **Servicios a terceros:** empresas cliente y trabajos prestados (ver punto 5).

Administración (usuarios, roles, empresas, locales y auditoría) queda aparte de las tres gestiones y solo la ven los administradores.

### Roles propuestos y matriz

C = consultar, R = registrar o crear, E = editar o cambiar estado, X = sin acceso.

| Acción | Administrador | Gerente | Encargado de pañol | Jefe de taller | Mecánico | Consulta |
|---|---|---|---|---|---|---|
| Ver panel e informes | C | C | C (Pañol) | C (Taller) | X | C |
| Repuestos y categorías | C R E | C R E | C R E | C | C | C |
| Entradas y ajustes de stock | R | R | R | X | X | X |
| Salidas a órdenes | R | R | R | R | R (propias órdenes) | X |
| Reversiones | R | R | R | X | X | X |
| Vehículos | C R E | C R E | C | C R E | C | C |
| Órdenes de trabajo | C R E | C R E | C | C R E | C, cambiar a En curso | C |
| Servicios a terceros | C R E | C R E | X | C R | X | X |
| Usuarios, roles, empresas y locales | C R E | C (su empresa) | X | X | X | X |
| Auditoría | C | C (su empresa) | X | X | X | X |

- Administrador y gerente acceden a las tres gestiones. El resto ve solo la gestión de su función.
- Implementación: la API pasaría de una política a políticas por permiso (por ejemplo `Stock.Register`, `WorkOrders.Manage`), con el permiso dentro del token. El frontend solo oculta lo que la API ya niega.

### Selector de gestión

- Solo aparece en el menú lateral si la persona tiene acceso a más de una gestión. Cambia el menú y la página de inicio, nunca los permisos.
- La elección se guarda en una cookie no sensible. Si la gestión elegida deja de estar permitida, vuelve a la primera disponible.

## 4. Empresas y locales

### Modelo propuesto

- `Companies` (`Id`, `Name`, `TaxId`, `IsEnabled`).
- `Branches`, es decir locales (`Id`, `CompanyId`, `Name`, `Address`, `IsEnabled`).
- `UserBranchAccess` (`UserId`, `BranchId`, `Role`): una persona puede tener roles distintos en cada local.
- Se agrega `BranchId` obligatorio a:
  - `Vehicles` y `WorkOrders`.
  - Los movimientos de stock.
  - El stock. Este punto depende de la respuesta 4: un catálogo de repuestos compartido por empresa y el stock separado por local en `PartStock (PartId, BranchId, Stock, MinimumStock)`.

### Contexto activo y separación de datos

- **Contexto en el token:** al iniciar sesión se elige empresa y local entre los permitidos. El token incluye `branch_id` y el rol en ese local. Cambiar de contexto emite un token nuevo con `POST /api/auth/context`, y la API comprueba que el usuario tenga acceso a ese local.
- **Filtros por local:** en los repositorios, los filtros por `BranchId` salen del contexto del request, nunca de un parámetro del cliente. Se agregan pruebas que intentan leer y escribir datos de otro local y esperan 404 o 403.
- **Interfaz:** la cabecera muestra siempre la empresa y el local activos. Si hay más de uno, un selector permite cambiarlos.

### Riesgo

Es el cambio más grande. Afecta todas las tablas, todos los repositorios y la migración de los datos existentes, que habría que asignar a una empresa y un local iniciales.

## 5. Servicios a otras empresas

Propuesta mínima, a confirmar:

- `ClientCompanies`: empresas a las que se presta el servicio.
- `ServiceOrders`: servicio prestado, con cliente, vehículo del cliente o propio, descripción, estado, fechas y local que lo presta.
- Los repuestos usados salen como movimientos vinculados a la orden de servicio, igual que en las órdenes de trabajo. También podría ser una orden de trabajo con cliente externo, lo que evita duplicar lógica.
- Pantallas: listado y alta de clientes, órdenes de servicio, y un informe por cliente de servicios y repuestos consumidos.
- Permisos: ver la matriz del punto 3.

## 6. Preguntas para definir antes de implementar

### Gestiones y roles

1. ¿Las tres gestiones son Pañol, Taller y Servicios a terceros, o son otras?
2. ¿Qué roles existen en el taller real? ¿La matriz del punto 3 refleja lo que debe poder hacer cada uno?
3. ¿El gerente puede gestionar usuarios de su empresa o solo consultar?
4. ¿Un mecánico puede registrar salidas de stock o solo el pañolero?

### Empresas y locales

5. ¿El catálogo de repuestos es único por empresa con stock separado por local, o cada local tiene su propio catálogo?
6. ¿Se pueden transferir repuestos entre locales? Si se puede, haría falta un movimiento de transferencia.
7. ¿Los vehículos pertenecen a una empresa o a un local?
8. ¿A qué empresa y local se asignan los datos que ya existen?

### Servicios a terceros

9. ¿Qué servicios se prestan (reparación, mantenimiento, venta de repuestos, otros)?
10. ¿Qué datos de la empresa cliente hacen falta (CUIT, contacto, condiciones)?
11. ¿Se registran precios o costos? Hoy el sistema no maneja montos.
12. ¿Hace falta emitir un comprobante?

### Auditoría

13. ¿Cuánto tiempo se conservan los registros?
14. ¿Quién puede consultarlos?
15. ¿Hace falta registrar también las consultas, o solo los cambios?
