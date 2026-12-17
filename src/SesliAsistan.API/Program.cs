using SesliAsistan.API.BackgroundJobs;
using SesliAsistan.API.Extensions;
using SesliAsistan.API.Hubs;
using SesliAsistan.API.Middleware;
using SesliAsistan.API.YapayZeka;
using SesliAsistan.Business;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess;
using SesliAsistan.DataAccess.Context;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Katmanlar (N-Tier) ----
builder.Services.AddDataAccess(builder.Configuration);   // Veri Erişim Katmanı
builder.Services.AddBusiness(builder.Configuration);     // İş Katmanı
builder.Services.AddYapayZekaModulleri(builder.Configuration); // Yapay zekâ modülleri (yedekler, kartlar, özet)

// ---- Sunum Katmanı altyapısı ----
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddSingleton<INotificationPublisher, SignalRNotificationPublisher>();
builder.Services.AddSingleton<IGroupMessagePublisher, SignalRGroupMessagePublisher>();
builder.Services.AddProblemDetails();
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddAppRateLimiting();
builder.Services.AddSwaggerWithJwt();
builder.Services.AddAppCaching(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("postgres");
builder.Services.AddHostedService<DocumentProcessingWorker>();
builder.Services.AddHostedService<QuizGenerationWorker>();
builder.Services.AddHostedService<PushNotificationWorker>();
builder.Services.AddHostedService<AudioPartWorker>();
builder.Services.AddHostedService<ReviewReminderWorker>();

// Hafta 7: JSON yanıtları Brotli/Gzip ile sıkıştırılır (akış ve konu ağacında ~%70 küçülme).
// Ses dosyaları (audio/mpeg) zaten sıkıştırılmış olduğu için listeye alınmaz; Range istekleri etkilenmez.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/problem+json"]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);

builder.Services.AddCors(o => o.AddPolicy("mobile", p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseResponseCompression();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(o => o.DocumentTitle = "Sesli Öğrenme Asistanı API");
}
else
{
    app.UseHsts();
}

// Bekleyen migration'lar geliştirme ortamında ve Database:MigrateOnStartup = true ise (ör. Docker) açılışta uygulanır
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational()) await db.Database.MigrateAsync();
}

app.UseHttpsRedirection();
app.UseCors("mobile");
// Kimlik doğrulama istek sınırından önce çalışır: genel sınır giriş yapmış kullanıcıyı kimliğinden tanır
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");
app.MapHealthChecks("/health");

app.Run();

// Entegrasyon testlerinde WebApplicationFactory<Program> için
public partial class Program { }
