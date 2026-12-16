namespace IsikPass.Api.Domain;

// Aggregate root for a student's seat: owns its payments and ticket state changes.
public sealed class Registration
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public string PaymentCode { get; set; } = "";
    public PaymentMethod? PaymentMethod { get; set; }
    public DateTime PaymentDeadline { get; set; }
    public RegistrationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Payment> Payments { get; } = [];
    public Ticket? Ticket { get; set; }

    public bool IsActive => Status is RegistrationStatus.PendingPayment
        or RegistrationStatus.PaymentSubmitted or RegistrationStatus.Confirmed;

    public Payment? LastPayment => Payments.OrderBy(p => p.SubmittedAt).ThenBy(p => p.Id).LastOrDefault();

    public string? RejectionNote => LastPayment is { Status: PaymentStatus.Rejected } p ? p.ReviewNote : null;

    // Cancelled after money was sent: the club may owe a refund.
    public bool CancelledWithPayment =>
        Status == RegistrationStatus.Cancelled && LastPayment is { Status: not PaymentStatus.Rejected };

    // Free events are confirmed at once; paid ones wait for payment.
    public static Registration Create(Event ev, int userId, PaymentMethod? method, DateTime now) => new()
    {
        EventId = ev.Id,
        UserId = userId,
        PaymentMethod = ev.IsFree ? null : method,
        PaymentDeadline = ev.PaymentDeadlineFor(now),
        Status = ev.IsFree ? RegistrationStatus.Confirmed : RegistrationStatus.PendingPayment,
        CreatedAt = now
    };

    // Needs the database id, so it is called after the first save.
    public void AssignPaymentCode() => PaymentCode = $"IP-{CreatedAt.Year}-{Id:D5}";

    public void ChoosePaymentMethod(PaymentMethod method)
    {
        DomainException.ThrowIfNot(Status == RegistrationStatus.PendingPayment,
            "Not possible", "The payment method can no longer be changed.");
        PaymentMethod = method;
    }

    public void EnsureAwaitingPayment(DateTime now)
    {
        var expired = Status == RegistrationStatus.Expired
            || (Status == RegistrationStatus.PendingPayment && now >= PaymentDeadline);
        DomainException.ThrowIfNot(!expired, "Reservation expired",
            "The payment deadline has passed. You can register again if seats are left.");
        DomainException.ThrowIfNot(Status == RegistrationStatus.PendingPayment,
            "Not possible", "Payment information cannot be submitted for this registration.");
    }

    public void SubmitPayment(Payment payment, DateTime now)
    {
        EnsureAwaitingPayment(now);
        Payments.Add(payment);
        PaymentMethod = Domain.PaymentMethod.BankTransfer;
        Status = RegistrationStatus.PaymentSubmitted;
    }

    // Cash is counted by the club, so it is approved on the spot.
    public void RecordCash(int managerId, DateTime now)
    {
        EnsureAwaitingPayment(now);
        Payments.Add(Payment.Cash(managerId, now));
        PaymentMethod = Domain.PaymentMethod.Cash;
        Status = RegistrationStatus.Confirmed;
    }

    public void ApprovePayment(Payment payment, int managerId, DateTime now)
    {
        EnsurePaymentUnderReview(payment);
        payment.Approve(managerId, now);
        Status = RegistrationStatus.Confirmed;
    }

    // The student may retry until the deadline. Returns true when the seat is freed.
    public bool RejectPayment(Payment payment, string note, int managerId, DateTime now)
    {
        EnsurePaymentUnderReview(payment);
        payment.Reject(note, managerId, now);
        var overdue = now >= PaymentDeadline;
        Status = overdue ? RegistrationStatus.Expired : RegistrationStatus.PendingPayment;
        return overdue;
    }

    // Needs Event and Ticket loaded. The caller frees the seat.
    public void Cancel(DateTime now)
    {
        DomainException.ThrowIfNot(IsActive && now < Event.StartsAt,
            "Cannot cancel", "This registration can no longer be cancelled.");
        CancelWithEvent();
    }

    // Also used when the club cancels the whole event. Needs Ticket loaded.
    public void CancelWithEvent()
    {
        Status = RegistrationStatus.Cancelled;
        Ticket?.Void();
    }

    private void EnsurePaymentUnderReview(Payment payment)
    {
        DomainException.ThrowIfNot(Status == RegistrationStatus.PaymentSubmitted && payment.Status == PaymentStatus.Submitted,
            "Not possible", "This payment is not waiting for review.");
    }
}
