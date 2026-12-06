-- Updates a client, including its code and deactivation (RF-06, RF-08). Replaces the version of script 0015.
CREATE OR ALTER PROCEDURE dbo.spUpdateClient
    @Id                      int,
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
    UPDATE dbo.Clients
    SET Code = @Code,
        ZoneId = @ZoneId,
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
