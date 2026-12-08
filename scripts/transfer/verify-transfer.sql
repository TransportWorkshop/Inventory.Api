SET NOCOUNT ON;

SELECT DB_NAME() AS base_de_datos;

SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;

SELECT tabla, filas FROM (VALUES
    (N'Companies', (SELECT COUNT(*) FROM Companies)),
    (N'Branches', (SELECT COUNT(*) FROM Branches)),
    (N'AspNetRoles', (SELECT COUNT(*) FROM AspNetRoles)),
    (N'AspNetUsers', (SELECT COUNT(*) FROM AspNetUsers)),
    (N'UserBranches', (SELECT COUNT(*) FROM UserBranches)),
    (N'Categories', (SELECT COUNT(*) FROM Categories)),
    (N'Clients', (SELECT COUNT(*) FROM Clients)),
    (N'Parts', (SELECT COUNT(*) FROM Parts)),
    (N'Vehicles', (SELECT COUNT(*) FROM Vehicles)),
    (N'WorkOrders', (SELECT COUNT(*) FROM WorkOrders)),
    (N'StockMovements', (SELECT COUNT(*) FROM StockMovements)),
    (N'AuditEntries', (SELECT COUNT(*) FROM AuditEntries))
) AS counts (tabla, filas);

SELECT
    SUM(CASE WHEN PasswordHash IS NOT NULL THEN 1 ELSE 0 END) AS cuentas_con_clave,
    SUM(CASE WHEN IsEnabled = 1 THEN 1 ELSE 0 END) AS cuentas_habilitadas
FROM AspNetUsers;

SELECT COUNT(*) AS administradores
FROM AspNetUserRoles link
JOIN AspNetRoles role ON role.Id = link.RoleId AND role.NormalizedName = N'ADMINISTRATOR';

SELECT COUNT(*) AS repuestos_con_stock_distinto_al_historial
FROM Parts part
WHERE part.Stock <> ISNULL((SELECT SUM(movement.Quantity) FROM StockMovements movement WHERE movement.PartId = part.Id), 0);
