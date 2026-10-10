namespace Gam3eya.Application.Common.Helpers;

public static class PhoneMasking
{
    /// <summary>Keeps only the last 4 digits visible, e.g. "+201********890" - enough for the user to recognize their own number without fully echoing it back.</summary>
    public static string Mask(string phoneNumber)
    {
        if (phoneNumber.Length <= 4)
        {
            return phoneNumber;
        }

        var visibleSuffix = phoneNumber[^4..];
        return new string('*', phoneNumber.Length - 4) + visibleSuffix;
    }
}

public static class EmailMasking
{
    /// <summary>
    /// Keeps the first 2 characters of the local part and the whole domain
    /// visible, e.g. "ah****@gmail.com" - enough for someone searching by
    /// email to recognize the account they meant to find, without fully
    /// exposing another user's email address to whoever is doing the search.
    /// </summary>
    public static string Mask(string email)
    {
        var atIndex = email.IndexOf('@');
        if (atIndex <= 2)
        {
            return email;
        }

        var localPart = email[..atIndex];
        var domainPart = email[atIndex..];
        var visiblePrefix = localPart[..2];
        return visiblePrefix + new string('*', localPart.Length - 2) + domainPart;
    }
}
