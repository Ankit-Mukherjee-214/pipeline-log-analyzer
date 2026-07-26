using Xunit;

public class PipelineDemoTests
{
    [Fact]
    public void ForceFailure_ToTestAiLogAnalyzer()
    {
        // Intentionally failing assertion to validate AI log analysis pipeline step
        Assert.True(false, "Simulated failure: triggered intentionally to validate AI Log Analyzer step.");
    }
}
