using System.Text;
using System.Text.RegularExpressions;

var root = @"D:\novolis\novolis-maui\src\Novolis.Maui.Map";
var mainPath = Path.Combine(root, "MapView.cs");
var partials = new[]
{
    "MapView.Paint.cs",
    "MapView.Tiles.cs",
    "MapView.Gestures.cs",
};

const string ClassMarker = "partial class MapView";

static HashSet<string> CollectUsings(string text)
{
    var set = new HashSet<string>(StringComparer.Ordinal);
    foreach (Match m in Regex.Matches(text, @"^using [^;]+;", RegexOptions.Multiline))
        set.Add(m.Value.Trim());
    return set;
}

static string ExtractClassBody(string text)
{
    var idx = text.IndexOf(ClassMarker, StringComparison.Ordinal);
    if (idx < 0)
        throw new InvalidOperationException($"MapView class not found in {text.Length} chars.");
    idx = text.IndexOf('{', idx);
    if (idx < 0)
        throw new InvalidOperationException("Opening brace not found.");
    var depth = 0;
    var start = idx + 1;
    for (var i = idx; i < text.Length; i++)
    {
        if (text[i] == '{') depth++;
        else if (text[i] == '}')
        {
            depth--;
            if (depth == 0)
                return text[start..i].Trim();
        }
    }

    throw new InvalidOperationException("Unbalanced braces.");
}

var mainText = File.ReadAllText(mainPath);
var allUsings = CollectUsings(mainText);
foreach (var partial in partials)
{
  foreach (var u in CollectUsings(File.ReadAllText(Path.Combine(root, partial))))
    allUsings.Add(u);
}

var bodies = new StringBuilder();
bodies.AppendLine(ExtractClassBody(mainText));
foreach (var partial in partials)
    bodies.AppendLine().AppendLine(ExtractClassBody(File.ReadAllText(Path.Combine(root, partial))));

var nsMatch = Regex.Match(mainText, @"namespace [^;]+;");
var ns = nsMatch.Success ? nsMatch.Value : "namespace Novolis.Maui.Map;";

var inheritanceMatch = Regex.Match(mainText, @"partial class MapView\s*:\s*([^{]+)");
var inherits = inheritanceMatch.Success
    ? inheritanceMatch.Groups[1].Value.Trim()
    : "GraphicsView, IDrawable";

var sb = new StringBuilder();
foreach (var u in allUsings.OrderBy(static x => x, StringComparer.Ordinal))
    sb.AppendLine(u);
sb.AppendLine();
sb.AppendLine(ns);
sb.AppendLine();
sb.AppendLine("/// <summary>");
sb.AppendLine("/// Provider-neutral MAUI map view with raster tiles, geographic overlays,");
sb.AppendLine("/// selection, pan, pinch, and inertial movement.");
sb.AppendLine("/// </summary>");
sb.AppendLine($"public sealed class MapView : {inherits}");
sb.AppendLine("{");
sb.AppendLine(bodies.ToString());
sb.AppendLine("}");

File.WriteAllText(mainPath, sb.ToString(), new UTF8Encoding(false));
foreach (var partial in partials)
    File.Delete(Path.Combine(root, partial));

Console.WriteLine("Merged MapView; deleted partial files.");