namespace KeyComboOverlay.SmokeTests;

/// <summary>
/// Smoke tests need a real, unlocked desktop. On CI servers (CI=true, which GitHub Actions sets) they
/// are skipped unless KEYCOMBO_SMOKE=1 says the machine has an interactive desktop to use.
/// </summary>
internal static class SmokeEnvironment
{
    public static string? SkipReason =>
        Environment.GetEnvironmentVariable("KEYCOMBO_SMOKE") == "1" ? null
        : !Environment.UserInteractive ? "Smoke tests need an interactive desktop."
        : string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase)
            ? "Smoke tests are skipped on CI; set KEYCOMBO_SMOKE=1 to run them."
            : null;
}

public sealed class SmokeFactAttribute : FactAttribute
{
    public SmokeFactAttribute() => Skip = SmokeEnvironment.SkipReason;
}

public sealed class SmokeTheoryAttribute : TheoryAttribute
{
    public SmokeTheoryAttribute() => Skip = SmokeEnvironment.SkipReason;
}
