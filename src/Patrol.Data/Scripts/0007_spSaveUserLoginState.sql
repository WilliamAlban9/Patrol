-- Result of a sign-in attempt or an unlock: consecutive failures and end of the lockout (RN-16, RF-03).
CREATE OR ALTER PROCEDURE dbo.spSaveUserLoginState
    @Id               int,
    @FailedLoginCount int,
    @LockoutEndUtc    datetime2(0) NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET FailedLoginCount = @FailedLoginCount,
        LockoutEndUtc = @LockoutEndUtc
    WHERE Id = @Id;
END;
