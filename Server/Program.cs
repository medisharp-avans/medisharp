using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Server.Configuration;
using Server.Data;
using Server.Data.Interceptors;
using Server.Middleware;
using Server.Repositories;
using Server.Services;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

namespace Server
{
    /// <summary>Configures the API, its scoped dependencies and database startup.</summary>
    public class Program
    {
        /// <summary>Applies pending migrations when enabled and starts the HTTP server.</summary>
        public static async Task<int> Main(string[] args)
        {
            // One-time account creation for production (README 2.10): runs the command and exits without serving.
            if (args is [CreateAccountsCommand.Name, .. var commandArgs])
            {
                var commandBuilder = WebApplication.CreateBuilder();
                // Keep the terminal readable: no SQL or startup logging between the output.
                commandBuilder.Configuration.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["Logging:LogLevel:Default"] = "Warning" });
                await using var commandApp = await BuildApplicationAsync(commandBuilder);
                return await CreateAccountsCommand.RunAsync(commandApp.Services, commandArgs);
            }

            var app = await BuildApplicationAsync(WebApplication.CreateBuilder(args));
            await app.RunAsync();
            return 0;
        }

        /// <summary>Builds the configured application for the server and its integration tests.</summary>
        public static async Task<WebApplication> BuildApplicationAsync(WebApplicationBuilder builder)
        {
            // Locally via dotnet user-secrets, in Docker via ConnectionStrings__DefaultConnection (see README).
            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' is missing. Set it locally with: " +
                    "dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"Server=localhost,1433;...\"");

            // The interceptor logs every add, change and delete by a logged in user in the audit trail (PRI-02).
            builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
                options.UseSqlServer(connectionString)
                    .AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>()));
            var applyMigrations = builder.Configuration.GetValue("Database:ApplyMigrationsOnStartup", true);
            builder.Services.AddRegisteredRepositories();
            builder.Services.AddRegisteredServices();
            if (builder.Environment.IsDevelopment() && applyMigrations &&
                builder.Configuration.GetValue("Database:SeedDemoData", true))
            {
                builder.Services.AddHostedService<DevelopmentDataSeeder>();
            }
            else if (builder.Environment.IsStaging())
            {
                // Acceptance: one login per role. Never in Test or Production.
                builder.Services.AddHostedService<AcceptanceAccountSeeder>();
            }

            // JWT login. The key comes from JWT:Token (appsettings.Development.json locally,
            // JWT__Token environment variable in production). Startup fails when it is missing or too short.
            builder.Services.AddOptions<JwtOptions>()
                .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            builder.Services.AddOptions<PasswordResetOptions>()
                .Bind(builder.Configuration.GetSection(PasswordResetOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            builder.Services.Configure<SMTPOptions>(builder.Configuration.GetSection(SMTPOptions.SectionName));

            // Rate limit on the login endpoints against brute force and mass sending of verification emails.
            builder.Services.AddOptions<RateLimitOptions>()
                .Bind(builder.Configuration.GetSection(RateLimitOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            var rateLimit = builder.Configuration.GetSection(RateLimitOptions.SectionName).Get<RateLimitOptions>() ?? new RateLimitOptions();
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                        context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();

                    await context.HttpContext.Response.WriteAsJsonAsync(
                        new { message = "Te veel pogingen. Probeer het over een minuut opnieuw." }, cancellationToken);
                };

                // The policy always exists (the attribute requires it); when disabled it does not limit anything.
                options.AddPolicy(RateLimitOptions.LoginPolicy, httpContext =>
                {
                    if (!rateLimit.Enabled)
                        return RateLimitPartition.GetNoLimiter("disabled");

                    var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    // Key on the matched endpoint, not the raw path: routing ignores case and a trailing slash,
                    // so "/api/LOGIN" or "/api/login/" would otherwise get a fresh counter.
                    var endpoint = httpContext.GetEndpoint()?.DisplayName ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter($"{ip}|{endpoint}", _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimit.PermitLimit,
                        Window = TimeSpan.FromSeconds(rateLimit.WindowSeconds),
                        QueueLimit = 0,
                    });
                });
            });

            var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwt.Audience,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Token)),
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromMinutes(1),
                        NameClaimType = ClaimTypes.Name,
                        RoleClaimType = ClaimTypes.Role
                    };
                });
            builder.Services.AddAuthorization();

            // HTTPS is handled by the reverse proxy; take the scheme and client IP from the X-Forwarded-* headers.
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                // The proxy runs in a Docker network with a changing IP, so do not restrict this to localhost.
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });

            builder.Services.AddControllers(options =>
                options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()))
                .AddJsonOptions(options =>
                {
                    options.AllowInputFormatterExceptionMessages = false;
                    options.JsonSerializerOptions.ReferenceHandler =
                        System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
                });
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddSwaggerGen(options =>
            {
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
                    Description = "Place your JWT here (without 'Bearer ' in it!)."
                });

                // Pas het schema toe op alle endpoints
                options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                });
            });

            var app = builder.Build();

            // Apply pending EF Core migrations on startup (replaces Database/index.sql and db-init).
            // Integration tests provide their own isolated database and initialize its schema.
            if (applyMigrations)
            {
                await using var scope = app.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.MigrateAsync();
            }

            app.UseForwardedHeaders();

            app.UseExceptionHandler(new ExceptionHandlerOptions
            {
                // Exception text can contain patient values. Log only a safe event below.
                SuppressDiagnosticsCallback = _ => true,
                ExceptionHandler = HandleUnexpectedErrorAsync
            });

            // Configure the HTTP request pipeline.
            // Swagger in Development and Staging (acceptance), not in Production.
            if (!app.Environment.IsProduction())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseRateLimiter();

            app.UseAuthentication();
            app.UseMiddleware<AccountLockMiddleware>();
            app.UseAuthorization();


            app.MapControllers();

            return app;
        }


        /// <summary>Returns a consistent error without copying exception or request details into the response or log.</summary>
        private static async Task HandleUnexpectedErrorAsync(HttpContext context)
        {
            var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
            logger.LogError("An unexpected API error occurred. TraceId: {TraceId}", context.TraceIdentifier);

            await Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "Er is iets misgegaan",
                detail: "De aanvraag kon niet worden verwerkt. Probeer het later opnieuw.",
                extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier })
                .ExecuteAsync(context);
        }
    }
}
