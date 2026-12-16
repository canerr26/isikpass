using System.Text.Json.Serialization;
using IsikPass.Api.Domain;

namespace IsikPass.Api.Features.Tickets;

public sealed record TicketHolder(string FullName, string? StudentNumber);

public sealed record TicketEvent(int EventId, string Title, string ClubName, DateTime StartDateTime, string Location);

// The token is never sent as text; it only travels inside the QR image.
public sealed record TicketView(
    int TicketId, TicketHolder Holder, TicketEvent Event, string TicketCode, TicketStatus Status, DateTime? UsedAt, DateTime IssuedAt);

public sealed record ValidateRequest(string? TokenOrCode);

// Optional fields are left out of the JSON when empty.
public sealed record ValidationResult(
    ScanResult Result,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StudentNumber = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? FirstUsedAt = null);
