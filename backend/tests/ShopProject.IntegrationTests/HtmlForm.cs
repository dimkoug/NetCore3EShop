using System.Net;
using System.Text.RegularExpressions;

namespace ShopProject.IntegrationTests;

/// <summary>Reads what a browser would send if a visitor pressed "Save" on an untouched edit form.</summary>
internal static partial class HtmlForm
{
    public static List<KeyValuePair<string, string>> Fields(string html)
    {
        // The layout has a logout form too; the edit form is the one with an Id field.
        html = Forms().Matches(html).Select(m => m.Value).Single(f => f.Contains("name=\"Id\""));
        var fields = new List<KeyValuePair<string, string>>();

        foreach (Match input in Inputs().Matches(html))
        {
            var name = Attribute(input.Value, "name");
            var type = Attribute(input.Value, "type");
            if (name is null || type is "submit" or "file") continue;
            if (type == "checkbox" && !input.Value.Contains("checked")) continue;
            fields.Add(new(name, Attribute(input.Value, "value") ?? ""));
        }

        foreach (Match area in TextAreas().Matches(html))
            fields.Add(new(Attribute(area.Groups[1].Value, "name")!, WebUtility.HtmlDecode(area.Groups[2].Value).Trim()));

        foreach (Match select in Selects().Matches(html))
            foreach (Match option in Options().Matches(select.Groups[2].Value))
                if (option.Value.Contains("selected"))
                    fields.Add(new(Attribute(select.Groups[1].Value, "name")!, Attribute(option.Value, "value")!));

        return fields;
    }

    private static string? Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, $"\\b{name}=\"([^\"]*)\"");
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    [GeneratedRegex("<form.*?</form>", RegexOptions.Singleline)] private static partial Regex Forms();
    [GeneratedRegex("<input[^>]*>")] private static partial Regex Inputs();
    [GeneratedRegex("<textarea([^>]*)>(.*?)</textarea>", RegexOptions.Singleline)] private static partial Regex TextAreas();
    [GeneratedRegex("<select([^>]*)>(.*?)</select>", RegexOptions.Singleline)] private static partial Regex Selects();
    [GeneratedRegex("<option[^>]*>")] private static partial Regex Options();
}
