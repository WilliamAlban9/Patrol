-- Updates a client, including deactivation (RF-06, RF-08). Clients are never deleted.
CREATE OR ALTER PROCEDURE dbo.spUpdateClient
    @Id                      int,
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
    UPDATE dbo.Clients
    SET ZoneId = @ZoneId,
        PropertyTypeId = @PropertyTypeId,
        Name = @Name,
        Address = @Address,
        ContactName = @ContactName,
        Phone = @Phone,
        Latitude = @Latitude,
        Longitude = @Longitude,
        RiskLevel = @RiskLevel,
        ContractedRoundsPerWeek = @ContractedRoundsPerWeek,
        IsActive = @IsActive
    WHERE Id = @Id;
END;
