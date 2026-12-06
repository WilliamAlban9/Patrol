-- Identifier of the client with a given code, active or not, to keep codes unique (RF-06).
CREATE OR ALTER PROCEDURE dbo.spGetClientIdByCode
    @Code nvarchar(20)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id FROM dbo.Clients WHERE Code = @Code;
END;
