-- Registers a client (RF-06, RF-09) and returns its identifier.
CREATE OR ALTER PROCEDURE dbo.spCreateClient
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
    INSERT INTO dbo.Clients (ZoneId, PropertyTypeId, Name, Address, ContactName, Phone, Latitude, Longitude,
                             RiskLevel, ContractedRoundsPerWeek, IsActive)
    VALUES (@ZoneId, @PropertyTypeId, @Name, @Address, @ContactName, @Phone, @Latitude, @Longitude,
            @RiskLevel, @ContractedRoundsPerWeek, @IsActive);
    SELECT CAST(SCOPE_IDENTITY() AS int);
END;
