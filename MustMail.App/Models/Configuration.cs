using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace MustMail.App.Models;

public class Configuration
{
    public string AllowedHosts { get; set; } = "*";
    public string Urls { get; set; } = "http://0.0.0.0:5000";
    public MicrosoftGraphConfiguration Graph { get; private init; } = new();
    public OpenIdConnectConfiguration OpenIdConnect { get; private init; } = new();
    public SmtpConfiguration Smtp { get; init; } = new();
    public MailConfiguration Mail { get; init; } = new();
    public CertificateConfiguration Certificate { get; init; } = new();
    public SerilogConfiguration Serilog { get; init; } = new();
    public WebConfiguration Web { get; init; } = new();
    public ApiConfiguration Api { get; init; } = new();

}

public class MicrosoftGraphConfiguration
{
    public string? TenantId { get; set; }
    public string? ClientId { get; set; }

    [JsonIgnore]
    public string? ClientSecret { get; set; }
    public string AuthorityHost { get; set; } = "https://login.microsoftonline.com/";
    public string Endpoint { get; set; } = "https://graph.microsoft.com";
}

public class OpenIdConnectConfiguration
{
    public string NameClaim { get; set; } = "name";
    public string? Authority { get; set; }
    public string? ClientId { get; set; }

    [JsonIgnore]
    public string? ClientSecret { get; set; }
}

public class SmtpConfiguration
{
    public string Host { get; set; } = "localhost";
    public bool AllowInsecure { get; set; }
    [Range(1, 65535)]
    public int InsecurePort { get; set; } = 25;

    [Range(1, 65535)]
    public int ImplicitTLSPort { get; set; } = 465;
    [Range(1, 65535)]
    public int StartTLSPort { get; set; } = 587;
}

public class MailConfiguration
{
    public bool TrustFrom { get; set; }
    public bool StoreMailContent { get; set; } = true;
    public int MailContentRetentionDays { get; set; } = 30;
    public int MailRetentionDays { get; set; } = 1461;
    public List<string> AllowedSenders { get; set; } = [];
    public List<string> AllowedRecipients { get; set; } = [];
    public bool FooterBranding { get; set; } = true;
    public string? NotificationSenderAddress { get; set; }
    public string? NotificationRecipientAddress { get; set; }
    public bool NotifyUsersOnError { get; set; } = true;

}

public class CertificateConfiguration
{
    public bool Managed { get; set; } = true;
    public string? Format { get; set; }
    public string? PFXPath { get; set; }

    [JsonIgnore]
    public string? Password { get; set; }
    public string? PEMCertPath { get; set; }
    public string? PEMKeyPath { get; set; }
    public string CommonName { get; set; } = "localhost";

}

public class WebConfiguration
{
    public bool Enabled { get; set; } = true;
}

public class ApiConfiguration
{
    public bool Enabled { get; set; } = false;

    [JsonIgnore]
    public string? Key { get; set; }
}

public class SerilogConfiguration
{
    public bool Banner { get; set; } = true;
    public List<string> Using { get; set; } = [];
    public MinimumLevelConfiguration MinimumLevel { get; init; } = new MinimumLevelConfiguration();
    public List<WriteToConfiguration> WriteTo { get; init; } = [];
}

public class MinimumLevelConfiguration
{
    public string Default { get; set; } = "Information";
}

public class WriteToConfiguration
{
    public string Name { get; set; } = "Console";
    public Dictionary<string, object> Args { get; set; } = new()
    {
        ["outputTemplate"] =
           "{Timestamp:O} [{Level:u3}] ({SourceContext}) {Message:lj}{NewLine}{Exception}"
    };
}