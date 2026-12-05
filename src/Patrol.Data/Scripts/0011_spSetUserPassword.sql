-- New password set by the administrator (RF-03); it also clears the failed attempts and the lockout.
CREATE OR ALTER PROCEDURE dbo.spSetUserPassword
    @Id           int,
    @PasswordHash varchar(100)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET PasswordHash = @PasswordHash,
        FailedLoginCount = 0,
        LockoutEndUtc = NULL
    WHERE Id = @Id;
END;
