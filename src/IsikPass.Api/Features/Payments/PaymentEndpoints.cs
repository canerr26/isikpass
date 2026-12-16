using System.Security.Claims;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace IsikPass.Api.Features.Payments;

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this RouteGroupBuilder api)
    {
        var student = api.MapGroup("/registrations/{id:int}").RequireAuthorization(Policies.Student);
        student.MapGet("/payment", (int id, PaymentService s, ClaimsPrincipal user, CancellationToken ct) =>
            s.GetPageAsync(user.UserId(), id, ct));
        student.MapPut("/payment-method", async (int id, ChoosePaymentMethodRequest request, PaymentService s, ClaimsPrincipal user, CancellationToken ct) =>
        {
            await s.ChooseMethodAsync(user.UserId(), id, request.Method, ct);
            return TypedResults.NoContent();
        });
        // The CSRF header check covers forms too, so the antiforgery token is not needed.
        student.MapPost("/payment", SubmitPayment).DisableAntiforgery();

        var manage = api.MapGroup("/manage").RequireAuthorization(Policies.EventManager);
        manage.MapGet("/payments", (PaymentStatus? status, PaymentReview r, ClaimsPrincipal user, CancellationToken ct) =>
            r.ListAsync(user.ClubId(), status, ct));
        manage.MapPost("/payments/{id:int}/approve", async (int id, PaymentReview r, ClaimsPrincipal user, CancellationToken ct) =>
        {
            await r.ApproveAsync(user.ClubId(), user.UserId(), id, ct);
            return TypedResults.NoContent();
        });
        manage.MapPost("/payments/{id:int}/reject", async (int id, RejectPaymentRequest request, PaymentReview r, ClaimsPrincipal user, CancellationToken ct) =>
        {
            await r.RejectAsync(user.ClubId(), user.UserId(), id, request.Note, ct);
            return TypedResults.NoContent();
        });
        manage.MapPost("/registrations/{id:int}/cash", async (int id, PaymentReview r, ClaimsPrincipal user, CancellationToken ct) =>
        {
            await r.RecordCashAsync(user.ClubId(), user.UserId(), id, ct);
            return TypedResults.NoContent();
        });
        manage.MapGet("/payments/{id:int}/receipt", async (int id, PaymentReview r, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var (content, contentType) = await r.OpenReceiptAsync(user.ClubId(), id, ct);
            return TypedResults.Stream(content, contentType);
        });
    }

    private static async Task<Created<PaymentCreated>> SubmitPayment(
        int id, [FromForm] PaymentForm form, PaymentService s, ClaimsPrincipal user, CancellationToken ct)
    {
        var created = await s.SubmitAsync(user.UserId(), id, form, ct);
        return TypedResults.Created((string?)null, created);
    }
}
