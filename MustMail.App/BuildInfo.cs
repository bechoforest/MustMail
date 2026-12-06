using System.Reflection;

namespace MustMail.App;

// Version, source code and license details for the running build, shown in the web UI, startup log and SMTP greeting
public static class BuildInfo
{
    public const string RepositoryUrl = "https://github.com/bechoforest/MustMail";
    public const string License = "AGPL-3.0";
    public const string ThirdPartyNoticesFile = "THIRD-PARTY-NOTICES.json";

    // Informational version is "<version>+<commit>" when built from a git checkout
    private static readonly string[] _versionParts = (typeof(BuildInfo).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "")
        .Split('+', 2);

    public static readonly string Version = $"v{_versionParts[0]}";
    public static readonly string? Commit = _versionParts.Length == 2 ? _versionParts[1] : null;
    public static readonly string? ShortCommit = Commit?[..Math.Min(7, Commit.Length)];

    // Version with the short commit appended when known, e.g. "v0.6.0 (fb232e0)"
    public static readonly string FullVersion = ShortCommit is null ? Version : $"{Version} ({ShortCommit})";

    // Link to the exact commit that is running, falling back to the main branch
    public static readonly string SourceUrl = $"{RepositoryUrl}/tree/{Commit ?? "main"}";
    public static readonly string LicenseUrl = $"{RepositoryUrl}/blob/{Commit ?? "main"}/LICENSE.txt";
    public static readonly string LicenseExceptionUrl = $"{RepositoryUrl}/blob/{Commit ?? "main"}/LICENSE-EXCEPTION.txt";
    public static readonly string ThirdPartyNoticesUrl = $"{RepositoryUrl}/blob/{Commit ?? "main"}/{ThirdPartyNoticesFile}";

    public static readonly string ThirdPartyNoticesPath = Path.Combine(AppContext.BaseDirectory, ThirdPartyNoticesFile);
}
