using IsikPass.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Web;

public sealed class NotFoundException(string detail) : Exception(detail);

public sealed class ValidationException(IDictionary<string, string[]> errors) : Exception("Validation failed")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}

// Turns known exceptions into ProblemDetails; anything else stays a 500.
public sealed class ProblemExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        ProblemDetails? problem = exception switch
        {
            ValidationException e => new HttpValidationProblemDetails(e.Errors)
            {
                Status = 400, Title = "Validation failed", Detail = "Please correct the marked fields."
            },
            NotFoundException e => new() { Status = 404, Title = "Not found", Detail = e.Message },
            DomainException e => new() { Status = 409, Title = e.Title, Detail = e.Message },
            DbUpdateConcurrencyException => new()
            {
                Status = 409, Title = "Changed meanwhile", Detail = "This item was changed by someone else. Reload and try again."
            },
            _ => null
        };
        if (problem is null) return false;

        http.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new() { HttpContext = http, ProblemDetails = problem });
    }
}
