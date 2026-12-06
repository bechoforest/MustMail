using AspNetCore.Authentication.ApiKey;
using Azure.Core;
using Azure.Identity;
using DbUp;
using DbUp.Engine;
using Duende.AccessTokenManagement.OpenIdConnect;
using Geralt;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Graph;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using MudExtensions.Services;
using MudBlazor.Services;
using MustMail.App;
using MustMail.App.Auth;
using MustMail.App.Components;
using MustMail.App.Services.MailProcessing;
using MustMail.App.Services.Maintenance;
using MustMail.App.Services.Server;
using Quartz;
using Serilog;
using Serilog.Events;
using Serilog.Filters;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Polly;
using MustMail.App.API;

// Create builder
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add health checks
builder.Services.AddHealthChecks();

// Create the Data folder
string dataFolder = Path.Combine(AppContext.BaseDirectory, "Data");
Directory.CreateDirectory(dataFolder);

string appSettingsPath = Path.Combine(dataFolder, "appsettings.json");

// If no sink is set then use the console
if (string.IsNullOrEmpty(builder.Configuration.GetValue<string?>("Serilog:Using:0")))
{
    builder.Configuration["Serilog:Using:0"] = "Serilog.Sinks.Console";

    builder.Configuration["Serilog:MinimumLevel:Default"] = "Information";

    builder.Configuration["Serilog:WriteTo:0:Name"] = "Console";

    builder.Configuration["Serilog:WriteTo:0:Args:outputTemplate"] =
        "{Timestamp:O} [{Level:u3}] ({SourceContext}) {Message:lj}{NewLine}{Exception}";
}

// If appsettings.json does not exist create one with the default config 
if (!File.Exists(appSettingsPath))
{
    File.WriteAllText(
                      appSettingsPath,
                      JsonSerializer.Serialize(new Configuration(), JsonDefaults.Options));
}

// Load the configuration from the JSON file first then override with any environment variables
builder.Configuration.AddJsonFile(appSettingsPath, optional: false, reloadOnChange: true).AddEnvironmentVariables("MustMail__");

// Create logger using default settings, appsettings.json and environment files will override this
LoggerConfiguration loggerConfig = new LoggerConfiguration()
    .MinimumLevel.Is(LogEventLevel.Information)
    // Set minimum levels for noisy log sources 
    .MinimumLevel.Override("Microsoft.AspNetCore.Hosting.Diagnostics", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Information)
    .MinimumLevel.Override("Microsoft.WebTools.BrowserLink.Net.BrowserLinkMiddleware", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Extensions.Localization.ResourceManagerStringLocalizer", LogEventLevel.Information)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Extensions.Hosting", LogEventLevel.Information)
    // Only log Quartz scheduler start and stop, and the jobs being added
    .MinimumLevel.Override("Quartz", LogEventLevel.Warning)
    .MinimumLevel.Override("Quartz.Core.QuartzScheduler", LogEventLevel.Information)
    .MinimumLevel.Override("Quartz.Configuration.ContainerConfigurationProcessor", LogEventLevel.Information)
    // Remove DbUp journal housekeeping messages, the upgrade start, scripts executed and result are still logged
    .Filter.ByExcluding(e => Matching.FromSource("DbUp")(e) &&
                             (e.MessageTemplate.Text.StartsWith("Checking whether journal table exists", StringComparison.Ordinal) ||
                              e.MessageTemplate.Text.StartsWith("Fetching list of already executed scripts", StringComparison.Ordinal)))
    // Remove Quartz scheduler job factory and started messages
    .Filter.ByExcluding(e => Matching.FromSource("Quartz.Core.QuartzScheduler")(e) &&
                             (e.MessageTemplate.Text.StartsWith("JobFactory set to", StringComparison.Ordinal) ||
                              (e.MessageTemplate.Text.StartsWith("Scheduler ", StringComparison.Ordinal) &&
                               e.MessageTemplate.Text.EndsWith(" started.", StringComparison.Ordinal))))
    .ReadFrom.Configuration(builder.Configuration);


// Create Serilog logger
Log.Logger = loggerConfig.CreateLogger();

// Create logger factory
using ILoggerFactory loggerFactory = new LoggerFactory().AddSerilog(Log.Logger);

// Set Serilog as the logging provider
builder.Services.AddSerilog();

// Banner is written straight to the console so it is not timestamped or sent to other sinks, turn it off if console output is parsed e.g. as JSON
bool showBanner = builder.Configuration.GetValue("Serilog:Banner", true);

if (showBanner)
{
    Console.WriteLine("""

      __  __           _   __  __       _ _
     |  \/  |_   _ ___| |_|  \/  | __ _(_) |
     | |\/| | | | / __| __| |\/| |/ _` | | |
     | |  | | |_| \__ \ |_| |  | | (_| | | |
     |_|  |_|\__,_|___/\__|_|  |_|\__,_|_|_|

    """);
}

// Version, license and source code message
Log.Information("MustMail {Version}", BuildInfo.FullVersion);
Log.Information("Licensed under the {License}, source code: {SourceUrl}", BuildInfo.License, BuildInfo.SourceUrl);
Log.Information("Third-party licenses: {ThirdPartyNoticesUrl}", BuildInfo.ThirdPartyNoticesUrl);

// Separate the banner and license notice from the application logs
if (showBanner)
{
    Console.WriteLine(new string('-', 80));
}

// Check libsodium (used for SMTP account password hashing) can be loaded
Helpers.CheckLibsodium();

// Validate required environment variables
Helpers.ValidateEnvironmentVariables();

Log.Logger.Information("Loaded configuration from {ConfigPath}", Path.Combine(dataFolder, "appsettings.json"));

// If no certificate type is provided default to PFX on Windows and PEM on anything else
if (string.IsNullOrEmpty(builder.Configuration["Certificate:Format"]))
{
    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
    {
        builder.Configuration["Certificate:Format"] = "PFX";
    }
    else
    {
        builder.Configuration["Certificate:Format"] = "PEM";
    }
        
}

// Check we support the certificate format
if (builder.Configuration["Certificate:Format"] is not("PFX" or "PEM"))
{
    throw new InvalidOperationException(
    "Invalid certificate format specified in configuration. Valid values are 'PFX' and 'PEM'.");
}


// PFX certificate requires a password 
if(builder.Configuration["Certificate:Format"] == "PFX" && string.IsNullOrWhiteSpace(builder.Configuration["Certificate:Password"]))
{
        throw new InvalidOperationException(
                                            "The environment variable 'Certificate__Password' must be set.");
}

// Store managed certificates in the data directory
if (builder.Configuration.GetValue<bool?>("Certificate:Managed") != false)
{
    if (builder.Configuration["Certificate:Format"] == "PFX")
    {
        string certPath = Path.Combine(dataFolder, "MustMail.pfx");
        bool exists = File.Exists(certPath);

        if (!exists)
        {
            Log.Logger.Information(
                                   "Managed certificates enabled. A new certificate will be created at {CertificatePath}",
                                   certPath);
        }

        builder.Configuration["Certificate:PFXPath"] = certPath;
    }
    else if (builder.Configuration["Certificate:Format"] == "PEM")
    {
        string pemCertPath = Path.Combine(dataFolder, "cert.pem");
        string pemKeyPath = Path.Combine(dataFolder, "privkey.pem");
        bool exists = File.Exists(pemCertPath);

        if (!exists)
        {
            Log.Logger.Information(
                                    "Managed certificates are enabled. A new certificate will be created at {CertificatePath} and the private key will be stored at {PrivateKeyPath}.",
                                    pemCertPath, pemKeyPath);
        }

        builder.Configuration["Certificate:PEMCertPath"] = pemCertPath;
        builder.Configuration["Certificate:PEMKeyPath"] = pemKeyPath;
    }
}

// If database connection string is not set store MustMail.db in the data folder. 
if (string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:Sqlite"]) &&
    string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:Postgres"]) &&
    string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:MySQL"]) &&
    string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:SqlServer"]) &&
    string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:AzureSql"]))
{
    string databasePath = Path.Combine(dataFolder, "MustMail.db");

    if (File.Exists(databasePath))
    {
        Log.Logger.Information(
                               "Database connection string not set. Defaulting to existing SQLite database at {DatabasePath}",
                               databasePath);

    }
    else
    {
        Log.Logger.Information(
                               "Database connection string not set. A new SQLite database will be created at {DatabasePath}",
                               databasePath);
    }

    builder.Configuration["ConnectionStrings:Sqlite"] = $"Data Source={databasePath}";
}

// Bind configuration to object
builder.Services.Configure<Configuration>(builder.Configuration);

// Create object from configuration
Configuration mustMailConfiguration = builder.Configuration.Get<Configuration>()
                               ?? throw new InvalidOperationException(
                                                                      "Could not load MustMail configuration. Please see the README for configuration guidance.");

// Check ports are within a valid range
if (mustMailConfiguration.Smtp.InsecurePort is < 1 or > 65535)
    throw new InvalidOperationException("Smtp:InsecurePort must be between 1 and 65535.");

if (mustMailConfiguration.Smtp.ImplicitTLSPort is < 1 or > 65535)
    throw new InvalidOperationException("Smtp:ImplicitTLSPort must be between 1 and 65535.");

if (mustMailConfiguration.Smtp.StartTLSPort is < 1 or > 65535)
    throw new InvalidOperationException("Smtp:StartTLSPort must be between 1 and 65535.");

Log.Logger.Information(
                       "All persistent data is stored in '{DataFolder}'. Ensure this directory is mounted as a Docker volume to avoid data loss.",
                       dataFolder);

// Log configuration
Log.Information("Configuration: \n {Serialize}", JsonSerializer.Serialize(mustMailConfiguration, JsonDefaults.Options));

// Check post-quantum key exchange is available for OIDC and Graph
Helpers.CheckPostQuantumKeyExchange();

// Create DbUp upgrader for database migrations 
UpgradeEngine upgrader;

if (!string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:Sqlite"]))
{
    // Database connection
    builder.Services.AddDbContextFactory<DatabaseContext>(options => options.UseSqlite(builder.Configuration["ConnectionStrings:Sqlite"]));

    // Initialize DbUp upgrader to use Sqlite
    upgrader =
        DeployChanges.To
            .SqliteDatabase(builder.Configuration["ConnectionStrings:Sqlite"])
            .WithScriptsFromFileSystem(Path.Combine(AppContext.BaseDirectory, "Db", "Scripts", "Sqlite"))
            .LogTo(loggerFactory)
            .Build();

}
else if (!string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:Postgres"]))
{
    builder.Services.AddDbContextFactory<DatabaseContext>(options => options.UseNpgsql(builder.Configuration["ConnectionStrings:Postgres"]));

    // Initialize DbUp upgrader to use Postgres
    upgrader =
        DeployChanges.To
            .PostgresqlDatabase(builder.Configuration["ConnectionStrings:Postgres"])
            .WithScriptsFromFileSystem(Path.Combine(AppContext.BaseDirectory, "Db", "Scripts", "Postgres"))
            .LogTo(loggerFactory)
            .Build();
}
else if (!string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:MySQL"]))
{
    builder.Services.AddDbContextFactory<DatabaseContext>(options => options.UseMySQL(builder.Configuration["ConnectionStrings:MySQL"]!));

    // Initialize DbUp upgrader to use MySql
    upgrader =
        DeployChanges.To
            .MySqlDatabase(builder.Configuration["ConnectionStrings:MySQL"])
            .WithScriptsFromFileSystem(Path.Combine(AppContext.BaseDirectory, "Db", "Scripts", "MySQL"))
            .LogTo(loggerFactory)
            .Build();
}
else if (!string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:SqlServer"]))
{
    builder.Services.AddDbContextFactory<DatabaseContext>(options => options.UseSqlServer(builder.Configuration["ConnectionStrings:SqlServer"]));

    // Initialize DbUp upgrader to use SqlServer
    upgrader =
        DeployChanges.To
            .SqlDatabase(builder.Configuration["ConnectionStrings:SqlServer"])
            .WithScriptsFromFileSystem(Path.Combine(AppContext.BaseDirectory, "Db", "Scripts", "SqlServer"))
            .LogTo(loggerFactory)
            .Build();
}
else if (!string.IsNullOrEmpty(builder.Configuration["ConnectionStrings:AzureSql"]))
{
    builder.Services.AddDbContextFactory<DatabaseContext>(options => options.UseAzureSql(builder.Configuration["ConnectionStrings:AzureSql"]));

    // Initialize DbUp upgrader to use AzureSql
    upgrader =
        DeployChanges.To
            .AzureSqlDatabaseWithIntegratedSecurity(builder.Configuration["ConnectionStrings:AzureSql"])
            .WithScriptsFromFileSystem(Path.Combine(AppContext.BaseDirectory, "Db", "Scripts", "AzureSql"))
            .LogTo(loggerFactory)
            .Build();
}
else
{
    throw new InvalidOperationException("No valid database connection string found!");
}

// If running in development and web ui is enabled show database expection page
if (builder.Environment.IsDevelopment() && mustMailConfiguration.Web.Enabled)
    _ = builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Run database migrations 
DatabaseUpgradeResult result = upgrader.PerformUpgrade();

// If there is an error log it and throw an expectation 
if (!result.Successful)
{
    Log.Error(result.Error, "Database migration failed.");
    throw new InvalidOperationException("Database migration failed!");
}

// Resolve the Entra authority host and Graph endpoint (configurable for national/sovereign clouds)
if (!Uri.TryCreate(mustMailConfiguration.Graph.AuthorityHost, UriKind.Absolute, out Uri? graphAuthorityHost) ||
    graphAuthorityHost.Scheme != Uri.UriSchemeHttps)
    throw new InvalidOperationException("Graph:AuthorityHost must be an absolute HTTPS URL, e.g. https://login.microsoftonline.com/.");

if (!Uri.TryCreate(mustMailConfiguration.Graph.Endpoint, UriKind.Absolute, out Uri? graphEndpointUri) ||
    graphEndpointUri.Scheme != Uri.UriSchemeHttps)
    throw new InvalidOperationException("Graph:Endpoint must be an absolute HTTPS URL, e.g. https://graph.microsoft.com.");

string graphEndpoint = graphEndpointUri.GetLeftPart(UriPartial.Authority);

// Create client secret credential to authenticate against Microsoft graph
builder.Services.AddSingleton<TokenCredential>(_ => new ClientSecretCredential(
                                                                              mustMailConfiguration.Graph.TenantId,
                                                                                mustMailConfiguration.Graph.ClientId,
                                                                                mustMailConfiguration.Graph.ClientSecret,
                                                                               new ClientSecretCredentialOptions
                                                                               {
                                                                                   AuthorityHost = graphAuthorityHost
                                                                               }
                                                                              ));

// Create the Microsoft graph client
builder.Services.AddSingleton(sp => {
    TokenCredential credential = sp.GetRequiredService<TokenCredential>();
    return new GraphServiceClient(credential, [$"{graphEndpoint}/.default"], $"{graphEndpoint}/v1.0");
});

// Add forward headers for reverse proxy
builder.Services.Configure<ForwardedHeadersOptions>(options => {
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;

    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Only add ODIC  if the web UI is enabled
if (mustMailConfiguration.Web.Enabled)
{

    // Validate required environment variables
    Helpers.ValidateOpenIdConnectEnvironmentVariables();

    // Add ODIC Authentication
    builder.Services.AddAuthentication(options => {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
        .AddOpenIdConnect(options => {
            options.Authority = mustMailConfiguration.OpenIdConnect.Authority;
            options.ClientId = mustMailConfiguration.OpenIdConnect.ClientId;
            options.ClientSecret = mustMailConfiguration.OpenIdConnect.ClientSecret;
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.TokenValidationParameters.NameClaimType = mustMailConfiguration.OpenIdConnect.NameClaim;
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.Events = new OpenIdConnectEvents
            {
                OnTokenValidated = OpenIdConnectHandlers.OnTokenValidated
            };
        })
        .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme);

    // Non-interactive token refresh using Duende Access Token Management
    builder.Services.AddOpenIdConnectAccessTokenManagement();

    // Create authorization policy for admin page
    builder.Services.AddAuthorizationBuilder()
        .AddPolicy("MustMailAdmin", p =>
                       p.RequireClaim("must_mail_role", "admin"));

    // Add Cascading Authentication State
    builder.Services.AddCascadingAuthenticationState();

    // Register API key authentication for the stats API only
    if (mustMailConfiguration.Api.Enabled)
    {
        builder.Services.AddAuthentication()
            .AddApiKeyInHeaderOrQueryParams<StatsApiKeyProvider>(options =>
            {
                options.Realm = "MustMail Stats API";
                options.KeyName = "X-Api-Key";
            });
    }
}

// Add update service
builder.Services.AddSingleton<UpdateService>();

// If the certificate does not exist and managed certs is enabled then create it otherwise throw an error.
if (mustMailConfiguration.Certificate.Format == "PFX")
{
    string? certificatePath = mustMailConfiguration.Certificate.PFXPath;

    if (string.IsNullOrWhiteSpace(certificatePath))
    {
        throw new InvalidOperationException(
                                            "Certificate path is not configured and MustMail is not managing the certificate.");
    }

    if (!File.Exists(certificatePath) && mustMailConfiguration.Certificate.Managed)
    {
        Log.Information(
                        "Managed certificate not found at {CertificatePath}. Creating a new self-signed certificate.",
                        certificatePath);

        CertificateGenerator.Create(mustMailConfiguration, loggerFactory);
    }

    if (!File.Exists(certificatePath) && !mustMailConfiguration.Certificate.Managed)
    {
        throw new InvalidOperationException(
                                            $"Could not find or access certificate at '{certificatePath}'.");
    }

    // Attempt to load certificate and check it's valid
    X509Certificate2 certificate = X509CertificateLoader.LoadPkcs12FromFile(
                                                                            mustMailConfiguration.Certificate.PFXPath!,
                                                                             mustMailConfiguration.Certificate.Password);

    // If certificate has expired create a new one if managed else throw an exception
    if (certificate.NotAfter <= DateTime.UtcNow)
    {
        if (mustMailConfiguration.Certificate.Managed)
        {
            CertificateGenerator.Create(mustMailConfiguration, loggerFactory);
        }
        else
        {
            throw new InvalidOperationException($"The certificate at '{mustMailConfiguration.Certificate.PFXPath}' expired on '{certificate.NotAfter:O}'. Please renew and replace the certificate.");
        }
    }
}
else if (mustMailConfiguration.Certificate.Format == "PEM")
{
    string? certificatePath = mustMailConfiguration.Certificate.PEMCertPath;
    string? keyPath = mustMailConfiguration.Certificate.PEMKeyPath;

    if (string.IsNullOrWhiteSpace(certificatePath) ||
        string.IsNullOrWhiteSpace(keyPath))
    {
        throw new InvalidOperationException(
            "PEM certificate or private key path is not configured.");
    }

    bool certExists = File.Exists(certificatePath);
    bool keyExists = File.Exists(keyPath);

    if ((!certExists || !keyExists) && mustMailConfiguration.Certificate.Managed)
    {
        Log.Information(
            "Managed PEM certificate not found. Creating a new self-signed certificate at {CertificatePath}.",
            certificatePath);

        CertificateGenerator.Create(mustMailConfiguration, loggerFactory);

        certExists = File.Exists(certificatePath);
        keyExists = File.Exists(keyPath);
    }

    if (!certExists)
    {
        throw new InvalidOperationException(
            $"Could not find or access PEM certificate at '{certificatePath}'.");
    }

    if (!keyExists)
    {
        throw new InvalidOperationException(
            $"Could not find or access PEM private key at '{keyPath}'.");
    }

    // Load certificate and private key
    X509Certificate2 certificate =
        X509Certificate2.CreateFromPemFile(certificatePath, keyPath);

    // Check expiry
    if (certificate.NotAfter <= DateTime.UtcNow)
    {
        if (mustMailConfiguration.Certificate.Managed)
        {
            Log.Information(
                "Managed PEM certificate expired on {ExpiryDate}. Creating a new certificate.",
                certificate.NotAfter);

            CertificateGenerator.Create(mustMailConfiguration, loggerFactory);
        }
        else
        {
            throw new InvalidOperationException(
                $"The certificate at '{certificatePath}' expired on '{certificate.NotAfter:O}'. Please renew and replace the certificate.");
        }
    }
}

// Create the SMTP server
builder.Services.AddHostedService<ServerService>();

// Add graph user helper for finding users in M365 by UPN, Mail or alias address 
builder.Services.AddSingleton<GraphUserLookupService>();

// Add recipient and sender resolvers which fetch the recipients and sender from the message and checks they are allowed to send
builder.Services.AddSingleton<RecipientResolver>();
builder.Services.AddSingleton<SenderResolver>();

// Add SMTP account authorization which controls which addresses an SMTP account can send and receive from
builder.Services.AddSingleton<SmtpAccountAuthorization>();

// Add attachment handler for extracting attachments from the message and then reattaching them using graph
builder.Services.AddSingleton<AttachmentHandler>();

// Add message storage for storing messages on disk and in the DB if message storage is enabled
builder.Services.AddSingleton<MessageStorage>();

// Add error notification handler for notify the notication address and users (if enabled) of an error
builder.Services.AddSingleton<DeliveryFailureHandler>();

// Resilience pipeline for Microsoft Graph send retries
builder.Services.AddResiliencePipeline("graph-send", static (builder, context) =>
{
    builder.InstanceName = context.PipelineKey;
    builder.AddRetry(new Polly.Retry.RetryStrategyOptions
    {
        MaxRetryAttempts = 6,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        Delay = TimeSpan.FromSeconds(5),
        ShouldHandle = new PredicateBuilder().Handle<Exception>(ex =>
            ex is not Microsoft.Graph.Models.ODataErrors.ODataError { ResponseStatusCode: >= 400 and < 500 }
        )
    });
});

// Create jobs to clean up expired messages and, if we are storing emails, their content on disk
_ = builder.Services.AddQuartz(q => {
    // Run job 5 minutes after startup, catches up on any daily runs missed while MustMail was not running
    _ = q.ScheduleJob<CleanupMailService>(trigger => trigger
                                          .WithIdentity("Cleanup Job Startup")
                                          .StartAt(DateTimeOffset.UtcNow.AddMinutes(5))
                                     );

    // Run job daily at 03:00 server time
    _ = q.ScheduleJob<CleanupMailService>(trigger => trigger
                                          .WithIdentity("Cleanup Job Daily")
                                          .WithCronSchedule("0 0 3 * * ?")
                                          .WithDescription("Remove any emails older than the retention configuration every day")
                                     );
    
    if (mustMailConfiguration.Mail.StoreMailContent)
    {
        // Run job 7 minutes after startup, offset from the mail cleanup so they don't run at the same time
        _ = q.ScheduleJob<CleanupMailContentService>(trigger => trigger
                                              .WithIdentity("Cleanup Content Job Startup")
                                              .StartAt(DateTimeOffset.UtcNow.AddMinutes(7))
                                         );

        // Run job daily at 03:15 server time, offset from the mail cleanup so they don't run at the same time
        _ = q.ScheduleJob<CleanupMailContentService>(trigger => trigger
                                              .WithIdentity("Cleanup Content Job Daily")
                                              .WithCronSchedule("0 15 3 * * ?")
                                              .WithDescription("Remove any email content older than the retention configuration every day")
                                         );
    }
});

_ = builder.Services.AddQuartzHostedService(options => {
    // when shutting down we want jobs to complete gracefully
    options.WaitForJobsToComplete = true;
});

// Only register the web UI if it is enabled
if (mustMailConfiguration.Web.Enabled)
{
    // Add MudBlazor services
    builder.Services.AddMudServices(config =>
    {
        config.SnackbarConfiguration.SnackbarVariant = Variant.Text;
        config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomLeft;
        config.SnackbarConfiguration.BackgroundBlurred = true;
    });

    // Add MudBlazor Extensions services
    builder.Services.AddMudExtensions();

    // Add services to the container.
    builder.Services.AddRazorComponents()
        .AddInteractiveServerComponents();
}

// Health check for database
builder.Services.AddHealthChecks()
    .AddDbContextCheck<DatabaseContext>();

// Build the app
WebApplication app = builder.Build();

// Create a health check endpoint at /healthz
app.MapHealthChecks("/healthz");

// Bootstrap SMTP Accounts
using (IServiceScope scope = app.Services.CreateScope())
{
    DatabaseContext dbContext = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

    string? smtpAccounts = builder.Configuration["Bootstrap:SMTPAccounts"];

    if (!string.IsNullOrWhiteSpace(smtpAccounts))
    {
        foreach (string account in smtpAccounts.Split('|', StringSplitOptions.RemoveEmptyEntries))// Split multiple accounts
        {
            // Split username:password
            string[] parts = account.Split(':', 2);
            if (parts.Length != 2) continue;

            string username = parts[0];
            string password = parts[1];

            if (!dbContext.SMTPAccount.Any(u => u.Username == username))
            {
                // Hash the password with Argon2id (m=64 MiB, t=3, p=1)
                char[] passwordHash = new char[Argon2id.HashSize];
                Argon2id.ComputeHash(passwordHash, Encoding.UTF8.GetBytes(password), 3, 64 * 1024 * 1024);

                // Create account
                dbContext.SMTPAccount.Add(new SMTPAccount
                {
                    Username = username,
                    Password = new string(passwordHash).TrimEnd('\0'),
                    Description = $"Account {username} bootstrapped from environment variable"
                });

                Log.Debug("Added bootstrap SMTP account {Username}", username);

                await dbContext.SaveChangesAsync();
            }

        }


    }
}

app.UseForwardedHeaders();

// Add these middlewares only if the web UI is enabled.
if (mustMailConfiguration.Web.Enabled)
{
    // Configure the HTTP request pipeline.
    if (!app.Environment.IsDevelopment())
    {
        _ = app.UseExceptionHandler("/Error", true);
        _ = app.UseMigrationsEndPoint();
    }
    app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

    app.UseAuthentication();
    app.UseAuthorization();

    app.UseAntiforgery();

    // Map login and logout endpoint
    app.MapGroup("/authentication").MapLoginAndLogout();
}

// Create folder maildrop if we are storing emails
if (mustMailConfiguration.Mail.StoreMailContent)
{
    // Create maildrop folder
    string maildropFolder = Path.Combine(dataFolder, "maildrop");
    _ = Directory.CreateDirectory(maildropFolder);

    if (app.Logger.IsEnabled(LogLevel.Information))
        app.Logger.LogInformation("Using maildrop folder in data directory: {MaildropPath}", maildropFolder);
}

// Map maildrop endpoints for downloading stored emails and attachments if we are storing emails and the web UI is enabled
if (mustMailConfiguration.Web.Enabled && mustMailConfiguration.Mail.StoreMailContent)
{
    RouteGroupBuilder maildrop = app.MapGroup("/maildrop").RequireAuthorization();

    maildrop.MapGet("/{messageId}.eml", MaildropEndpoints.DownloadEmail);
    maildrop.MapGet("/{messageId}/{fileName}", MaildropEndpoints.DownloadAttachment);

    if (app.Logger.IsEnabled(LogLevel.Information))
        app.Logger.LogInformation("/maildrop web endpoint enabled for eml and attachments download");
}

// Map stats endpoints, authenticated by API key only
if (mustMailConfiguration.Web.Enabled && mustMailConfiguration.Api.Enabled)
{
    app.MapGroup("/api/stats")
        .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = ApiKeyDefaults.AuthenticationScheme })
        .MapGet("", StatsEndpoints.GetStats);

    if (app.Logger.IsEnabled(LogLevel.Information))
        app.Logger.LogInformation("/api/stats endpoint enabled, authenticate via API key");
}

if (mustMailConfiguration.Web.Enabled)
{
    app.MapStaticAssets();
    app.MapRazorComponents<App>()
        .AddInteractiveServerRenderMode();
}

app.Run();