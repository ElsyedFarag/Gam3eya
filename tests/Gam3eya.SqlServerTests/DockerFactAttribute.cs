using Xunit;

namespace Gam3eya.SqlServerTests;

/// <summary>Single place that decides "can/should these tests run?" - used by both the attribute and the fixture.</summary>
internal static class DockerGate
{
    public static bool Available =>
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOCKER_HOST"))
        || File.Exists("/var/run/docker.sock")
        || (OperatingSystem.IsWindows() && File.Exists(@"\\.\pipe\docker_engine"));

    /// <summary>CI sets GAM3EYA_REQUIRE_DOCKER=1 so a broken runner FAILS instead of silently skipping everything.</summary>
    public static bool Required => Environment.GetEnvironmentVariable("GAM3EYA_REQUIRE_DOCKER") == "1";

    public static bool ShouldSkip => !Available && !Required;
}

/// <summary>[Fact] that is skipped (not failed) when no Docker daemon looks reachable.</summary>
public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        if (DockerGate.ShouldSkip)
        {
            Skip = "Docker is not available (set DOCKER_HOST or start Docker). Set GAM3EYA_REQUIRE_DOCKER=1 to fail instead of skip.";
        }
    }
}
