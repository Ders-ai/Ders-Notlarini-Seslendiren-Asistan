using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SesliAsistan.Business.Options;

namespace SesliAsistan.API.Extensions;

public static class ServiceCollectionExtensions
{
    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration config)
    {
        var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
                  ?? throw new InvalidOperationException("Jwt yapılandırması eksik.");

        if (string.IsNullOrWhiteSpace(jwt.Secret) || jwt.Secret.Length < 32)
            throw new InvalidOperationException("Jwt:Secret en az 32 karakter olmalıdır.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = System.Security.Claims.ClaimTypes.Name,
                    RoleClaimType = System.Security.Claims.ClaimTypes.Role
                };

                // FG-7: WebSocket bağlantısında Authorization başlığı gönderilemediği için SignalR istemcileri
                // erişim anahtarını "access_token" sorgu parametresiyle iletir; bu yalnızca /hubs yolunda kabul edilir.
                o.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        var accessToken = ctx.Request.Query["access_token"].ToString();
                        if (!string.IsNullOrEmpty(accessToken) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                            ctx.Token = accessToken;
                        return Task.CompletedTask;
                    }
                };
            });

        // RBAC: Öğrenci ve Yönetici rolleri
        services.AddAuthorizationBuilder()
            .AddPolicy("AdminOnly", p => p.RequireRole("Admin"))
            .AddPolicy("StudentOrAdmin", p => p.RequireRole("Student", "Admin"));

        return services;
    }

    /// <summary>Giriş yapmış kullanıcı başına dakikalık genel istek sınırı.</summary>
    public const int UserRequestsPerMinute = 300;

    /// <summary>Giriş yapmamış istemciler için IP başına dakikalık genel istek sınırı.</summary>
    public const int AnonymousRequestsPerMinute = 120;

    /// <summary>
    /// İstek sınırları:
    /// - Giriş/kayıt/şifre sıfırlama uçlarında kaba kuvvete karşı IP başına dakikada 10 istek ("auth" politikası).
    /// - Diğer tüm uçlarda genel sınır: giriş yapmış isteklerde kullanıcı kimliğine, giriş öncesi isteklerde IP adresine
    ///   göre uygulanır. Böylece aynı ağdan (ör. kampüs Wi-Fi) bağlanan öğrenciler birbirinin kotasını tüketmez.
    /// </summary>
    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(AuthRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));

            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            {
                var key = GetRateLimitPartitionKey(ctx);
                var limit = key.StartsWith("user:", StringComparison.Ordinal) ? UserRequestsPerMinute : AnonymousRequestsPerMinute;
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit,
                    Window = TimeSpan.FromMinutes(1)
                });
            });
        });
        return services;
    }

    /// <summary>Genel istek sınırının bölüm anahtarı: "user:{kimlik}" veya "ip:{adres}".</summary>
    public static string GetRateLimitPartitionKey(HttpContext ctx)
    {
        var user = ctx.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            var id = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                     ?? user.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
            if (!string.IsNullOrEmpty(id)) return $"user:{id}";
        }

        return $"ip:{ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }

    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Ders Notlarını Seslendiren Öğrenme Asistanı API",
                Version = "v1",
                Description = "Fırat Üniversitesi Bilgisayar Mühendisliği Tasarım Dersi projesi"
            });

            var scheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Giriş yanıtındaki accessToken değerini yapıştırın.",
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            };
            o.AddSecurityDefinition("Bearer", scheme);
            o.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });

            var xml = Path.Combine(AppContext.BaseDirectory, "SesliAsistan.API.xml");
            if (File.Exists(xml)) o.IncludeXmlComments(xml);
        });
        return services;
    }

    /// <summary>Redis bağlantısı tanımlıysa Redis, değilse bellek içi dağıtık önbellek kullanılır.</summary>
    public static IServiceCollection AddAppCaching(this IServiceCollection services, IConfiguration config)
    {
        var redis = config.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
            services.AddStackExchangeRedisCache(o => { o.Configuration = redis; o.InstanceName = "sesli:"; });
        else
            services.AddDistributedMemoryCache();
        return services;
    }
}
