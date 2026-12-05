-- One user for the management pages (RF-02, RF-03), without the password hash.
CREATE OR ALTER PROCEDURE dbo.spGetUserById
    @Id int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, UserName, FullName, IdentityNumber, Phone, Email, Role, IsActive, LockoutEndUtc
    FROM dbo.Users
    WHERE Id = @Id;
END;
