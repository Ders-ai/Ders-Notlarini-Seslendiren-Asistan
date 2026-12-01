using System.Text.Json.Serialization;
using DersAsistani.API.Infrastructure;
using DersAsistani.Business;
using DersAsistani.DataAccess.Context;

var builder = WebApplication.CreateBuilder(args);

// Katmanlar: API -> Business -> DataAccess -> Entities/Core
builder.Services.AddBusiness(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddControllers()
    // Enum'lar JSON'da sayı yerine metin olarak gider: "status": "Ready"
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSwaggerWithJwt();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

// React Native geliştirme sırasında Expo web / emülatör istekleri için.
builder.Services.AddCors(o => o.AddPolicy("mobile-dev", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    await app.MigrateAndSeedAsync();
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Ders Asistanı API");
        c.SwaggerEndpoint("/swagger/internal/swagger.json", "AI servisi (internal)");
    });
    app.UseCors("mobile-dev");
}
else
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

// Entegrasyon testlerinde WebApplicationFactory<Program> için.
public partial class Program;
