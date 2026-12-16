namespace IsikPass.Api.Web;

// Collects form errors and reports them all at once (400 with "errors").
public sealed class FieldErrors
{
    private readonly Dictionary<string, string[]> errors = [];

    public FieldErrors Check(bool valid, string field, string message)
    {
        if (!valid) errors.TryAdd(field, [message]);
        return this;
    }

    public void ThrowIfAny()
    {
        if (errors.Count > 0) throw new ValidationException(errors);
    }
}
