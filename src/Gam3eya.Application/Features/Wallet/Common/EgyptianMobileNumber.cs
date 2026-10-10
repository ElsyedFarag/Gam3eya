namespace Gam3eya.Application.Features.Wallet.Common
{
    /// <summary>Egyptian mobile wallet numbers: 010 / 011 / 012 / 015 + 8 digits (Vodafone, Etisalat, Orange, WE).</summary>
    public static class EgyptianMobileNumber
    {
        /// <summary>Accepts 01xxxxxxxxx, +2001xxxxxxxxx, 002001xxxxxxxxx (and Arabic-Indic digits); null when it isn't a valid mobile number.</summary>
        public static string? Normalize(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var digits = new string(raw
                .Select(c => c is >= '\u0660' and <= '\u0669' ? (char)('0' + (c - '\u0660')) : c)
                .Where(char.IsDigit)
                .ToArray());

            if (digits.StartsWith("0020", StringComparison.Ordinal))
            {
                digits = "0" + digits[4..];
            }
            else if (digits.StartsWith("20", StringComparison.Ordinal) && digits.Length == 12)
            {
                digits = "0" + digits[2..];
            }

            return digits.Length == 11
                && digits[0] == '0'
                && digits[1] == '1'
                && digits[2] is '0' or '1' or '2' or '5'
                ? digits
                : null;
        }

        /// <summary>Only the last three digits, for confirmation text: "01•••••678".</summary>
        public static string Mask(string normalized) =>
            normalized.Length == 11 ? $"{normalized[..2]}••••••{normalized[^3..]}" : "•••";
    }
}
