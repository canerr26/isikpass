namespace IsikPass.Api.Tests.Api;

// Each test gets its own app, database and seeded world.
public abstract class ApiTest : IAsyncLifetime
{
    protected TestApp App { get; } = new();

    protected TestData.World World { get; private set; } = null!;

    public async Task InitializeAsync() => World = await App.SeedAsync();

    public async Task DisposeAsync() => await App.DisposeAsync();
}
