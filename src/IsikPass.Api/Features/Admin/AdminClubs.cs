using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Admin;

public sealed class AdminClubs(AppDb db)
{
    public Task<List<AdminClub>> ListAsync(CancellationToken ct) =>
        db.Clubs.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new AdminClub(c.Id, c.Name, c.Description,
                db.Users.Count(u => u.ClubId == c.Id && u.Role == Role.EventManager),
                db.Events.Count(e => e.ClubId == c.Id)))
            .ToListAsync(ct);

    public async Task<int> CreateAsync(ClubInput input, CancellationToken ct)
    {
        var club = new Club { Name = "" };
        Apply(input, club);
        db.Clubs.Add(club);
        await SaveAsync(ct);
        return club.Id;
    }

    public async Task UpdateAsync(int clubId, ClubInput input, CancellationToken ct)
    {
        var club = await db.Clubs.FirstOrDefaultAsync(c => c.Id == clubId, ct) ?? throw new NotFoundException("Club not found.");
        Apply(input, club);
        await SaveAsync(ct);
    }

    private static void Apply(ClubInput input, Club club)
    {
        var name = input.Name?.Trim() ?? "";
        var description = input.Description?.Trim() ?? "";
        new FieldErrors()
            .Check(name.Length is > 0 and <= 100, "name", "Club name is required (max. 100 characters).")
            .Check(description.Length <= 1000, "description", "Description is too long (max. 1000 characters).")
            .ThrowIfAny();
        club.Name = name;
        club.Description = description;
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            throw new DomainException("Club exists", "A club with this name already exists.");
        }
    }
}
