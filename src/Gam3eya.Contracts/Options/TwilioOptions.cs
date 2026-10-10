namespace Gam3eya.Contracts.Options;

/// <summary>
/// See src/Gam3eya.API/SECRETS.md - AccountSid/AuthToken are real
/// credentials and must come from User Secrets/environment variables in
/// every environment, never from appsettings.json.
/// </summary>
public class TwilioOptions
{
    public const string SectionName = "Twilio";

    /// <summary>Twilio Console > Account > Account SID.</summary>
    public string AccountSid { get; set; } = string.Empty;

    /// <summary>Twilio Console > Account > Auth Token.</summary>
    public string AuthToken { get; set; } = string.Empty;

    /// <summary>
    /// Sender for WhatsApp messages, in Twilio's "whatsapp:+&lt;E.164&gt;"
    /// format (e.g. the WhatsApp Sandbox number while testing, or your
    /// approved WhatsApp Business sender in production).
    /// </summary>
    public string WhatsAppFromNumber { get; set; } = string.Empty;

    /// <summary>Sender for plain SMS fallback, in E.164 format (e.g. +14155238886) - a Twilio phone number, not a WhatsApp sender.</summary>
    public string SmsFromNumber { get; set; } = string.Empty;

    public string ApiBaseUrl { get; set; } = "https://api.twilio.com";
}
