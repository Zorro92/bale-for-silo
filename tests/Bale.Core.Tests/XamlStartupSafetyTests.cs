using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Bale.Core.Tests;

/// <summary>
/// Static guards for UWP XAML startup and resource integrity that CI's Windows build cannot catch
/// because it cannot launch the Xbox app. Covers the 2026-12-01 startup crash (0.2.856/0.2.858:
/// accessing Application.Resources in App() threw E_UNEXPECTED 0x8000FFFF before OnLaunched),
/// Skyline resource load order, Setter/attribute token type compatibility, and C# resource casts.
/// </summary>
public sealed class XamlStartupSafetyTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string XboxXamlRoot = Path.Combine(AppContext.BaseDirectory, "xbox-xaml");
    private static readonly string XboxSrcRoot = Path.Combine(AppContext.BaseDirectory, "xbox-src");

    private static readonly Regex ResourceMarkupRegex = new(
        @"\{(StaticResource|ThemeResource)\s+([^}\s]+)\}",
        RegexOptions.Compiled);

    private static readonly Regex CSharpResourceCastRegex = new(
        @"\((?<type>[A-Za-z0-9_.]+)\)\s*(?:Application\.Current\.)?Resources\[""(?<key>[^""]+)""\]",
        RegexOptions.Compiled);

    private static readonly Regex PreviewOverrideRegex = new(
        @"Override\(""(?<key>[^""]+)"",\s*(?<expr>[^;]+?)\);",
        RegexOptions.Compiled);

    private static readonly Dictionary<string, string> PropertyExpectedType = new(StringComparer.Ordinal)
    {
        ["Margin"] = "Thickness",
        ["Padding"] = "Thickness",
        ["BorderThickness"] = "Thickness",
        ["services:RailLayout.ContentInset"] = "Thickness",
        ["CornerRadius"] = "CornerRadius",
        ["Spacing"] = "Double",
        ["FontSize"] = "Double",
        ["LineHeight"] = "Double",
        ["MinWidth"] = "Double",
        ["MinHeight"] = "Double",
        ["MaxWidth"] = "Double",
        ["MaxHeight"] = "Double",
        ["services:RailLayout.CardWidth"] = "Double",
        ["services:RailLayout.CardHeight"] = "Double",
    };

    [Fact]
    public void AppConstructorNeverAccessesApplicationResourcesAndPreviewRunsInOnLaunched()
    {
        // In UWP, App.InitializeComponent() does not load App.xaml; evaluating Application.Resources
        // inside App() throws E_UNEXPECTED (0x8000FFFF) before UnhandledException or OnLaunched runs.
        var appSource = File.ReadAllText(Path.Combine(XboxSrcRoot, "App.xaml.cs"));
        var ctorBody = ExtractMethodBody(appSource, "public App()");
        var onLaunchedStart = appSource.IndexOf("protected override void OnLaunched(", StringComparison.Ordinal);
        Assert.True(onLaunchedStart > 0);

        Assert.DoesNotMatch(@"\bResources\b", ctorBody);
        Assert.DoesNotContain("DebugLayoutPreview.ApplySaved", ctorBody);

        var onLaunched = appSource[onLaunchedStart..];
        var applyAt = onLaunched.IndexOf("DebugLayoutPreview.ApplySaved(() => Resources);", StringComparison.Ordinal);
        var navigateAt = onLaunched.IndexOf("frame.Navigate(typeof(MainPage)", StringComparison.Ordinal);
        Assert.True(applyAt >= 0, "OnLaunched must apply saved layout previews via a lazy Resources getter.");
        Assert.True(navigateAt > applyAt, "Layout previews must apply before the first page opens.");

        var previewSource = File.ReadAllText(Path.Combine(XboxSrcRoot, "Services", "DebugLayoutPreview.cs"));
        var guardAt = previewSource.IndexOf("if (_activeMargin is not (\"tvos\" or \"48\") && _activeOffset != \"28\")", StringComparison.Ordinal);
        var getResourcesAt = previewSource.IndexOf("var resources = getResources();", StringComparison.Ordinal);
        Assert.True(guardAt >= 0 && getResourcesAt > guardAt,
            "DebugLayoutPreview.ApplySaved must return before reading Application.Resources when nothing is saved.");
        Assert.Contains("resources.MergedDictionaries.Count > 0", previewSource);
    }

    [Fact]
    public void SkylineThemeDefinesEveryResourceBeforeUseWithNoDuplicates()
    {
        var skyline = XDocument.Load(Path.Combine(XboxXamlRoot, "Themes", "Skyline.xaml"));
        var defined = new Dictionary<string, string>(StringComparer.Ordinal);
        var errors = new List<string>();

        foreach (var entry in skyline.Root!.Elements())
        {
            var entryKey = (string?)entry.Attribute(Xaml + "Key");
            var entryType = entry.Name.LocalName;

            foreach (var element in entry.DescendantsAndSelf())
            {
                foreach (var attr in element.Attributes())
                {
                    foreach (Match match in ResourceMarkupRegex.Matches(attr.Value))
                    {
                        var kind = match.Groups[1].Value;
                        var refKey = match.Groups[2].Value;
                        if (!defined.ContainsKey(refKey))
                        {
                            errors.Add($"Skyline.xaml: {entryKey ?? entryType} ({element.Name.LocalName}.{attr.Name.LocalName}) references {{{kind} {refKey}}} before it is defined.");
                        }
                    }
                }
            }

            if (entryKey is not null)
            {
                if (!defined.TryAdd(entryKey, entryType))
                {
                    errors.Add($"Skyline.xaml: duplicate x:Key '{entryKey}' ({entryType}, previously {defined[entryKey]}).");
                }
            }
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public void EveryXboxXamlFileResolvesEveryResourceReferenceWithCompatibleType()
    {
        var skylineTypes = LoadSkylineResourceTypes();
        var xamlFiles = Directory.GetFiles(XboxXamlRoot, "*.xaml", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        Assert.NotEmpty(xamlFiles);

        var errors = new List<string>();
        foreach (var file in xamlFiles)
        {
            var rel = Path.GetRelativePath(XboxXamlRoot, file).Replace('\\', '/');
            var doc = XDocument.Load(file);
            var localTypes = new Dictionary<string, string>(StringComparer.Ordinal);

            // Walk in document order so page-local resources must also be declared before use.
            foreach (var element in doc.Root!.DescendantsAndSelf())
            {
                var tag = element.Name.LocalName;
                if (tag == "Setter")
                {
                    var prop = (string?)element.Attribute("Property") ?? string.Empty;
                    var val = (string?)element.Attribute("Value") ?? string.Empty;
                    CheckMarkupReferences(rel, tag, prop, val, skylineTypes, localTypes, errors, isGridDefinition: false);
                }
                else
                {
                    var isGridDef = tag is "RowDefinition" or "ColumnDefinition";
                    foreach (var attr in element.Attributes())
                    {
                        CheckMarkupReferences(rel, tag, attr.Name.LocalName, attr.Value, skylineTypes, localTypes, errors, isGridDef);
                    }
                }

                var key = (string?)element.Attribute(Xaml + "Key");
                if (key is not null && !string.Equals(rel, "Themes/Skyline.xaml", StringComparison.Ordinal))
                {
                    localTypes[key] = tag;
                }
            }
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public void CSharpResourceCastsAndLayoutPreviewOverridesMatchSkylineResourceTypes()
    {
        var skylineTypes = LoadSkylineResourceTypes();
        var csFiles = Directory.GetFiles(XboxSrcRoot, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        Assert.NotEmpty(csFiles);

        var errors = new List<string>();
        foreach (var file in csFiles)
        {
            var rel = Path.GetRelativePath(XboxSrcRoot, file).Replace('\\', '/');
            var text = File.ReadAllText(file);

            foreach (Match match in CSharpResourceCastRegex.Matches(text))
            {
                var castType = match.Groups["type"].Value.Split('.').Last();
                var key = match.Groups["key"].Value;
                if (!skylineTypes.TryGetValue(key, out var xamlType))
                {
                    errors.Add($"{rel}: Resources[\"{key}\"] not found in Themes/Skyline.xaml.");
                    continue;
                }

                if (!IsCompatibleCSharpCast(castType, xamlType))
                {
                    errors.Add($"{rel}: ({castType})Resources[\"{key}\"] does not match Skyline.xaml type {xamlType}.");
                }
            }
        }

        var previewSource = File.ReadAllText(Path.Combine(XboxSrcRoot, "Services", "DebugLayoutPreview.cs"));
        var overrideMatches = PreviewOverrideRegex.Matches(previewSource);
        Assert.NotEmpty(overrideMatches);
        foreach (Match match in overrideMatches)
        {
            var key = match.Groups["key"].Value;
            var expr = match.Groups["expr"].Value.Trim();
            if (!skylineTypes.TryGetValue(key, out var xamlType))
            {
                errors.Add($"DebugLayoutPreview.cs: Override(\"{key}\", ...) does not match any key in Themes/Skyline.xaml.");
                continue;
            }

            var expected = expr.StartsWith("new Thickness(", StringComparison.Ordinal) ? "Thickness" : "Double";
            if (!string.Equals(xamlType, expected, StringComparison.Ordinal))
            {
                errors.Add($"DebugLayoutPreview.cs: Override(\"{key}\", {expr}) writes {expected} but Skyline.xaml defines {xamlType}.");
            }
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    private static Dictionary<string, string> LoadSkylineResourceTypes()
    {
        var skyline = XDocument.Load(Path.Combine(XboxXamlRoot, "Themes", "Skyline.xaml"));
        var types = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in skyline.Root!.Elements())
        {
            var key = (string?)entry.Attribute(Xaml + "Key");
            if (key is not null)
            {
                types[key] = entry.Name.LocalName;
            }
        }

        return types;
    }

    private static void CheckMarkupReferences(
        string rel,
        string elementTag,
        string propertyName,
        string value,
        IReadOnlyDictionary<string, string> skylineTypes,
        IReadOnlyDictionary<string, string> localTypes,
        List<string> errors,
        bool isGridDefinition)
    {
        foreach (Match match in ResourceMarkupRegex.Matches(value))
        {
            var kind = match.Groups[1].Value;
            var key = match.Groups[2].Value;
            if (!localTypes.TryGetValue(key, out var resourceType) && !skylineTypes.TryGetValue(key, out resourceType))
            {
                errors.Add($"{rel}: {elementTag}.{propertyName} references missing {{{kind} {key}}}.");
                continue;
            }

            string? expectedType = null;
            if (propertyName is "Width" or "Height")
            {
                expectedType = isGridDefinition ? "GridLength" : "Double";
            }
            else
            {
                PropertyExpectedType.TryGetValue(propertyName, out expectedType);
            }

            if (expectedType is not null && !string.Equals(resourceType, expectedType, StringComparison.Ordinal))
            {
                errors.Add($"{rel}: {elementTag}.{propertyName} expects {expectedType} but {{{kind} {key}}} is {resourceType}.");
            }
        }
    }

    private static string ExtractMethodBody(string source, string signature)
    {
        var start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, signature);
        var openBrace = source.IndexOf('{', start + signature.Length);
        Assert.True(openBrace > start);
        var depth = 0;
        for (var i = openBrace; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}' && --depth == 0)
                return source[openBrace..(i + 1)];
        }

        throw new InvalidOperationException($"Unclosed method body for {signature}");
    }

    private static bool IsCompatibleCSharpCast(string castType, string xamlType) => castType switch
    {
        "Brush" => xamlType is "SolidColorBrush" or "LinearGradientBrush" or "ImageBrush" or "AcrylicBrush",
        "double" => xamlType == "Double",
        _ => string.Equals(castType, xamlType, StringComparison.Ordinal),
    };
}
