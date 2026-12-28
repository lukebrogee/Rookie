using Rookie.Web.WebSearch;

namespace Rookie.Tests.WebSearch;

public class NameFilterTests
{
    [Theory]
    [InlineData("Rookie app by Alex Rivera", "Rookie app by Alex")]
    [InlineData("ALEX RIVERA github", "ALEX github")]
    [InlineData("Rivera, Alex address", ", Alex address")]
    [InlineData("alex.rivera@example.com", "@example.com")]
    [InlineData("alexrivera profile", "profile")]
    [InlineData("Rivera's chat app", "chat app")]
    [InlineData("Rivera family news", "family news")]
    [InlineData("Alex Jones podcast", "Alex Jones podcast")]
    [InlineData("Riverand dam", "Riverand dam")]
    [InlineData("Bengals score  today", "Bengals score  today")]
    public void Remove_TakesOutOnlyTheLastName(string query, string expected) =>
        Assert.Equal(expected, NameFilter.Remove(query, ["Alex Rivera"]));

    [Fact]
    public void Remove_TakesOutALastNameKnownOnItsOwn() =>
        Assert.Equal("Alex address", NameFilter.Remove("Alex Rivera address", [], ["Rivera"]));

    [Theory]
    [InlineData("")]
    [InlineData("Alex")]
    public void Remove_WithoutALastName_ChangesNothing(string name) =>
        Assert.Equal("Alex Rivera", NameFilter.Remove("Alex Rivera", [name]));
}
