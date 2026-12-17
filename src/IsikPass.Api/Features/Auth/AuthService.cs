using System.Net.Mail;
using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IsikPass.Api.Features.Auth;

public sealed class AuthService(AppDb db, IPasswordHasher<User> hasher, IOptions<AppOptions> options, Clock clock)
{
    private static readonly User DummyUser = new() { FullName = "", Email = "" };
    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<User>().HashPassword(DummyUser, "not-a-password"));

    // Students sign up themselves; managers are created by the university.
    public async Task<int> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var fullName = request.FullName?.Trim() ?? "";
        var number = request.StudentNumber?.Trim() ?? "";
        var email = NormalizeEmail(request.Email);
        var department = request.Department?.Trim() ?? "";
        var domain = "@" + options.Value.EmailDomain;

        new FieldErrors()
            .Check(fullName.Length is > 0 and <= 100, "fullName", "Full name is required (max. 100 characters).")
            .Check(number.Length is > 0 and <= 20, "studentNumber", "Student number is required (max. 20 characters).")
            .Check(IsUniversityEmail(email, domain), "email", $"Use your university e-mail address ({domain}).")
            .Check(department.Length is > 0 and <= 100, "department", "Department is required (max. 100 characters).")
            .Check(IsStrong(request.Password), "password", "At least 8 characters with letters and digits.")
            .Check(request.PrivacyAccepted, "privacyAccepted", "You must accept the privacy notice.")
            .ThrowIfAny();

        var exists = await db.Users.AnyAsync(u => u.Email == email || u.StudentNumber == number, ct);
        if (exists) throw AccountExists();

        var user = new User
        {
            FullName = fullName,
            Email = email,
            StudentNumber = number,
            Department = department,
            Role = Role.Student,
            CreatedAt = clock.Now
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            throw AccountExists(); // a parallel sign-up won the race; the unique index caught it
        }
        return user.Id;
    }

    // Null when the e-mail or the password is wrong.
    public async Task<User?> FindByCredentialsAsync(string? email, string? password, CancellationToken ct)
    {
        var normalized = NormalizeEmail(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized, ct);
        if (string.IsNullOrEmpty(password)) return null;
        if (user is null)
        {
            // Same hashing work as a real check, so timing does not reveal which e-mails exist.
            hasher.VerifyHashedPassword(DummyUser, DummyHash.Value, password);
            return null;
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed) return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, password);
            await db.SaveChangesAsync(ct);
        }
        return user;
    }

    public Task<User?> FindAsync(int userId, CancellationToken ct) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

    private static DomainException AccountExists() =>
        new("Account exists", "An account with this e-mail address or student number already exists.");

    private static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";

    private static bool IsUniversityEmail(string email, string domain) =>
        email.Length > domain.Length && email.Length <= 254
        && email.EndsWith(domain, StringComparison.Ordinal)
        && MailAddress.TryCreate(email, out var parsed) && parsed.Address == email;

    private static bool IsStrong(string? password) =>
        password is { Length: >= 8 and <= 128 } && password.Any(char.IsLetter) && password.Any(char.IsDigit);
}
