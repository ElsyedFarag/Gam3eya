namespace Gam3eya.Application.Common.Helpers;

/// <summary>
/// Turns a raw User-Agent header into a short, human-readable device label
/// for the "active sessions" screen. Deliberately a tiny, dependency-free
/// substring matcher: the goal is "does this look like my phone/laptop?",
/// not precise fingerprinting, so a full UA-parsing library isn't worth it.
/// </summary>
public static class UserAgentDescriber
{
    public const int MaxStoredLength = 512;

    public static string? Truncate(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return null;
        }

        var trimmed = userAgent.Trim();
        return trimmed.Length <= MaxStoredLength ? trimmed : trimmed[..MaxStoredLength];
    }

    public static string Describe(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return "جهاز غير معروف";
        }

        var browser = DetectBrowser(userAgent);
        var os = DetectOs(userAgent);

        return (browser, os) switch
        {
            (null, null) => "جهاز غير معروف",
            (null, _) => os!,
            (_, null) => browser!,
            _ => $"{browser} على {os}",
        };
    }

    // Order matters: Edge and Opera also contain "Chrome", Chrome also
    // contains "Safari", so the more specific tokens are checked first.
    private static string? DetectBrowser(string ua)
    {
        if (Has(ua, "Edg/") || Has(ua, "EdgA/") || Has(ua, "EdgiOS/")) return "Edge";
        if (Has(ua, "OPR/") || Has(ua, "Opera")) return "Opera";
        if (Has(ua, "SamsungBrowser")) return "Samsung Internet";
        if (Has(ua, "Firefox/") || Has(ua, "FxiOS/")) return "Firefox";
        if (Has(ua, "Chrome/") || Has(ua, "CriOS/")) return "Chrome";
        if (Has(ua, "Safari/")) return "Safari";
        return null;
    }

    private static string? DetectOs(string ua)
    {
        // iPhone/iPad UAs also contain "like Mac OS X", so check them first.
        if (Has(ua, "iPhone")) return "iPhone";
        if (Has(ua, "iPad")) return "iPad";
        if (Has(ua, "Android")) return "Android";
        if (Has(ua, "Windows")) return "Windows";
        if (Has(ua, "Mac OS X") || Has(ua, "Macintosh")) return "macOS";
        if (Has(ua, "CrOS")) return "ChromeOS";
        if (Has(ua, "Linux")) return "Linux";
        return null;
    }

    private static bool Has(string source, string token) =>
        source.Contains(token, StringComparison.OrdinalIgnoreCase);
}
