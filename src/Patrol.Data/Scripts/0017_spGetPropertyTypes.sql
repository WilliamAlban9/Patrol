-- Property types, for lists.
CREATE OR ALTER PROCEDURE dbo.spGetPropertyTypes
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Name, IsActive
    FROM dbo.PropertyTypes
    ORDER BY Name;
END;
