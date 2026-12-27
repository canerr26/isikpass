using System.Net.Mail;
using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Auth;

// Rules every account follows, whether a student signs up or an administrator creates it.
public static class AccountRules
{
    public const string PasswordRule = "At least 8 characters with letters and digits.";

    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";

    // A well-formed address that ends with "@" + domain.
    public static bool IsUniversityEmail(string email, string domain) =>
        email.Length > domain.Length + 1 && email.Length <= 254
        && email.EndsWith("@" + domain, StringComparison.Ordinal)
        && MailAddress.TryCreate(email, out var parsed) && parsed.Address == email;

    public static bool IsStrongPassword(string? password) =>
        password is { Length: >= 8 and <= 128 } && password.Any(char.IsLetter) && password.Any(char.IsDigit);

    // The unique indexes on e-mail and student number decide, so parallel sign-ups cannot both win.
    public static async Task SaveNewAsync(this AppDb db, User user, CancellationToken ct)
    {
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            db.Users.Remove(user);
            throw new DomainException("Account exists", "An account with this e-mail address or student number already exists.");
        }
    }
}
