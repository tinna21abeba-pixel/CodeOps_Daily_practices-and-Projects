
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using AddisEats.Api.Authorization;
using AddisEats.Api.Background;
using AddisEats.Api.Common;
using AddisEats.Api.Filters;
using AddisEats.Api.MenuItemServices;
using AddisEats.Api.Middleware;
using AddisEats.Api.Models;
using AddisEats.Api.ResturantServices;
using AddisEats.Api.Services;
using AddisEats.Api.Services.MenuService;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Reflection;
using System.IO;
using Microsoft.OpenApi.Models;
using AddisEats.Api.Services.Auth;
using AddisEats.Api.Services.AI;
using AddisEats.Api.Services.Complaints;
using AddisEats.Api.Services.Notifications;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Globalization;
using System.Threading.RateLimiting;



var builder= WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 2 * 1024 * 1024;
});

builder.Services.Configure<MenuOptions>(builder.Configuration.GetSection(MenuOptions.SectionName));
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));

builder.Services.AddControllers(options =>
    {
        options.Filters.Add<RejectUnknownQueryParamsFilter>();
        options.Filters.Add<AuditActionFilter>();
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var maxBodyBytes = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>()?.MaxRequestBodySize;
            var isTooLarge = (maxBodyBytes.HasValue && context.HttpContext.Request.ContentLength > maxBodyBytes.Value) ||
                context.ModelState.Values.SelectMany(v => v.Errors)
                    .Any(e => e.ErrorMessage.Contains("Request body too large", StringComparison.OrdinalIgnoreCase));

            if (isTooLarge)
            {
                var limitDetail = maxBodyBytes.HasValue
                    ? $"Request body is too large. The maximum allowed request body size is {Math.Max(1, maxBodyBytes.Value / (1024 * 1024))} MB."
                    : "Request body is too large.";
                return ProblemDetailsHelper.CreateProblemResult(
                    context.HttpContext,
                    new Error("PAYLOAD_TOO_LARGE", limitDetail, StatusCodes.Status413PayloadTooLarge));
            }

            var traceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
            var problemDetails = new ValidationProblemDetails(context.ModelState)
            {
                Type = "https://addiseats.et/errors/validation-failed",
                Title = "VALIDATION_FAILED",
                Status = StatusCodes.Status400BadRequest,
                Detail = "One or more fields in your request are invalid. Please check your submission and try again.",
                Instance = context.HttpContext.Request.Path
            };

            problemDetails.Extensions["code"] = "VALIDATION_FAILED";
            problemDetails.Extensions["traceId"] = traceId;

            return new BadRequestObjectResult(problemDetails);
        };
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });


builder.Services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddSingleton<IUserRepository, InMemoryUserRepository>();
builder.Services.AddScoped<IRestaurantService, RestaurantService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IMenuItemService, MenuService>();
builder.Services.AddScoped<IResturantService, ResturantService>();
builder.Services.AddScoped<IRestuarantService, ResturantService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IFileStorage, LocalFileStorage>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IPiiRedactor, PiiRedactor>();
builder.Services.AddSingleton<IComplaintClassificationCache, MemoryComplaintClassificationCache>();
builder.Services.AddSingleton<IComplaintService, ComplaintService>();
builder.Services.AddSingleton<IComplaintClassificationQueue, ChannelComplaintClassificationQueue>();
builder.Services.AddScoped<IComplaintClassificationService, ComplaintClassificationService>();
builder.Services.AddHttpClient<IAiClient, OpenAiCompatibleAiClient>((sp, client) =>
{
    var aiOptions = sp.GetRequiredService<IOptions<AiOptions>>().Value;
    if (Uri.TryCreate(aiOptions.BaseUrl, UriKind.Absolute, out var baseUri))
    {
        client.BaseAddress = baseUri;
    }
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(aiOptions.TimeoutSeconds, 1, 60));
});
builder.Services.AddHostedService<ComplaintClassificationBackgroundService>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IEmailIdempotencyStore, InMemoryEmailIdempotencyStore>();
builder.Services.AddSingleton<INotificationJobQueue>(_ => new BoundedNotificationQueue(capacity: 100));
builder.Services.AddScoped<IEmailTemplateRenderer, EmailTemplateRenderer>();
builder.Services.AddScoped<FileEmailSender>();
builder.Services.AddScoped<IEmailSender, ResilientEmailSender>();
builder.Services.AddScoped<ISmsTemplateRenderer, SmsTemplateRenderer>();
builder.Services.AddScoped<ISmsSender, FileSmsSender>();
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddHostedService<OrphanedFileSweeperService>();
builder.Services.AddHostedService<DailyDigestService>();


var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json";

        var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
            : 60;

        context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

        var traceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
        var problemDetails = new ProblemDetails
        {
            Type = "https://addiseats.et/errors/rate-limit-exceeded",
            Title = "RATE_LIMIT_EXCEEDED",
            Status = StatusCodes.Status429TooManyRequests,
            Detail = $"Too many requests. Please retry after {retryAfterSeconds} seconds.",
            Instance = context.HttpContext.Request.Path
        };
        problemDetails.Extensions["code"] = "RATE_LIMIT_EXCEEDED";
        problemDetails.Extensions["traceId"] = traceId;

        await context.HttpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
    };

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("orders", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.FindFirst("sub")?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Version = "v1",
        Title = "Addis Eats API",
        Description = "REST API for Addis Eats restaurant discovery, menu browsing, server-priced order placement, and Ethiopian mobile payments.",
        TermsOfService = new Uri("https://addiseats.et/terms"),
        Contact = new OpenApiContact
        {
            Name = "Addis Eats Engineering",
            Email = "api@addiseats.et",
            Url = new Uri("https://addiseats.et")
        }
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT access token."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT key is missing.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],

            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],

            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)),

            ClockSkew = TimeSpan.FromSeconds(30),

            NameClaimType = "name",
            RoleClaimType = "role"
        };

        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                if (context.Response.HasStarted)
                {
                    return;
                }

                var result = ProblemDetailsHelper.CreateProblemResult(
                    context.HttpContext,
                    Error.Unauthorized());
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(result.Value);
            },
            OnForbidden = async context =>
            {
                if (context.Response.HasStarted)
                {
                    return;
                }

                var result = ProblemDetailsHelper.CreateProblemResult(
                    context.HttpContext,
                    Error.PermissionDenied());
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(result.Value);
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy("VerifiedRestaurant", policy =>
        policy.RequireRole(UserRoles.Restaurant)
            .RequireClaim("restaurant_verified", "true"));
});

builder.Services.AddSingleton<IAuthorizationHandler, OrderOwnerHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, RestaurantOrderHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, CourierOrderHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, AdminOrderHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, MenuOwnerHandler>();

var app = builder.Build();

app.UseMiddleware<SecurityHeadersMiddleware>();

app.UseMiddleware<CorrelationIdMiddleware>();

app.UseMiddleware<RequestTimingMiddleware>();

app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseCors("frontend");

app.Map("/api/v1/partner", partnerApp =>
{
    partnerApp.UseMiddleware<ApiKeyMiddleware>();
    partnerApp.Run(async context =>
    {
        await context.Response.WriteAsJsonAsync(new
        {
            service = "AddisEats Partner Branch",
            status = "Authorized",
            correlationId = context.Items[CorrelationIdMiddleware.ItemKey],
            timestamp = DateTime.UtcNow
        });
    });
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

app.Run();
