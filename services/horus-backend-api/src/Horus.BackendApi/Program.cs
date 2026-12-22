using Horus.BackendApi.ProcessApi;
using Horus.BackendApi.Security;
using Horus.BuildingBlocks.Hosting;
using Horus.BuildingBlocks.Messaging;

// XAPI: Backend-for-Frontend. Validates and shapes browser requests and forwards them to PAPI. Owns no data.
var builder = WebApplication.CreateBuilder(args);
builder.AddHorusDefaults(typeof(Program).Assembly);
builder.AddProcessApi();
builder.AddSecurity();
builder.AddRedis();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseHorusDefaults();
app.UseCors();
app.UseSecurity();
app.MapHorusEndpoints(typeof(Program).Assembly);
app.Run();

public partial class Program;
