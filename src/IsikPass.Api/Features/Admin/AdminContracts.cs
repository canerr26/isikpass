using IsikPass.Api.Domain;

namespace IsikPass.Api.Features.Admin;

// Counts for the administrator's overview.
public sealed record AdminStats(
    int Students, int Managers, int Clubs, int UpcomingEvents, int DraftEvents,
    int ActiveRegistrations, int PaymentsToReview, int TicketsUsed, int Reviews);

public sealed record UserFilter(string? Q, Role? Role, int? Page);

public sealed record AdminUser(
    int UserId, string FullName, string Email, string? StudentNumber, string? Department,
    Role Role, int? ClubId, string? ClubName, DateTime CreatedAt);

// Staff accounts: event managers (with their club) and administrators. Students sign up themselves.
public sealed record NewStaffRequest(string? FullName, string? Email, string? Password, Role? Role, int? ClubId);

public sealed record UserCreated(int UserId);

public sealed record ChangeRoleRequest(Role? Role, int? ClubId);

public sealed record AdminClub(int ClubId, string Name, string Description, int Managers, int Events);

public sealed record ClubInput(string? Name, string? Description);

public sealed record ClubCreated(int ClubId);
