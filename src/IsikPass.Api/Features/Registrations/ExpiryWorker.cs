using IsikPass.Api.Hosting;
using Microsoft.Extensions.Options;

namespace IsikPass.Api.Features.Registrations;

// Runs ReservationExpiry on a timer. An interval of zero turns it off.
public sealed class ExpiryWorker(IServiceScopeFactory scopes, TimeProvider time, IOptions<AppOptions> options,
    ILogger<ExpiryWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.ExpiryInterval;
        if (interval <= TimeSpan.Zero) return;

        using var timer = new PeriodicTimer(interval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var expired = await scope.ServiceProvider.GetRequiredService<ReservationExpiry>().RunAsync(stoppingToken);
                if (expired > 0) log.LogInformation("Expired {Count} unpaid reservations", expired);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Reservation expiry failed"); // try again on the next tick
            }
        }
    }
}
