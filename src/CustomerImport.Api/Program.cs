var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

app.MapOpenApi();
app.MapControllers();
app.MapGet("/health/live", () => Results.Ok()).AllowAnonymous();

app.Run();

public partial class Program;
