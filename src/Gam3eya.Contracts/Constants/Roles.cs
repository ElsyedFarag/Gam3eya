namespace Gam3eya.Contracts.Constants;

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string User = "User";

    // Back-office staff roles (see StaffAccess for what each one may do).
    // SuperAdmin = "مسئول النظام": the only role that can create staff
    // accounts and hand out these roles.
    public const string Finance = "Finance";
    public const string Support = "Support";
    public const string Compliance = "Compliance";
    public const string Auditor = "Auditor";
}