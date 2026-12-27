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

    // Students sign up themselves; staff accounts are created by an administrator.
    public async Task<int> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var fullName = request.FullName?.Trim() ?? "";
        var number = request.StudentNumber?.Trim() ?? "";
        var email = AccountRules.NormalizeEmail(request.Email);
        var department = request.Department?.Trim() ?? "";
        var domain = options.Value.EmailDomain;

        new FieldErrors()
            .Check(fullName.Length is > 0 and <= 100, "fullName", "Full name is required (max. 100 characters).")
            .Check(number.Length is > 0 and <= 20, "studentNumber", "Student number is required (max. 20 characters).")
            .Check(AccountRules.IsUniversityEmail(email, domain), "email", $"Use your university e-mail address (@{domain}).")
            .Check(department.Length is > 0 and <= 100, "department", "Department is required (max. 100 characters).")
            .Check(AccountRules.IsStrongPassword(request.Password), "password", AccountRules.PasswordRule)
            .Check(request.PrivacyAccepted, "privacyAccepted", "You must accept the privacy notice.")
            .ThrowIfAny();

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
        await db.SaveNewAsync(user, ct);
        return user.Id;
    }

    // Null when the e-mail or the password is wrong.
    public async Task<User?> FindByCredentialsAsync(string? email, string? password, CancellationToken ct)
    {
        var normalized = AccountRules.NormalizeEmail(email);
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
}
