namespace SC.WhatsApp.API.Core.Constants;

public static class AuthStates
{
    public const string None = "NONE";
    public const string AwaitSecurity = "AWAIT_SECURITY";
    public const string AwaitOtp = "AWAIT_OTP";
    public const string AwaitAccountSelect = "AWAIT_ACCOUNT_SELECT";
    public const string Authenticated = "AUTHENTICATED";
}
