-- Registers a client (RF-06, RF-09) and returns its identifier. Replaces the version of script 0014.
CREATE OR ALTER PROCEDURE dbo.spCreateClient
    @Code                    nvarchar(20),
    @ZoneId                  int,
    @PropertyTypeId          int,
    @Name                    nvarchar(150),
    @Address                 nvarchar(300),
    @ContactName             nvarchar(150),
    @Phone                   nvarchar(20),
    @Latitude                decimal(9, 6),
    @Longitude               decimal(9, 6),
    @RiskLevel               tinyint,
    @ContractedRoundsPerWeek tinyint,
    @IsActive                bit
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.Clients (Code, ZoneId, PropertyTypeId, Name, Address, ContactName, Phone, Latitude, Longitude,
                             RiskLevel, ContractedRoundsPerWeek, IsActive)
    VALUES (@Code, @ZoneId, @PropertyTypeId, @Name, @Address, @ContactName, @Phone, @Latitude, @Longitude,
            @RiskLevel, @ContractedRoundsPerWeek, @IsActive);
    SELECT CAST(SCOPE_IDENTITY() AS int);
END;
