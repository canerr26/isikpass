using System.Net;
using System.Net.Http.Json;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Payments;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Tests.Api;

public class PaymentApiTests : ApiTest
{
    private static readonly byte[] Pdf = "%PDF-1.4 receipt"u8.ToArray();

    private async Task<(HttpClient Client, int RegistrationId)> RegisterForPaidEvent()
    {
        var client = await App.LoginAs(TestData.Student);
        var created = await (await client.PostAsJsonAsync($"/api/events/{World.PaidEvent}/registrations", new { }))
            .Json(HttpStatusCode.Created);
        return (client, created.Int("registrationId"));
    }

    private Task<HttpResponseMessage> Submit(HttpClient client, int registrationId, string paymentDate = "2026-05-01",
        byte[]? receipt = null, string payerName = "Ayşe Demir")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(payerName), "payerName" },
            { new StringContent("TR-REF-1"), "referenceNo" },
            { new StringContent(paymentDate), "paymentDate" }
        };
        if (receipt is not null) form.Add(new ByteArrayContent(receipt), "receipt", "receipt.pdf");
        return client.PostAsync($"/api/registrations/{registrationId}/payment", form);
    }

    private async Task<int> SubmittedPayment()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        return (await (await Submit(client, registrationId)).Json(HttpStatusCode.Created)).Int("paymentId");
    }

    private Task<int> ReservedSeats() =>
        App.Db(db => db.Events.Where(e => e.Id == World.PaidEvent).Select(e => e.ReservedSeats).SingleAsync());

    [Fact]
    public async Task Payment_page_shows_amount_code_and_instructions()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        var page = await (await client.GetAsync($"/api/registrations/{registrationId}/payment")).Json();

        Assert.Equal(150m, page.GetProperty("amount").GetDecimal());
        Assert.Equal("IBAN TR00", page.Str("paymentInstructions"));
        Assert.Equal("Computer Science Club", page.Str("clubName"));
        Assert.Equal("PendingPayment", page.Str("status"));
        Assert.True(page.IsNull("rejectionNote"));
    }

    [Fact]
    public async Task Another_students_registration_is_not_found()
    {
        var (_, registrationId) = await RegisterForPaidEvent();
        var other = await App.LoginAs(TestData.OtherStudent);
        await (await other.GetAsync($"/api/registrations/{registrationId}/payment")).Status(HttpStatusCode.NotFound);
        await (await Submit(other, registrationId)).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Payment_method_can_be_changed_while_pending()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        await (await client.PutAsJsonAsync($"/api/registrations/{registrationId}/payment-method", new { method = "Cash" }))
            .Status(HttpStatusCode.NoContent);
        Assert.Equal("Cash", (await (await client.GetAsync($"/api/registrations/{registrationId}/payment")).Json()).Str("paymentMethod"));

        var problem = await (await client.PutAsJsonAsync($"/api/registrations/{registrationId}/payment-method", new { }))
            .Json(HttpStatusCode.BadRequest);
        Assert.Equal(["method"], problem.FieldErrors());
    }

    [Fact]
    public async Task Bank_transfer_with_receipt_is_stored_for_review()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        await (await Submit(client, registrationId, receipt: Pdf)).Json(HttpStatusCode.Created);

        var page = await (await client.GetAsync($"/api/registrations/{registrationId}/payment")).Json();
        Assert.Equal("PaymentSubmitted", page.Str("status"));
        Assert.Equal("BankTransfer", page.Str("paymentMethod"));
        Assert.Single(Directory.GetFiles(App.ReceiptFolder, "*.pdf"));

        // Once submitted, the method is fixed and a second form is refused.
        await (await client.PutAsJsonAsync($"/api/registrations/{registrationId}/payment-method", new { method = "Cash" }))
            .Status(HttpStatusCode.Conflict);
        await (await Submit(client, registrationId)).Status(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("Aciklama: {0}", "CodeFound")]
    [InlineData("Aciklama: bilet parasi", "CodeNotFound")]
    public async Task Receipt_is_checked_for_the_payment_code(string description, string expected)
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        var code = (await (await client.GetAsync($"/api/registrations/{registrationId}/payment")).Json()).Str("paymentCode");
        var receipt = Payments.ReceiptReaderTests.PdfWith("Banka dekontu", string.Format(description, code));

        var created = await (await Submit(client, registrationId, receipt: receipt)).Json(HttpStatusCode.Created);
        Assert.Equal(expected, created.Str("receiptCheck"));
        Assert.Equal(expected, (await (await client.GetAsync($"/api/registrations/{registrationId}/payment")).Json()).Str("receiptCheck"));

        // The manager sees the same hint next to the receipt; approving stays a human decision.
        var manager = await App.LoginAs(TestData.Manager);
        var item = (await (await manager.GetAsync("/api/manage/payments?status=Submitted")).Json())[0];
        Assert.Equal(expected, item.Str("receiptCheck"));
        Assert.Equal("Submitted", item.Str("status"));
    }

    [Fact]
    public async Task Without_a_receipt_there_is_nothing_to_check()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        Assert.True((await (await Submit(client, registrationId)).Json(HttpStatusCode.Created)).IsNull("receiptCheck"));
    }

    [Fact]
    public async Task Invalid_form_lists_every_bad_field()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        var problem = await (await Submit(client, registrationId, paymentDate: "2026-05-02", receipt: "not a pdf"u8.ToArray(), payerName: " "))
            .Json(HttpStatusCode.BadRequest);

        Assert.Equal(["payerName", "paymentDate", "receipt"], problem.FieldErrors());
        Assert.False(Directory.Exists(App.ReceiptFolder) && Directory.EnumerateFiles(App.ReceiptFolder).Any());
    }

    [Fact]
    public async Task Oversized_receipt_is_refused()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        var big = new byte[ReceiptStore.MaxBytes + 1];
        Pdf.CopyTo(big, 0);
        var problem = await (await Submit(client, registrationId, receipt: big)).Json(HttpStatusCode.BadRequest);
        Assert.Equal(["receipt"], problem.FieldErrors());
    }

    [Fact]
    public async Task Expired_reservation_cannot_be_paid()
    {
        var (_, registrationId) = await RegisterForPaidEvent();
        App.Time.Advance(TimeSpan.FromHours(25));
        var client = await App.LoginAs(TestData.Student);

        var problem = await (await Submit(client, registrationId, paymentDate: "bad")).Json(HttpStatusCode.Conflict);
        Assert.Equal("Reservation expired", problem.Str("title"));
    }

    [Fact]
    public async Task Approval_confirms_and_issues_a_ticket()
    {
        var paymentId = await SubmittedPayment();
        var manager = await App.LoginAs(TestData.Manager);

        var list = await (await manager.GetAsync("/api/manage/payments?status=Submitted")).Json();
        Assert.Equal(paymentId, Assert.Single(list.EnumerateArray()).Int("paymentId"));

        await (await manager.PostAsync($"/api/manage/payments/{paymentId}/approve", null)).Status(HttpStatusCode.NoContent);
        await (await manager.PostAsync($"/api/manage/payments/{paymentId}/approve", null)).Status(HttpStatusCode.Conflict);

        var student = await App.LoginAs(TestData.Student);
        var mine = (await (await student.GetAsync("/api/registrations/mine")).Json())[0];
        Assert.Equal("Confirmed", mine.Str("status"));
        Assert.Equal("Active", mine.Str("ticketStatus"));
    }

    [Fact]
    public async Task Rejection_lets_the_student_try_again()
    {
        var paymentId = await SubmittedPayment();
        var manager = await App.LoginAs(TestData.Manager);

        var problem = await (await manager.PostAsJsonAsync($"/api/manage/payments/{paymentId}/reject", new { note = "" }))
            .Json(HttpStatusCode.BadRequest);
        Assert.Equal(["note"], problem.FieldErrors());
        await (await manager.PostAsJsonAsync($"/api/manage/payments/{paymentId}/reject", new { note = "Wrong reference code" }))
            .Status(HttpStatusCode.NoContent);

        var student = await App.LoginAs(TestData.Student);
        var mine = (await (await student.GetAsync("/api/registrations/mine")).Json())[0];
        Assert.Equal("PendingPayment", mine.Str("status"));
        Assert.Equal("Wrong reference code", mine.Str("rejectionNote"));
        await (await Submit(student, mine.Int("registrationId"))).Status(HttpStatusCode.Created);
        Assert.Equal(1, await ReservedSeats());
    }

    [Fact]
    public async Task Rejection_after_the_deadline_frees_the_seat()
    {
        var paymentId = await SubmittedPayment();
        App.Time.Advance(TimeSpan.FromHours(25));
        var manager = await App.LoginAs(TestData.Manager);

        await (await manager.PostAsJsonAsync($"/api/manage/payments/{paymentId}/reject", new { note = "No money arrived" }))
            .Status(HttpStatusCode.NoContent);

        Assert.Equal(0, await ReservedSeats());
        var status = await App.Db(db => db.Registrations.Select(r => r.Status).SingleAsync());
        Assert.Equal(RegistrationStatus.Expired, status);
    }

    [Fact]
    public async Task Cash_is_confirmed_on_the_spot()
    {
        var (_, registrationId) = await RegisterForPaidEvent();
        var manager = await App.LoginAs(TestData.Manager);

        await (await manager.PostAsync($"/api/manage/registrations/{registrationId}/cash", null)).Status(HttpStatusCode.NoContent);
        await (await manager.PostAsync($"/api/manage/registrations/{registrationId}/cash", null)).Status(HttpStatusCode.Conflict);

        var payment = (await (await manager.GetAsync("/api/manage/payments")).Json())[0];
        Assert.Equal("Cash", payment.Str("method"));
        Assert.Equal("Approved", payment.Str("status"));
    }

    [Fact]
    public async Task Other_clubs_cannot_see_or_review_payments()
    {
        var paymentId = await SubmittedPayment();
        var other = await App.LoginAs(TestData.RoboticsManager);

        Assert.Empty((await (await other.GetAsync("/api/manage/payments")).Json()).EnumerateArray());
        await (await other.PostAsync($"/api/manage/payments/{paymentId}/approve", null)).Status(HttpStatusCode.NotFound);
        await (await other.GetAsync($"/api/manage/payments/{paymentId}/receipt")).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Manager_can_download_the_receipt()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        var paymentId = (await (await Submit(client, registrationId, receipt: Pdf)).Json(HttpStatusCode.Created)).Int("paymentId");
        var manager = await App.LoginAs(TestData.Manager);

        var res = await manager.GetAsync($"/api/manage/payments/{paymentId}/receipt");
        await res.Status(HttpStatusCode.OK);
        Assert.Equal("application/pdf", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Pdf, await res.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Students_cannot_use_manager_endpoints()
    {
        var student = await App.LoginAs(TestData.Student);
        await (await student.GetAsync("/api/manage/payments")).Status(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Payment_of_a_cancelled_registration_leaves_the_review_list()
    {
        var (client, registrationId) = await RegisterForPaidEvent();
        await (await Submit(client, registrationId)).Status(HttpStatusCode.Created);
        await (await client.DeleteAsync($"/api/registrations/{registrationId}")).Status(HttpStatusCode.NoContent);

        var manager = await App.LoginAs(TestData.Manager);
        var toReview = await (await manager.GetAsync("/api/manage/payments?status=Submitted")).Json();
        Assert.Equal(0, toReview.GetArrayLength());

        var all = await (await manager.GetAsync("/api/manage/payments")).Json();
        Assert.Equal("Cancelled", Assert.Single(all.EnumerateArray()).Str("registrationStatus"));
    }
}
