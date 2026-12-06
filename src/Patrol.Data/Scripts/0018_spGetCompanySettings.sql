-- Data of the company (RF-04) and the parameters of the capacity formula.
CREATE OR ALTER PROCEDURE dbo.spGetCompanySettings
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Name, TimeZoneId, MinLatitude, MaxLatitude, MinLongitude, MaxLongitude, AverageStayMinutes,
           AverageTravelMinutes
    FROM dbo.CompanySettings
    WHERE Id = 1;
END;
