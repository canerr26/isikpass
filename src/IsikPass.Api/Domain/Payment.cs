namespace IsikPass.Api.Domain;

// State changes go through Registration, which checks the whole picture.
public sealed class Payment
{
    public int Id { get; set; }
    public int RegistrationId { get; set; }
    public Registration Registration { get; set; } = null!;
    public PaymentMethod Method { get; set; }
    public string? PayerName { get; set; }
    public string? ReferenceNo { get; set; }
    public DateOnly? PaymentDate { get; set; }
    public string? ReceiptFile { get; set; } // stored file name, never a path from the client
    public ReceiptCheck? ReceiptCheck { get; set; } // null when no receipt was sent
    public PaymentStatus Status { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public int? ReviewedById { get; set; }

    public static Payment BankTransfer(string payerName, string referenceNo, DateOnly paymentDate,
        string? receiptFile, ReceiptCheck? receiptCheck, DateTime now) => new()
    {
        Method = PaymentMethod.BankTransfer,
        PayerName = payerName,
        ReferenceNo = referenceNo,
        PaymentDate = paymentDate,
        ReceiptFile = receiptFile,
        ReceiptCheck = receiptCheck,
        Status = PaymentStatus.Submitted,
        SubmittedAt = now
    };

    internal static Payment Cash(int managerId, DateTime now) => new()
    {
        Method = PaymentMethod.Cash,
        Status = PaymentStatus.Approved,
        SubmittedAt = now,
        ReviewedAt = now,
        ReviewedById = managerId
    };

    internal void Approve(int managerId, DateTime now) => Review(PaymentStatus.Approved, null, managerId, now);

    internal void Reject(string note, int managerId, DateTime now) => Review(PaymentStatus.Rejected, note, managerId, now);

    private void Review(PaymentStatus status, string? note, int managerId, DateTime now)
    {
        Status = status;
        ReviewNote = note;
        ReviewedAt = now;
        ReviewedById = managerId;
    }
}
