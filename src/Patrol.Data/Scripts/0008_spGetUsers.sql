-- Users for the management page (RF-02), without the password hash.
CREATE OR ALTER PROCEDURE dbo.spGetUsers
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, UserName, FullName, IdentityNumber, Phone, Email, Role, IsActive, LockoutEndUtc
    FROM dbo.Users
    ORDER BY Role, FullName;
END;
