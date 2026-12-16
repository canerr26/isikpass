using IsikPass.Api.Domain;

namespace IsikPass.Api.Features.Registrations;

public sealed record RegisterForEventRequest(PaymentMethod? PaymentMethod);

public sealed record RegistrationCreated(
    int RegistrationId, RegistrationStatus Status, string PaymentCode, DateTime PaymentDeadline);

// One row of "My tickets".
public sealed record RegistrationView(
    int RegistrationId, int EventId, string EventTitle, string ClubName, DateTime StartDateTime, string Location,
    decimal Price, RegistrationStatus Status, PaymentMethod? PaymentMethod, string PaymentCode, DateTime PaymentDeadline,
    int? TicketId, TicketStatus? TicketStatus, string? RejectionNote, bool CancelledWithPayment, DateTime CreatedAt)
{
    // Needs Event.Club, Payments and Ticket loaded.
    public static RegistrationView From(Registration r) => new(
        r.Id, r.EventId, r.Event.Title, r.Event.Club.Name, r.Event.StartsAt, r.Event.Location,
        r.Event.Price, r.Status, r.PaymentMethod, r.PaymentCode, r.PaymentDeadline,
        r.Ticket?.Id, r.Ticket?.Status, r.RejectionNote, r.CancelledWithPayment, r.CreatedAt);
}

public sealed record Participant(
    int RegistrationId, string FullName, string? StudentNumber, string Email, RegistrationStatus Status,
    string? TicketCode, TicketStatus? TicketStatus, DateTime? UsedAt);

public sealed record ParticipantList(int EventId, string Title, int Registered, int CheckedIn, IReadOnlyList<Participant> Participants);
