CREATE OR ALTER PROCEDURE dbo.usp_WhatsAppLine_Get
    @PhoneNumberId NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP 1 *
    FROM dbo.WhatsAppLine
    WHERE PhoneNumberId = @PhoneNumberId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_WhatsAppLine_GetMenu
    @PhoneNumberId NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT f.FeatureCode, f.FeatureName, f.SortOrder, f.IsActive
    FROM dbo.WhatsAppLineFeature wlf
    INNER JOIN dbo.Feature f ON f.FeatureCode = wlf.FeatureCode
    WHERE wlf.PhoneNumberId = @PhoneNumberId
      AND wlf.IsEnabled = 1
      AND f.IsActive = 1
    ORDER BY COALESCE(wlf.SortOrder, f.SortOrder), f.FeatureName;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_UserSession_GetOrCreate
    @PhoneNumberId NVARCHAR(50),
    @FromNumber NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @SessionId BIGINT;

    SELECT TOP 1 @SessionId = SessionId
    FROM dbo.UserSession
    WHERE PhoneNumberId = @PhoneNumberId AND FromNumber = @FromNumber;

    IF @SessionId IS NULL
    BEGIN
        INSERT INTO dbo.UserSession
        (
            PhoneNumberId, FromNumber, AuthenticatedUntilUtc, OtpTrustedUntilUtc,
            ActiveCustomerCode, ActiveSiteKey, AuthState, FailedAuthAttempts,
            LockUntilUtc, LastSeenUtc, CreatedUtc
        )
        VALUES
        (
            @PhoneNumberId, @FromNumber, '1900-01-01', NULL,
            NULL, NULL, 'NONE', 0,
            NULL, SYSUTCDATETIME(), SYSUTCDATETIME()
        );

        SET @SessionId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.UserSession SET LastSeenUtc = SYSUTCDATETIME() WHERE SessionId = @SessionId;
    END

    SELECT TOP 1 * FROM dbo.UserSession WHERE SessionId = @SessionId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_UserSession_SetAuthenticated
    @SessionId BIGINT,
    @AuthenticatedUntilUtc DATETIME2,
    @AuthState NVARCHAR(50)
AS
BEGIN
    UPDATE dbo.UserSession
    SET AuthenticatedUntilUtc = @AuthenticatedUntilUtc,
        AuthState = @AuthState,
        FailedAuthAttempts = 0,
        LockUntilUtc = NULL,
        LastSeenUtc = SYSUTCDATETIME()
    WHERE SessionId = @SessionId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_UserSession_SetActiveAccount
    @SessionId BIGINT,
    @CustomerCode NVARCHAR(30),
    @SiteKey NVARCHAR(20) = NULL,
    @AuthState NVARCHAR(50)
AS
BEGIN
    UPDATE dbo.UserSession
    SET ActiveCustomerCode = @CustomerCode,
        ActiveSiteKey = @SiteKey,
        AuthState = @AuthState,
        LastSeenUtc = SYSUTCDATETIME()
    WHERE SessionId = @SessionId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_UserSession_Clear
    @SessionId BIGINT
AS
BEGIN
    UPDATE dbo.UserSession
    SET AuthenticatedUntilUtc = '1900-01-01',
        OtpTrustedUntilUtc = NULL,
        ActiveCustomerCode = NULL,
        ActiveSiteKey = NULL,
        AuthState = 'NONE',
        FailedAuthAttempts = 0,
        LockUntilUtc = NULL,
        LastSeenUtc = SYSUTCDATETIME()
    WHERE SessionId = @SessionId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_UserSessionAccount_Replace
    @SessionId BIGINT,
    @AccountsJson NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM dbo.UserSessionAccount WHERE SessionId = @SessionId;

    INSERT INTO dbo.UserSessionAccount (SessionId, CustomerCode, CustomerName, SiteKey, SortOrder)
    SELECT
        @SessionId,
        j.CustomerCode,
        j.CustomerName,
        j.SiteKey,
        j.SortOrder
    FROM OPENJSON(@AccountsJson)
    WITH
    (
        CustomerCode NVARCHAR(30) '$.CustomerCode',
        CustomerName NVARCHAR(200) '$.CustomerName',
        SiteKey NVARCHAR(20) '$.SiteKey',
        SortOrder INT '$.SortOrder'
    ) j;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_UserSessionAccount_List
    @SessionId BIGINT
AS
BEGIN
    SELECT SessionId, CustomerCode, CustomerName, SiteKey, SortOrder
    FROM dbo.UserSessionAccount
    WHERE SessionId = @SessionId
    ORDER BY SortOrder, CustomerCode;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_MessageLog_Insert
    @PhoneNumberId NVARCHAR(50),
    @FromNumber NVARCHAR(50) = NULL,
    @Direction NVARCHAR(10),
    @Provider NVARCHAR(30),
    @ProviderMessageId NVARCHAR(120) = NULL,
    @MessageType NVARCHAR(30) = NULL,
    @BodyText NVARCHAR(MAX) = NULL,
    @RawJson NVARCHAR(MAX) = NULL
AS
BEGIN
    INSERT INTO dbo.MessageLog
    (
        PhoneNumberId, FromNumber, Direction, Provider,
        ProviderMessageId, MessageType, BodyText, RawJson, CreatedUtc
    )
    VALUES
    (
        @PhoneNumberId, @FromNumber, @Direction, @Provider,
        @ProviderMessageId, @MessageType, @BodyText, @RawJson, SYSUTCDATETIME()
    );

    SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_AuthAudit_Insert
    @PhoneNumberId NVARCHAR(50),
    @FromNumber NVARCHAR(50),
    @EventType NVARCHAR(60),
    @Detail NVARCHAR(MAX) = NULL
AS
BEGIN
    INSERT INTO dbo.AuthAudit (PhoneNumberId, FromNumber, EventType, Detail, CreatedUtc)
    VALUES (@PhoneNumberId, @FromNumber, @EventType, @Detail, SYSUTCDATETIME());
END;
GO
