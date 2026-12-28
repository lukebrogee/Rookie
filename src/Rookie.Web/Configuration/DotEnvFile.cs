namespace Rookie.Web.Configuration;

/// <summary>Reads NAME=value lines from a .env file, so secrets stay out of appsettings.json.</summary>
public static class DotEnvFile
{
    /// <summary>Returns settings keys; "__" in a name becomes ":" as with environment variables.</summary>
    public static Dictionary<string, string?> Read(string path)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path))
        {
            return values;
        }

        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            var equals = line.IndexOf('=');
            if (line.StartsWith('#') || equals <= 0)
            {
                continue;
            }

            var value = line[(equals + 1)..].Trim();
            if (value.Length >= 2 && value[0] == value[^1] && value[0] is '"' or '\'')
            {
                value = value[1..^1];
            }

            values[line[..equals].Trim().Replace("__", ":")] = value;
        }

        return values;
    }
}
