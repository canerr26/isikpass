namespace IsikPass.Api.Domain;

// A business rule was broken. The API answers 409 Conflict.
public sealed class DomainException(string title, string detail) : Exception(detail)
{
    public string Title { get; } = title;

    public static void ThrowIfNot(bool condition, string title, string detail)
    {
        if (!condition) throw new DomainException(title, detail);
    }
}
