using Rookie.Web.Configuration;

namespace Rookie.Tests.Configuration;

public class DotEnvFileTests
{
    [Fact]
    public void Read_ParsesNamesValuesAndSkipsComments()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "# comment\nWebSearch__ApiKey=\"abc=123\"\n\nnot a setting\n");

        var values = DotEnvFile.Read(path);
        File.Delete(path);

        Assert.Equal("abc=123", Assert.Single(values).Value);
        Assert.Equal("abc=123", values["WebSearch:ApiKey"]);
    }

    [Fact]
    public void Read_MissingFile_IsEmpty() => Assert.Empty(DotEnvFile.Read("no-such-file"));
}
