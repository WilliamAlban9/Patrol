-- Editable data of a user (RF-02). The user name and the role are not changed.
CREATE OR ALTER PROCEDURE dbo.spUpdateUser
    @Id             int,
    @FullName       nvarchar(150),
    @IdentityNumber nvarchar(20),
    @Phone          nvarchar(20),
    @Email          nvarchar(150),
    @IsActive       bit
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET FullName = @FullName,
        IdentityNumber = @IdentityNumber,
        Phone = @Phone,
        Email = @Email,
        IsActive = @IsActive
    WHERE Id = @Id;
END;
