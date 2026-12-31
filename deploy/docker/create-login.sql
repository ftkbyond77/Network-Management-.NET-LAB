-- The API does not use the administrator account. It gets a login that can
-- reach only its own database. db_owner is needed for migrations.
IF DB_ID('NetworkManagement') IS NULL CREATE DATABASE NetworkManagement;
GO
-- After a restart an existing database may still be opening.
DECLARE @tries int = 0;
WHILE DATABASEPROPERTYEX('NetworkManagement', 'Collation') IS NULL AND @tries < 60
BEGIN
    WAITFOR DELAY '00:00:01';
    SET @tries += 1;
END
GO
IF SUSER_ID('netmgmt_api') IS NULL CREATE LOGIN netmgmt_api WITH PASSWORD = '$(API_DB_PASSWORD)';
ELSE ALTER LOGIN netmgmt_api WITH PASSWORD = '$(API_DB_PASSWORD)';
GO
USE NetworkManagement;
IF USER_ID('netmgmt_api') IS NULL CREATE USER netmgmt_api FOR LOGIN netmgmt_api;
ALTER ROLE db_owner ADD MEMBER netmgmt_api;
GO
