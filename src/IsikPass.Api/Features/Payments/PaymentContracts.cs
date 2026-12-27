using IsikPass.Api.Domain;

namespace IsikPass.Api.Features.Payments;

// What the student's payment page shows.
public sealed record PaymentPage(
    int RegistrationId, int EventId, string EventTitle, string ClubName, decimal Amount, string PaymentInstructions,
    string PaymentCode, DateTime PaymentDeadline, PaymentMethod? PaymentMethod, RegistrationStatus Status, string? RejectionNote,
    ReceiptCheck? ReceiptCheck)
{
    // Needs Event.Club and Payments loaded.
    public static PaymentPage From(Registration r) => new(
        r.Id, r.EventId, r.Event.Title, r.Event.Club.Name, r.Event.Price, r.Event.PaymentInstructions,
        r.PaymentCode, r.PaymentDeadline, r.PaymentMethod, r.Status, r.RejectionNote, r.LastPayment?.ReceiptCheck);
}

public sealed record ChoosePaymentMethodRequest(PaymentMethod? Method);

// Multipart form fields; kept as text so bad input becomes a field error, not a binding failure.
public sealed class PaymentForm
{
    public string? PayerName { get; set; }
    public string? ReferenceNo { get; set; }
    public string? PaymentDate { get; set; }
    public IFormFile? Receipt { get; set; }
}

public sealed record PaymentCreated(int PaymentId, ReceiptCheck? ReceiptCheck);

// One row of the manager's review list.
public sealed record PaymentReviewItem(
    int PaymentId, int RegistrationId, int EventId, string EventTitle, string StudentName, string? StudentNumber,
    string PaymentCode, decimal Amount, PaymentMethod Method, string? PayerName, string? ReferenceNo, DateOnly? PaymentDate,
    bool HasReceipt, ReceiptCheck? ReceiptCheck, PaymentStatus Status, string? ReviewNote, DateTime SubmittedAt,
    RegistrationStatus RegistrationStatus);

public sealed record RejectPaymentRequest(string? Note);
