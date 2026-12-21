using Horus.BuildingBlocks.Hosting;
using Horus.ProcessApi.Inference;
using Horus.ProcessApi.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.AddHorusDefaults(typeof(Program).Assembly);
builder.AddPersistence();
builder.AddInference();

var app = builder.Build();
app.UseHorusDefaults();
app.MapHorusEndpoints(typeof(Program).Assembly);
await app.MigrateDatabaseIfEnabledAsync();
app.Run();

public partial class Program;
