-- Number of users; zero in a new installation, when the initial administrator is created.
CREATE OR ALTER PROCEDURE dbo.spCountUsers
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(*) FROM dbo.Users;
END;
