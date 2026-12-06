using Geralt;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Win32;
using Serilog;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MustMail.App;

public static class Helpers
{
    public static string SanitizeFileName(string fileName)
    {
        return Path.GetInvalidFileNameChars()
            .Aggregate(fileName, (current, c) => current.Replace(c, '-'));
    }

    // Will return true if path is not escaped i.e. segment can't escape it via ".."
    public static bool IsPathSegmentSafe(string basePath, string segment)
    {
        string fullBasePath = Path.GetFullPath(basePath);
        string fullPath = Path.GetFullPath(Path.Combine(fullBasePath, segment));

        return fullPath.StartsWith(fullBasePath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public static void ValidateEnvironmentVariables()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__Graph__TenantId")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__Graph__TenantId' must be set.");

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__Graph__ClientId")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__Graph__ClientId' must be set.");

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__Graph__ClientSecret")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__Graph__ClientSecret' must be set.");

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__Mail__NotificationSenderAddress")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__Mail__NotificationSenderAddress' must be set.");

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__Mail__NotificationRecipientAddress")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__Mail__NotificationRecipientAddress' must be set.");
    }

    public static void ValidateOpenIdConnectEnvironmentVariables()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__OpenIdConnect__Authority")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__OpenIdConnect__Authority' must be set.");

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__OpenIdConnect__ClientId")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__OpenIdConnect__ClientId' must be set.");

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MustMail__OpenIdConnect__ClientSecret")))
            throw new InvalidOperationException(
                                                "The environment variable 'MustMail__OpenIdConnect__ClientSecret' must be set.");
    }

    public static void CheckPostQuantumKeyExchange()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // Group policy overrides the local setting
            string[]? eccCurves =
                Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Cryptography\Configuration\SSL\00010002", "EccCurves", null) as string[] ??
                Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Cryptography\Configuration\Local\SSL\00010002", "EccCurves", null) as string[];

            if (eccCurves != null && eccCurves.Contains("x25519_mlkem768", StringComparer.OrdinalIgnoreCase))
            {
                Log.Information("Schannel has post-quantum key exchange enabled");
            }
            else
            {
                Log.Warning(
                            "Schannel does not have post-quantum key exchange enabled, run 'Enable-TlsEccCurve -Name X25519_MLKEM768 -Position 0' as administrator. Requires Windows 11 24H2 or Windows Server 2025");
            }
        }
        else
        {
            long openSslVersion = SafeEvpPKeyHandle.OpenSslVersion;

            // Version is encoded as 0xMNN00PP0
            string openSslVersionString = $"{(openSslVersion >> 28) & 0xF}.{(openSslVersion >> 20) & 0xFF}.{(openSslVersion >> 4) & 0xFF}";

            if (openSslVersion >= 0x30500000L)
            {
                Log.Information("OpenSSL {OpenSslVersion} supports post-quantum key exchange", openSslVersionString);
            }
            else
            {
                Log.Warning(
                            "OpenSSL {OpenSslVersion} does not support post-quantum key exchange, OpenSSL 3.5 or newer is required",
                            openSslVersionString);
            }
        }
    }

    // Geralt loads libsodium lazily on first use, check it can be loaded now so a missing native dependency fails at startup rather than on the first SMTP login
    public static void CheckLibsodium()
    {
        if (NativeLibrary.TryLoad("libsodium", typeof(Argon2id).Assembly, null, out _))
            return;

        throw new InvalidOperationException(RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? "Could not load libsodium. Install the latest Microsoft Visual C++ Redistributable (https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist) and try again."
            : "Could not load libsodium for this platform.");
    }

    public static string ToPlaceholder(string? value)
    {
        return string.IsNullOrEmpty(value) ? string.Empty : new string('•', value.Length);

    }

    public static bool IsOverriddenByEnvironmentVariable(
    IConfiguration configuration,
    string key)
    {
        if (configuration is IConfigurationRoot configurationRoot)
        {
            foreach (var provider in configurationRoot.Providers.Reverse())
            {
                if (provider.TryGet(key, out _))
                {
                    return provider is EnvironmentVariablesConfigurationProvider;
                }
            }
        }


        return false;
    }

}

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        IgnoreReadOnlyProperties = true
    };
}