SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'TransportWorkshopInventory_Export'
    THROW 50010, N'Este script solo se ejecuta sobre la copia TransportWorkshopInventory_Export.', 1;

BEGIN TRANSACTION;

DECLARE @administrator uniqueidentifier = (SELECT Id FROM AspNetRoles WHERE NormalizedName = N'ADMINISTRATOR');
DECLARE @basic uniqueidentifier = (SELECT Id FROM AspNetRoles WHERE NormalizedName = N'USER');

INSERT INTO AspNetUserRoles (UserId, RoleId)
SELECT link.UserId, @basic
FROM AspNetUserRoles link
WHERE link.RoleId = @administrator
  AND NOT EXISTS (SELECT 1 FROM AspNetUserRoles other WHERE other.UserId = link.UserId AND other.RoleId = @basic);

DELETE FROM AspNetUserRoles WHERE RoleId = @administrator;

UPDATE AspNetUsers
SET PasswordHash = NULL,
    SecurityStamp = CONVERT(nvarchar(36), NEWID()),
    ConcurrencyStamp = CONVERT(nvarchar(36), NEWID()),
    IsEnabled = 0,
    LockoutEnd = NULL,
    AccessFailedCount = 0;

DELETE FROM AspNetUserTokens;
DELETE FROM AspNetUserLogins;
DELETE FROM AspNetUserClaims;

COMMIT TRANSACTION;
