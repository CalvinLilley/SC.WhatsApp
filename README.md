# SC.WhatsApp

Cloud WhatsApp bot with a SignalR on-site connector and SQL Server stored procedures (dbo schema).

## Projects

- `SC.WhatsApp.API`: cloud webhook, session/auth state machine, command routing.
- `SC.WhatsApp.Connector`: on-site connector that executes stored procedures and returns DTOs.
- `SC.WhatsApp.Contracts`: shared SignalR and operation DTO contracts.
- `SC.WhatsApp.Data`: cloud Dapper repositories and models.

## Configuration

### Cloud API (`SC.WhatsApp.API/appsettings*.json`)

- `ConnectionStrings:WhatsAppDb`: `Server=SOLUTUS-002\MSSQL2025;...;Encrypt=False;TrustServerCertificate=True;`
- `Connector:SharedSecret`: JWT shared key for SignalR connector auth.
- `WhatsApp:Meta:*`: VerifyToken, AppSecret, AccessToken, PhoneNumberId.

Set secrets via environment variables in production.

### Connector (`SC.WhatsApp.Connector/appsettings.json`)

- `ConnectionStrings:SiteDb`: SQL Server used by dummy SYSPRO stored procs.
- `Connector:SiteId`: site registration id used by line routing.
- `Connector:CloudUrl`: API public URL (ngrok in dev).
- `Connector:SharedSecret`: same shared secret as cloud.

## SQL scripts

- `sql/onsite/001_dummy_stored_procs.sql`: required on-site dummy procs in `dbo`.
- `sql/cloud/001_cloud_stored_procs.sql`: cloud helper procs in `dbo`.

## Auth state machine

States in `dbo.UserSession.AuthState`:

- `NONE`
- `AWAIT_SECURITY`
- `AWAIT_OTP`
- `AWAIT_ACCOUNT_SELECT`
- `AUTHENTICATED`

Flow:

1. Load `dbo.WhatsAppLine` by `phone_number_id`.
2. Get/create `dbo.UserSession`.
3. `auth.getIdentity` via connector.
4. Optional security answer (`auth.verifySecurity`).
5. Optional OTP (`otp.create` / `otp.verify`).
6. Account select (`1`, `2`, ...).
7. Set `AuthenticatedUntilUtc` + active customer.

## Commands

After auth:

- `menu`
- `balance`
- `age`
- `change customer`
- `logout`

## Manual test checklist

1. Run SQL scripts in the right environments (cloud + onsite).
2. Start API on Kestrel/IIS Express.
3. Expose API with ngrok for Meta webhook callback.
4. Start connector console.
   - Should retry until connected.
   - Should send `Hello` and re-send after reconnect.
5. Send WhatsApp `Hi`.
6. Reply security answer `1234` when prompted.
7. If OTP enabled, reply `654321`.
8. If multiple accounts returned, choose `1` or `2`.
9. Run `balance`, `age`, `menu`, `change customer`, and `logout`.
10. Verify `dbo.MessageLog` and `dbo.AuthAudit` entries.
