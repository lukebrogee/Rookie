using Rookie.Web.Conversations;

namespace Rookie.Tests.Conversations;

public class SystemPromptTests
{
    private static string Build(bool canSearch, bool searchTurnedOff = false) => SystemPrompt.Build(
        new AssistantOptions { Instructions = "You are Rookie." },
        DateTimeOffset.UnixEpoch,
        canSearch,
        searchTurnedOff: searchTurnedOff);

    [Theory]
    [InlineData(12, "Monday, December 28, 2026, and the time is about 10:00 AM Eastern Standard Time.")]
    [InlineData(7, "Tuesday, July 28, 2026, and the time is about 11:00 AM Eastern Daylight Time.")]
    public void GivesTheLocalDateTimeAndZone(int month, string expected)
    {
        var prompt = SystemPrompt.Build(
            new AssistantOptions { TimeZone = "America/New_York" },
            new DateTimeOffset(2026, month, 28, 15, 5, 0, TimeSpan.Zero),
            canSearch: false);

        Assert.Contains(expected, prompt);
    }

    [Theory]
    [InlineData(14, "3:00 AM")]
    [InlineData(15, "3:15 AM")]
    [InlineData(59, "3:45 AM")]
    public void RoundsTheTimeDownToTheQuarterHour(int minute, string expected)
    {
        var prompt = SystemPrompt.Build(
            new AssistantOptions { TimeZone = "America/New_York" },
            new DateTimeOffset(2026, 12, 28, 8, minute, 0, TimeSpan.Zero),
            canSearch: false);

        Assert.Contains($"about {expected} Eastern", prompt);
    }

    [Fact]
    public void StartsWithTheInstructions() => Assert.StartsWith("You are Rookie.\n", Build(canSearch: true));

    [Fact]
    public void SearchTurnedOff_SuggestsTurningItOn() =>
        Assert.Contains("suggest turning search on", Build(canSearch: false, searchTurnedOff: true));

    [Fact]
    public void NoSearchService_DoesNotMentionTheButton() =>
        Assert.DoesNotContain("turning search on", Build(canSearch: false));

    [Fact]
    public void InstructionsFile_IsCopiedWithTheApp() =>
        Assert.StartsWith(
            "You are Rookie",
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Instructions", "rookie.md")));
}
