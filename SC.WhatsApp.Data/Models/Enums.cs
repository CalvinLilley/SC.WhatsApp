#nullable enable
namespace SC.WhatsApp.Data.Models;

/// <summary>
/// Optional helper enums. Your DB currently stores these as strings; keep them as strings in POCOs unless you add mapping.
/// </summary>
public static class Enums
{
    public static class MessageDirection
    {
        public const string In = "IN";
        public const string Out = "OUT";
    }

    public static class SecurityQuestionFields
    {
        public const string Pin = "Pin";
        public const string IDNumber = "IDNumber";
        public const string CompanyReg = "CompanyReg";
        public const string Email = "Email";
        public const string CustomerCode = "CustomerCode";
        public const string Custom = "Custom";
    }
}
