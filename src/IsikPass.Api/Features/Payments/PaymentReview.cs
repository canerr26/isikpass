using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Tickets;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Payments;

// The club manager's side: review transfers and record cash. Other clubs' data reads as 404.
public sealed class PaymentReview(AppDb db, Clock clock, TicketIssuer tickets, ReceiptStore receipts)
{
    // "Submitted" means still reviewable: a transfer whose registration was cancelled meanwhile is left out of that list.
    public Task<List<PaymentReviewItem>> ListAsync(int clubId, PaymentStatus? status, CancellationToken ct) =>
        db.Payments.AsNoTracking()
            .Where(p => p.Registration.Event.ClubId == clubId && (status == null || p.Status == status))
            .Where(p => status != PaymentStatus.Submitted || p.Registration.Status == RegistrationStatus.PaymentSubmitted)
            .OrderByDescending(p => p.SubmittedAt).ThenByDescending(p => p.Id)
            .Select(p => new PaymentReviewItem(p.Id, p.RegistrationId, p.Registration.EventId, p.Registration.Event.Title,
                p.Registration.User.FullName, p.Registration.User.StudentNumber, p.Registration.PaymentCode,
                p.Registration.Event.Price, p.Method, p.PayerName, p.ReferenceNo, p.PaymentDate,
                p.ReceiptFile != null, p.ReceiptCheck, p.Status, p.ReviewNote, p.SubmittedAt, p.Registration.Status))
            .ToListAsync(ct);

    // Approval confirms the seat and issues the ticket (FR14).
    public async Task ApproveAsync(int clubId, int managerId, int paymentId, CancellationToken ct)
    {
        var payment = await FindPaymentAsync(clubId, paymentId, ct);
        payment.Registration.ApprovePayment(payment, managerId, clock.Now);
        await tickets.IssueAsync(payment.Registration, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task RejectAsync(int clubId, int managerId, int paymentId, string? note, CancellationToken ct)
    {
        new FieldErrors()
            .Check(!string.IsNullOrWhiteSpace(note), "note", "Tell the student why the payment was rejected.")
            .Check(note is not { Length: > 500 }, "note", "The note is too long.")
            .ThrowIfAny();
        var payment = await FindPaymentAsync(clubId, paymentId, ct);
        var registration = payment.Registration;
        var seatFreed = registration.RejectPayment(payment, note!.Trim(), managerId, clock.Now);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        if (seatFreed) await db.ReleaseSeatAsync(registration.EventId, ct);
        await tx.CommitAsync(ct);
    }

    // Cash is paid at the club desk and confirmed on the spot.
    public async Task RecordCashAsync(int clubId, int managerId, int registrationId, CancellationToken ct)
    {
        var registration = await db.Registrations.Include(r => r.Payments).Include(r => r.Ticket)
            .FirstOrDefaultAsync(r => r.Id == registrationId && r.Event.ClubId == clubId, ct)
            ?? throw new NotFoundException("Registration not found.");
        registration.RecordCash(managerId, clock.Now);
        await tickets.IssueAsync(registration, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(Stream Content, string ContentType)> OpenReceiptAsync(int clubId, int paymentId, CancellationToken ct)
    {
        var file = await db.Payments.AsNoTracking()
            .Where(p => p.Id == paymentId && p.Registration.Event.ClubId == clubId)
            .Select(p => p.ReceiptFile)
            .FirstOrDefaultAsync(ct);
        return (file is null ? null : receipts.Open(file)) ?? throw new NotFoundException("Receipt not found.");
    }

    private async Task<Payment> FindPaymentAsync(int clubId, int paymentId, CancellationToken ct) =>
        await db.Payments
            .Include(p => p.Registration).ThenInclude(r => r.Payments)
            .Include(p => p.Registration).ThenInclude(r => r.Ticket)
            .FirstOrDefaultAsync(p => p.Id == paymentId && p.Registration.Event.ClubId == clubId, ct)
        ?? throw new NotFoundException("Payment not found.");
}
