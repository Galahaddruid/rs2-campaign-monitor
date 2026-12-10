using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using static RS2Monitor.TestAssert;

namespace RS2Monitor;

internal static class BuildIdentityTests
{
    public static void Run()
    {
        // Build identity must agree with the published assembly metadata.
        var identityAssembly = typeof(BuildIdentity).Assembly;
        Check(Assembly.GetEntryAssembly() == identityAssembly);

        var informationalVersion = identityAssembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            ?? throw new Exception("Missing informational version");
        Check(!string.IsNullOrEmpty(informationalVersion));
        Check(informationalVersion == FileVersionInfo.GetVersionInfo(identityAssembly.Location).ProductVersion);

        var identityParts = informationalVersion.Split('+', 2);
        Check(BuildIdentity.Version == identityParts[0]);

        var expectedTreeState = identityAssembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "WorkingTreeState")
            ?.Value ?? "unknown";
        Check(BuildIdentity.WorkingTreeState == expectedTreeState);

        var expectedRevision = "unknown";
        if (identityParts.Length == 2 &&
            Regex.IsMatch(identityParts[1], @"\A[0-9a-fA-F]{7,64}\z"))
        {
            expectedRevision = identityParts[1][..7] +
                (expectedTreeState switch
                {
                    "clean" => "",
                    "dirty" => " (dirty)",
                    _ => " (state unknown)"
                });
        }
        Check(BuildIdentity.GitRevision == expectedRevision);
    }
}
