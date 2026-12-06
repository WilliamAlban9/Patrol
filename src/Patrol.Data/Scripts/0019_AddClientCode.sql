-- Client code: the company's own alphanumeric identifier of each client (RF-06). Required and unique, even among
-- inactive clients. Clients registered before this script get a provisional code (C + identifier) to edit later.
ALTER TABLE dbo.Clients ADD Code nvarchar(20) NULL;
GO

UPDATE dbo.Clients SET Code = CONCAT(N'C', Id) WHERE Code IS NULL;
GO

ALTER TABLE dbo.Clients ALTER COLUMN Code nvarchar(20) NOT NULL;
GO

CREATE UNIQUE INDEX UQ_Clients_Code ON dbo.Clients (Code);
GO
