CREATE OR ALTER PROCEDURE dbo.usp_Identity_GetLinkedAccounts
    @FromNumber NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        'ABC001' AS CustomerCode,
        'Acme Pty' AS CustomerName,
        'LIVE' AS SiteKey,
        'accounts@acme.com' AS Email
    UNION ALL
    SELECT
        'XYZ123',
        'Acme Farms',
        'LIVE',
        'farms@acme.com';
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Auth_VerifySecurityAnswer
    @FromNumber NVARCHAR(50),
    @QuestionField NVARCHAR(100),
    @Answer NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CASE WHEN @Answer = '1234' THEN 1 ELSE 0 END;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Otp_Create
    @FromNumber NVARCHAR(50),
    @CodeLength INT,
    @ExpiresMinutes INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        CAST(1 AS BIT) AS Ok,
        '654321' AS OtpCode,
        DATEADD(MINUTE, @ExpiresMinutes, SYSUTCDATETIME()) AS ExpiresUtc,
        'accounts@acme.com' AS EmailTo,
        'a***@acme.com' AS EmailMasked,
        'primary' AS TargetId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Otp_Verify
    @FromNumber NVARCHAR(50),
    @OtpCode NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CASE WHEN @OtpCode = '654321' THEN 1 ELSE 0 END;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Finance_GetBalance
    @CustomerCode NVARCHAR(30),
    @AsAtDate DATETIME2
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        CAST(1 AS BIT) AS Ok,
        CAST(1234.56 AS DECIMAL(18,2)) AS Balance,
        'ZAR' AS Currency,
        @AsAtDate AS AsAtDate;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_Finance_GetAgeSummary
    @CustomerCode NVARCHAR(30),
    @AsAtDate DATETIME2
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 'Current' AS BucketName, CAST(100.00 AS DECIMAL(18,2)) AS Amount
    UNION ALL SELECT '30', 200.00
    UNION ALL SELECT '60', 300.00
    UNION ALL SELECT '90+', 400.00;
END;
GO
