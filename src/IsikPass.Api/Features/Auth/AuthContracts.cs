using IsikPass.Api.Domain;

namespace IsikPass.Api.Features.Auth;

public sealed record RegisterRequest(
    string? FullName, string? StudentNumber, string? Email, string? Department, string? Password, bool PrivacyAccepted);

public sealed record RegisterResponse(int UserId);

public sealed record LoginRequest(string? Email, string? Password);

public sealed record LoginResponse(Role Role, string StartPage);

public sealed record MeResponse(int UserId, string FullName, string Email, Role Role, int? ClubId);
