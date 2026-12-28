using System.Text.RegularExpressions;

namespace Rookie.Web.WebSearch;

/// <summary>Takes the user's last name out of a search query before it leaves the server.</summary>
public static partial class NameFilter
{
    /// <summary>
    /// Removes each last name as a whole word, and a first and last name written as one, as in an email address.
    /// First names stay.
    /// </summary>
    /// <param name="fullNames">A name of one word is taken to be a first name, so nothing is removed for it.</param>
    /// <param name="lastNames">Last names known without a first name.</param>
    public static string Remove(string query, IEnumerable<string> fullNames, IEnumerable<string>? lastNames = null)
    {
        var result = query;
        var surnames = new List<string>(lastNames ?? []);
        foreach (var fullName in fullNames)
        {
            var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            var first = Regex.Escape(parts[0]);
            var last = Regex.Escape(parts[^1]);
            result = RemoveWord(result, $"{first}[._-]?{last}");
            result = RemoveWord(result, $"{last}[._-]?{first}");
            surnames.Add(parts[^1]);
        }

        // A single letter is an initial, and would match unrelated words.
        foreach (var surname in surnames.Where(s => s.Length > 1))
        {
            result = RemoveWord(result, Regex.Escape(surname));
        }

        return result == query ? query : Spaces().Replace(result, " ").Trim();
    }

    /// <summary>Removes whole words only, along with a possessive "'s".</summary>
    private static string RemoveWord(string text, string pattern) =>
        Regex.Replace(text, $@"(?<!\p{{L}}){pattern}(['’]s)?(?!\p{{L}})", "", RegexOptions.IgnoreCase);

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();
}
