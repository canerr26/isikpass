using IsikPass.Api.Hosting;

// The API also serves the web client, so the session cookie stays same-origin.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = "../IsikPass.Web/wwwroot"
});
builder.Services.AddIsikPass(builder.Configuration, builder.Environment);

var app = builder.Build();
await app.InitializeDatabaseAsync();
app.UseIsikPass();
app.Run();

public partial class Program;
