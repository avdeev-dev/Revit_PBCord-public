using System.Linq;
using System.Reflection;

namespace PBCord
{
    /// <summary>Версия и время сборки ядра — показываются в заголовках окон.</summary>
    public static class VersionInfo
    {
        public const string Product = "PBCord";

        static readonly Assembly A = typeof(VersionInfo).Assembly;

        public static string Version =>
            A.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? A.GetName().Version.ToString();

        public static string BuildTime =>
            A.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildTime")?.Value ?? "";

        public static string Short => "v" + Version;     // «v2»
        public static string Display => $"v{Version} (сборка {BuildTime})";
        public static string Full => $"{Product} {Display}";
    }
}
