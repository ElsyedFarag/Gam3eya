namespace Gam3eya.Application.Common.Exceptions;

public sealed class ForbiddenException : Exception
{
    public ForbiddenException(string message = "Access denied.")
        : base(message)
    {
    }
}
