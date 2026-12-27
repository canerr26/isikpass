using IsikPass.Api.Domain;
using static IsikPass.Api.Tests.Domain.EventTests;

namespace IsikPass.Api.Tests.Domain;

public class RegistrationTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);
    private const int ManagerId = 99;

    private static Registration Paid()
    {
        var ev = NewEvent(price: 100);
        var reg = Registration.Create(ev, userId: 1, method: null, Now);
        reg.Event = ev;
        return reg;
    }

    private static Payment Transfer() => Payment.BankTransfer("Ayşe", "REF1", new DateOnly(2026, 5, 1), null, null, Now);

    [Fact]
    public void Free_event_registration_is_confirmed_at_once()
    {
        var reg = Registration.Create(NewEvent(price: 0), 1, PaymentMethod.Cash, Now);
        Assert.Equal(RegistrationStatus.Confirmed, reg.Status);
        Assert.Null(reg.PaymentMethod);
    }

    [Fact]
    public void Paid_event_registration_waits_for_payment()
    {
        var reg = Paid();
        Assert.Equal(RegistrationStatus.PendingPayment, reg.Status);
        Assert.Equal(Now.AddHours(24), reg.PaymentDeadline);
    }

    [Fact]
    public void Payment_code_uses_year_and_id()
    {
        var reg = Paid();
        reg.Id = 5;
        reg.AssignPaymentCode();
        Assert.Equal("IP-2026-00005", reg.PaymentCode);
    }

    [Fact]
    public void Submitting_payment_moves_to_review()
    {
        var reg = Paid();
        reg.SubmitPayment(Transfer(), Now);
        Assert.Equal(RegistrationStatus.PaymentSubmitted, reg.Status);
        Assert.Equal(PaymentMethod.BankTransfer, reg.PaymentMethod);
    }

    [Fact]
    public void Payment_after_deadline_is_refused_as_expired()
    {
        var reg = Paid();
        var ex = Assert.Throws<DomainException>(() => reg.SubmitPayment(Transfer(), reg.PaymentDeadline));
        Assert.Equal("Reservation expired", ex.Title);
    }

    [Fact]
    public void Payment_cannot_be_submitted_twice()
    {
        var reg = Paid();
        reg.SubmitPayment(Transfer(), Now);
        Assert.Throws<DomainException>(() => reg.SubmitPayment(Transfer(), Now));
    }

    [Fact]
    public void Approving_confirms_registration()
    {
        var reg = Paid();
        var payment = Transfer();
        reg.SubmitPayment(payment, Now);
        reg.ApprovePayment(payment, ManagerId, Now);
        Assert.Equal(RegistrationStatus.Confirmed, reg.Status);
        Assert.Equal(PaymentStatus.Approved, payment.Status);
        Assert.Equal(ManagerId, payment.ReviewedById);
    }

    [Fact]
    public void Rejecting_before_deadline_lets_student_retry()
    {
        var reg = Paid();
        var payment = Transfer();
        reg.SubmitPayment(payment, Now);
        var seatFreed = reg.RejectPayment(payment, "Wrong code", ManagerId, Now);
        Assert.False(seatFreed);
        Assert.Equal(RegistrationStatus.PendingPayment, reg.Status);
        Assert.Equal("Wrong code", reg.RejectionNote);
    }

    [Fact]
    public void Rejecting_after_deadline_expires_and_frees_seat()
    {
        var reg = Paid();
        var payment = Transfer();
        reg.SubmitPayment(payment, Now);
        Assert.True(reg.RejectPayment(payment, "Late", ManagerId, reg.PaymentDeadline));
        Assert.Equal(RegistrationStatus.Expired, reg.Status);
    }

    [Fact]
    public void Payment_not_under_review_cannot_be_approved()
    {
        var reg = Paid();
        Assert.Throws<DomainException>(() => reg.ApprovePayment(Transfer(), ManagerId, Now));
    }

    [Fact]
    public void Cash_confirms_at_once()
    {
        var reg = Paid();
        reg.RecordCash(ManagerId, Now);
        Assert.Equal(RegistrationStatus.Confirmed, reg.Status);
        Assert.Equal(PaymentMethod.Cash, reg.PaymentMethod);
        Assert.Equal(PaymentStatus.Approved, reg.LastPayment!.Status);
    }

    [Fact]
    public void Payment_method_is_fixed_after_submission()
    {
        var reg = Paid();
        reg.ChoosePaymentMethod(PaymentMethod.Cash);
        Assert.Equal(PaymentMethod.Cash, reg.PaymentMethod);
        reg.SubmitPayment(Transfer(), Now);
        Assert.Throws<DomainException>(() => reg.ChoosePaymentMethod(PaymentMethod.Cash));
    }

    [Fact]
    public void Cancelling_voids_ticket_and_flags_payment()
    {
        var reg = Paid();
        reg.RecordCash(ManagerId, Now);
        reg.Ticket = new Ticket { Token = "t", Code = "c" };
        reg.Cancel(Now);
        Assert.Equal(RegistrationStatus.Cancelled, reg.Status);
        Assert.Equal(TicketStatus.Void, reg.Ticket.Status);
        Assert.True(reg.CancelledWithPayment);
    }

    [Fact]
    public void Cannot_cancel_after_event_started()
    {
        var reg = Paid();
        Assert.Throws<DomainException>(() => reg.Cancel(reg.Event.StartsAt));
    }

    [Fact]
    public void Cannot_cancel_twice()
    {
        var reg = Paid();
        reg.Cancel(Now);
        Assert.Throws<DomainException>(() => reg.Cancel(Now));
        Assert.False(reg.CancelledWithPayment);
    }
}
