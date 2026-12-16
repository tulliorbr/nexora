using Nexora.Api.Hosting;

var builder = WebApplication.CreateBuilder(args);
builder.AddNexoraServices();

var app = builder.Build();
app.UseNexoraPipeline();
app.MapNexoraEndpoints();

await app.RunAsync();

/// <summary>Entry point marker for WebApplicationFactory.</summary>
public partial class Program;
