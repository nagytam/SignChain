namespace SignChain.Scenarios.Tests.Support;

public static class Timeouts
{
    // How long a step waits for the page to show something. A healthy page renders well within this,
    // so a longer wait only delays the failure when the app is broken.
    public const float Render = 20_000;
}
