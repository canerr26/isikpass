namespace IsikPass.Api.Web;

// State-changing API calls must carry a custom header that other sites cannot set (SDD 3.5.3).
public static class CsrfGuard
{
    public const string Header = "X-Requested-With";
    public const string Value = "IsikPass";

    public static IApplicationBuilder UseCsrfGuard(this IApplicationBuilder app) => app.Use(async (http, next) =>
    {
        var request = http.Request;
        var unsafeMethod = !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method));
        if (unsafeMethod && request.Path.StartsWithSegments("/api") && request.Headers[Header] != Value)
        {
            await Results.Problem(statusCode: 403, title: "Forbidden", detail: $"The {Header} header is missing.")
                .ExecuteAsync(http);
            return;
        }
        await next(http);
    });
}
