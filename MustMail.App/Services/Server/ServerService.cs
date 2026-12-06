using Microsoft.Extensions.Options;
using Microsoft.Graph;
using MustMail.App.Services.MailProcessing;
using Polly.Registry;
using SmtpServer;
using System.Security.Cryptography.X509Certificates;

namespace MustMail.App.Services.Server;

public partial class ServerService(
    GraphServiceClient graphClient,
    IOptionsMonitor<Configuration> config,
    ILogger<ServerService> logger, IDbContextFactory<DatabaseContext> dbFactory, ILoggerFactory loggerFactory, GraphUserLookupService graphUserLookupService, DeliveryFailureHandler deliveryFailureHandler, RecipientResolver recipientResolver, SenderResolver senderResolver, SmtpAccountAuthorization smtpAccountAuthorization, AttachmentHandler attachmentHandler, MessageStorage messageStorage, ResiliencePipelineProvider<string> resiliencePipelineProvider) : BackgroundService
{
    private SmtpServer.SmtpServer? _smtpServer;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {

        LogSmtpInitializing();

        X509Certificate2 certificate;
        if (config.CurrentValue.Certificate.Format == "PFX")
        {
            LogLoadingCertificate(config.CurrentValue.Certificate.PFXPath!);
            certificate = X509CertificateLoader.LoadPkcs12FromFile(
                                                                                    config.CurrentValue.Certificate.PFXPath!,// Already checked for null earlier
                                                                                    config.CurrentValue.Certificate.Password);
        }
        else if (config.CurrentValue.Certificate.Format == "PEM")
        {
            LogLoadingCertificate(config.CurrentValue.Certificate.PEMCertPath!);
            // Load certificate and private key
            certificate =
                X509Certificate2.CreateFromPemFile(config.CurrentValue.Certificate.PEMCertPath!, config.CurrentValue.Certificate.PEMKeyPath!);
           
        }
        else
        {
            throw new InvalidOperationException(
                "Invalid certificate format specified in configuration. Valid values are 'PFX' and 'PEM'.");
        }


        _ = await graphUserLookupService.FindSenderUserAsync("MustMail__Mail__NotificationSenderAddress", config.CurrentValue.Mail.NotificationSenderAddress!) ?? throw new InvalidOperationException("You must provide a valid Notification Sender Address that exists in your tenant!");
        LogRelayErrorSenderAndRecipient(config.CurrentValue.Mail.NotificationSenderAddress!, config.CurrentValue.Mail.NotificationRecipientAddress!);

        // SMTP Server options
        SmtpServerOptionsBuilder smtpBuilder = new SmtpServerOptionsBuilder()
            .ServerName(config.CurrentValue.Smtp.Host)
            .CustomSmtpGreeting(context => $"220 {context.ServerOptions.ServerName} ESMTP MustMail {BuildInfo.Version} ready, source code: {BuildInfo.SourceUrl}")
            .Endpoint(builder => builder
                          .Port(config.CurrentValue.Smtp.ImplicitTLSPort)
                          .IsSecure(true)
                          .AllowUnsecureAuthentication(false)
                          .AuthenticationRequired()
                          .Certificate(certificate))
            .Endpoint(builder => builder
                          .Port(config.CurrentValue.Smtp.StartTLSPort)
                          .AllowUnsecureAuthentication(false)
                          .AuthenticationRequired()
                          .Certificate(certificate));

        if (config.CurrentValue.Smtp.AllowInsecure)
        {
            _ = smtpBuilder.Endpoint(builder => builder
                                         .Port(config.CurrentValue.Smtp.InsecurePort)
                                         .IsSecure(false));
        }

        ISmtpServerOptions smtpOptions = smtpBuilder.Build();

        // Service provider for SmtpServer pipeline
        SmtpServer.ComponentModel.ServiceProvider emailServiceProvider = new();

        LogRegisteringHandlers();

        // Register message handler
        emailServiceProvider.Add(new MessageHandler(
                                                    loggerFactory.CreateLogger<MessageHandler>(),
                                                    graphClient,
                                                    config,
                                                    recipientResolver,
                                                    deliveryFailureHandler,
                                                    senderResolver,
                                                    smtpAccountAuthorization,
                                                    attachmentHandler,
                                                    messageStorage,
                                                    resiliencePipelineProvider.GetPipeline("graph-send")
                                                   ));

        // Register user authenticator 
        emailServiceProvider.Add(new UserAuthenticator(loggerFactory.CreateLogger<UserAuthenticator>(), dbFactory));

        _smtpServer = new SmtpServer.SmtpServer(smtpOptions, emailServiceProvider);

        List<int> ports =
        [
            config.CurrentValue.Smtp.ImplicitTLSPort,
            config.CurrentValue.Smtp.StartTLSPort
        ];

        if (config.CurrentValue.Smtp.AllowInsecure)
        {
            ports.Add(config.CurrentValue.Smtp.InsecurePort);
        }

        LogSmtpStarted(config.CurrentValue.Smtp.Host, ports);

        await _smtpServer.StartAsync(stoppingToken);


    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        LogSmtpStopping();

        await base.StopAsync(cancellationToken);

        LogSmtpStopped();
    }

    // 1000s = ServerService
    [LoggerMessage(
                      EventId = 1001,
                      Level = LogLevel.Information,
                      Message = "Initializing SMTP server")]
    private partial void LogSmtpInitializing();

    [LoggerMessage(
                      EventId = 1003,
                      Level = LogLevel.Debug,
                      Message = "Loading TLS certificate from {Path}")]
    private partial void LogLoadingCertificate(string path);

    [LoggerMessage(
                    EventId = 1004,
                    Level = LogLevel.Debug,
                    Message = "Using {Sender} to send MustMail / relay errors to {Recipient} and users (if enabled)")]
    private partial void LogRelayErrorSenderAndRecipient(string sender, string recipient);

    [LoggerMessage(
                      EventId = 1005,
                      Level = LogLevel.Debug,
                      Message = "Registering SMTP pipeline handlers")]
    private partial void LogRegisteringHandlers();

    [LoggerMessage(
                      EventId = 1006,
                      Level = LogLevel.Information,
                      Message = "SMTP server started on {Host} (ports: {Ports})")]
    private partial void LogSmtpStarted(string host, IEnumerable<int> ports);

    [LoggerMessage(
                      EventId = 1007,
                      Level = LogLevel.Information,
                      Message = "Stopping SMTP server")]
    private partial void LogSmtpStopping();

    [LoggerMessage(
                      EventId = 1008,
                      Level = LogLevel.Information,
                      Message = "SMTP server stopped")]
    private partial void LogSmtpStopped();
}