-- One client for the edit page (RF-06). Replaces the version of script 0013.
CREATE OR ALTER PROCEDURE dbo.spGetClientById
    @Id int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Code, ZoneId, PropertyTypeId, Name, Address, ContactName, Phone, Latitude, Longitude,
           CAST(RiskLevel AS int) AS RiskLevel, CAST(ContractedRoundsPerWeek AS int) AS ContractedRoundsPerWeek, IsActive
    FROM dbo.Clients
    WHERE Id = @Id;
END;
