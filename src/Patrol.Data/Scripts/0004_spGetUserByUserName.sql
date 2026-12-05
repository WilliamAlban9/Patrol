-- User with the fields needed to sign in (RF-01).
CREATE OR ALTER PROCEDURE dbo.spGetUserByUserName
    @UserName nvarchar(50)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, UserName, FullName, Role, PasswordHash, IsActive, CAST(FailedLoginCount AS int) AS FailedLoginCount,
           LockoutEndUtc
    FROM dbo.Users
    WHERE UserName = @UserName;
END;
