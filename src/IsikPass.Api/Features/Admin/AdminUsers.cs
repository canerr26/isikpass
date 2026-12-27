using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Auth;
using IsikPass.Api.Features.Events;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IsikPass.Api.Features.Admin;

// Accounts and roles. A changed role or club ends that user's session (see Identity.ValidateAsync).
public sealed class AdminUsers(AppDb db, Clock clock, IPasswordHasher<User> hasher, IOptions<AppOptions> options)
{
    public const int PageSize = 50;

    public async Task<Paged<AdminUser>> ListAsync(UserFilter filter, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var pattern = Queries.ContainsPattern(filter.Q);
            query = query.Where(u => EF.Functions.Like(u.FullName, pattern, "\\") || EF.Functions.Like(u.Email, pattern, "\\")
                || EF.Functions.Like(u.StudentNumber!, pattern, "\\"));
        }
        if (filter.Role is Role role) query = query.Where(u => u.Role == role);

        var page = Math.Max(filter.Page ?? 1, 1);
        var total = await query.CountAsync(ct);
        var users = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(u => new AdminUser(u.Id, u.FullName, u.Email, u.StudentNumber, u.Department,
                u.Role, u.ClubId, u.Club != null ? u.Club.Name : null, u.CreatedAt))
            .ToListAsync(ct);
        return new(users, page, PageSize, total);
    }

    public async Task<int> CreateStaffAsync(NewStaffRequest request, CancellationToken ct)
    {
        var fullName = request.FullName?.Trim() ?? "";
        var email = AccountRules.NormalizeEmail(request.Email);
        var domain = options.Value.EmailDomain;
        new FieldErrors()
            .Check(fullName.Length is > 0 and <= 100, "fullName", "Full name is required (max. 100 characters).")
            .Check(AccountRules.IsUniversityEmail(email, domain), "email", $"Use a university e-mail address (@{domain}).")
            .Check(AccountRules.IsStrongPassword(request.Password), "password", AccountRules.PasswordRule)
            .Check(request.Role is Role.EventManager or Role.Administrator, "role", "Choose Event manager or Administrator.")
            .ThrowIfAny();
        var clubId = await CheckClubAsync(request.Role!.Value, request.ClubId, ct);

        var user = new User { FullName = fullName, Email = email, Role = request.Role.Value, ClubId = clubId, CreatedAt = clock.Now };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        await db.SaveNewAsync(user, ct);
        return user.Id;
    }

    // Admins cannot change their own role, so the system always keeps at least the one who is signed in.
    public async Task ChangeRoleAsync(int adminId, int userId, ChangeRoleRequest request, CancellationToken ct)
    {
        new FieldErrors().Check(request.Role is not null, "role", "Choose a role.").ThrowIfAny();
        DomainException.ThrowIfNot(userId != adminId, "Not possible", "You cannot change your own role.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException("User not found.");

        user.ClubId = await CheckClubAsync(request.Role!.Value, request.ClubId, ct);
        user.Role = request.Role.Value;
        await db.SaveChangesAsync(ct);
    }

    // Managers need an existing club; nobody else belongs to one.
    private async Task<int?> CheckClubAsync(Role role, int? clubId, CancellationToken ct)
    {
        if (role != Role.EventManager) return null;
        var exists = clubId is int id && await db.Clubs.AnyAsync(c => c.Id == id, ct);
        new FieldErrors().Check(exists, "clubId", "Event managers need a club.").ThrowIfAny();
        return clubId;
    }
}
