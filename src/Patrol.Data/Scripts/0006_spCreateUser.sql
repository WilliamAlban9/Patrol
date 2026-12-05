-- Creates a user (RF-02) and returns its identifier.
CREATE OR ALTER PROCEDURE dbo.spCreateUser
    @UserName       nvarchar(50),
    @FullName       nvarchar(150),
    @Role           varchar(20),
    @PasswordHash   varchar(100),
    @IdentityNumber nvarchar(20)  = NULL,
    @Phone          nvarchar(20)  = NULL,
    @Email          nvarchar(150) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.Users (UserName, FullName, Role, PasswordHash, IdentityNumber, Phone, Email)
    VALUES (@UserName, @FullName, @Role, @PasswordHash, @IdentityNumber, @Phone, @Email);
    SELECT CAST(SCOPE_IDENTITY() AS int);
END;
