using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Reflection;

namespace RS2Monitor;

internal static class BuildIdentity
{
    static readonly string[] versionParts =
        Application.ProductVersion.Split('+', 2);

    public static string Version => versionParts[0];

    public static string WorkingTreeState { get; } =
        Assembly.GetExecutingAssembly()
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "WorkingTreeState")
            ?.Value ?? "unknown";

    public static string GitRevision
    {
        get
        {
            if (versionParts.Length < 2)
                return "unknown";

            var revision = versionParts[1];

            if (!Regex.IsMatch(revision, @"\A[0-9a-fA-F]{7,64}\z"))
                return "unknown";

            return revision[..7] + (WorkingTreeState switch
            {
                "clean" => "",
                "dirty" => " (dirty)",
                _ => " (state unknown)"
            });
        }
    }
}
