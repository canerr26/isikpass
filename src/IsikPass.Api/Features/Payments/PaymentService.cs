using System.Globalization;
using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Payments;

// The student's side of paying for a registration.
public sealed class PaymentService(AppDb db, Clock clock, ReceiptStore receipts, ReceiptReader reader)
{
    public async Task<PaymentPage> GetPageAsync(int userId, int registrationId, CancellationToken ct)
    {
        var registration = await db.Registrations.AsNoTracking()
            .Include(r => r.Event).ThenInclude(e => e.Club)
            .Include(r => r.Payments)
            .FirstOrDefaultAsync(r => r.Id == registrationId && r.UserId == userId, ct)
            ?? throw NotFound();
        return PaymentPage.From(registration);
    }

    public async Task ChooseMethodAsync(int userId, int registrationId, PaymentMethod? method, CancellationToken ct)
    {
        new FieldErrors().Check(method is not null, "method", "Choose a payment method.").ThrowIfAny();
        var registration = await FindOwnAsync(userId, registrationId, ct);
        registration.ChoosePaymentMethod(method!.Value);
        await db.SaveChangesAsync(ct);
    }

    // State is checked before the form, so an expired reservation reports 409 rather than field errors.
    public async Task<PaymentCreated> SubmitAsync(int userId, int registrationId, PaymentForm form, CancellationToken ct)
    {
        var now = clock.Now;
        var registration = await FindOwnAsync(userId, registrationId, ct);
        registration.EnsureAwaitingPayment(now);
        var paymentDate = await ValidateAsync(form, ct);

        var receipt = form.Receipt is null ? null : await receipts.SaveAsync(form.Receipt, ct);
        try
        {
            var check = receipt is null ? (ReceiptCheck?)null : await reader.CheckAsync(receipts.PathOf(receipt), registration.PaymentCode, ct);
            var payment = Payment.BankTransfer(form.PayerName!.Trim(), form.ReferenceNo!.Trim(), paymentDate, receipt, check, now);
            registration.SubmitPayment(payment, now);
            await db.SaveChangesAsync(ct);
            return new(payment.Id, check);
        }
        catch when (receipt is not null)
        {
            receipts.Delete(receipt); // no orphan files when the save fails
            throw;
        }
    }

    private async Task<DateOnly> ValidateAsync(PaymentForm form, CancellationToken ct)
    {
        var hasDate = DateOnly.TryParseExact(form.PaymentDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
        new FieldErrors()
            .Check(!string.IsNullOrWhiteSpace(form.PayerName), "payerName", "Payer name is required.")
            .Check(form.PayerName is not { Length: > 100 }, "payerName", "Payer name is too long.")
            .Check(!string.IsNullOrWhiteSpace(form.ReferenceNo), "referenceNo", "Reference number is required.")
            .Check(form.ReferenceNo is not { Length: > 50 }, "referenceNo", "Reference number is too long.")
            .Check(hasDate, "paymentDate", "Payment date is required (yyyy-mm-dd).")
            .Check(!hasDate || date <= clock.Today, "paymentDate", "The payment date cannot be in the future.")
            .Check(form.Receipt is null || await ReceiptStore.IsAcceptedAsync(form.Receipt, ct), "receipt",
                "The receipt must be a PDF, JPG or PNG file of at most 5 MB.")
            .ThrowIfAny();
        return date;
    }

    private async Task<Registration> FindOwnAsync(int userId, int registrationId, CancellationToken ct) =>
        await db.Registrations.Include(r => r.Payments)
            .FirstOrDefaultAsync(r => r.Id == registrationId && r.UserId == userId, ct)
        ?? throw NotFound();

    private static NotFoundException NotFound() => new("Registration not found.");
}
