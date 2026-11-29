// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Globalization;
using System.Text;
using System.Text.Json;
using DemaConsulting.CanvasPilot.KnowledgeSubsystem;

namespace DemaConsulting.CanvasPilot.StyleSubsystem;

/// <summary>
///     Describes the tool <c>style_save</c>, with which an assistant creates a style kit or updates one, after the user has
///     seen what the kit will hold and has confirmed it.
/// </summary>
/// <remarks>
///     <para>
///         The assistant reads the brand material (logos, color images, documents, existing pictures) with the sight of its
///         model and sends the result as the values of a kit. The tool checks the kit with the rules of the files of a kit,
///         asks the user to confirm a summary of it, and only then writes it with the catalog, where the Style Kits window
///         would put it: the project or the kits of the user. A kit that comes with the program or that a team shares is
///         never changed; the tool answers with how to make a copy first. After a kit is saved the user is asked whether the
///         project should use it.
///     </para>
///     <para>
///         The function never throws and waits for the user, so it must be called from the thread of the assistant and
///         never from the thread of the user interface. The confirmation is a function so that the unit does not depend on
///         a window.
///     </para>
/// </remarks>
public static class StyleKitSaveTool
{
    /// <summary>
    ///     The name of the tool.
    /// </summary>
    public const string ToolName = "style_save";

    /// <summary>
    ///     What <c>style_save</c> is for and how to call it.
    /// </summary>
    internal const string Description =
        "Creates a style kit, or updates one, from brand material that you have read (logos, color images, documents, pictures) "
        + "or from the user's description. Call it ONLY when the user has asked you to create or change a style kit; never to prepare "
        + "for another task. If the project has no kit and brand material is attached, offer to make one and wait for a yes. The user is shown the colors, fonts, and sizes and must confirm before anything is saved. "
        + "To create, give name and palette (background, text, and primary are required; colors are #RRGGBB). To update, give id "
        + "of a kit of the project or of the user and only the parts to change; palette entries are merged, other lists are replaced. "
        + "A built-in or shared kit cannot be changed: call again with basedOn set to its id and a name to save a changed copy. "
        + "target is project (default) or user, for a new kit. After saving, the user is asked whether the project should use the kit.";

    /// <summary>
    ///     The JSON Schema of the arguments.
    /// </summary>
    internal const string ParametersSchema =
        """
        {"type":"object","properties":{"id":{"type":"string","description":"Id of an existing kit to update."},"basedOn":{"type":"string","description":"Id of a kit to copy and change, for a built-in or shared kit."},"name":{"type":"string"},"description":{"type":"string"},"target":{"type":"string","enum":["project","user"]},"palette":{"type":"object","description":"Role to #RRGGBB, such as background, text, primary, secondary, accent.","additionalProperties":{"type":"string"}},"fonts":{"type":"object","properties":{"heading":{"type":"string"},"body":{"type":"string"},"monospace":{"type":"string"}},"additionalProperties":false},"strokeWidth":{"type":"number"},"cornerRadius":{"type":"number"},"spacing":{"type":"number"},"notes":{"type":"string","description":"Written advice about using the style."},"do":{"type":"array","items":{"type":"string"}},"dont":{"type":"array","items":{"type":"string"}},"sizePresets":{"type":"array","items":{"type":"object","properties":{"name":{"type":"string"},"width":{"type":"integer"},"height":{"type":"integer"},"dpi":{"type":"number"},"transparent":{"type":"boolean"}},"required":["name"],"additionalProperties":false}}},"additionalProperties":false}
        """;

    /// <summary>
    ///     Creates the tool.
    /// </summary>
    /// <param name="catalog">Finds and writes the kits.</param>
    /// <param name="active">Says which kit the open project uses, and changes it.</param>
    /// <param name="confirm">Asks the user to confirm: takes the title, the message, and the label of the button that confirms, and gives <see langword="true" /> when the user confirmed.</param>
    /// <returns>The tool.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
    public static KnowledgeTool Create(IStyleKitCatalog catalog, IActiveStyle active, Func<string, string, string, Task<bool>> confirm)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(active);
        ArgumentNullException.ThrowIfNull(confirm);

        return new KnowledgeTool(ToolName, Description, ParametersSchema, json => Answer(json, catalog, active, confirm));
    }

    /// <summary>
    ///     Answers a call; never throws.
    /// </summary>
    /// <param name="argumentsJson">The arguments as a JSON text.</param>
    /// <param name="catalog">Finds and writes the kits.</param>
    /// <param name="active">Says which kit the project uses.</param>
    /// <param name="confirm">Asks the user to confirm.</param>
    /// <returns>The answer.</returns>
    private static string Answer(string? argumentsJson, IStyleKitCatalog catalog, IActiveStyle active, Func<string, string, string, Task<bool>> confirm)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                return $"Error: call {ToolName} with name and palette to create a kit, or with id and the parts to change.";
            }

            using var document = JsonDocument.Parse(argumentsJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return "Error: the arguments must be a JSON object.";
            }

            var plan = Plan(root, catalog, out var error);
            if (plan is null)
            {
                return error;
            }

            var issues = StyleKitSerializer.Validate(plan.Kit);
            if (issues.Any(i => i.IsError))
            {
                return "Error: the kit is not valid: " + string.Join(" ", issues.Where(i => i.IsError).Select(i => i.ToString())) + " Fix these and call again.";
            }

            var where = plan.Target == StyleKitLocation.Project ? "this project" : "your kits (My kits)";
            var verb = plan.Existing is null ? "Create" : "Update";
            var message = $"{verb} the style kit '{plan.Kit.Name}' in {where}?\n\n{Summarize(plan.Kit)}";
            if (!Ask(confirm, $"{verb} Style Kit", message, "Save"))
            {
                return "The user did not confirm, so nothing was saved. Ask what to change and call again.";
            }

            var saved = Write(plan, catalog);
            var answer = $"Saved the style kit '{saved.Kit.Name}' (id {saved.Kit.Id}) in {where}.";
            if (string.Equals(active.ActiveId, saved.Kit.Id, StringComparison.Ordinal))
            {
                return answer + " The project already uses it.";
            }

            if (!Ask(confirm, "Use Style Kit", $"Use '{saved.Kit.Name}' as the style of this project?", "Use it"))
            {
                return answer + " The user chose not to use it for this project.";
            }

            try
            {
                Task.Run(() => active.SetActiveAsync(saved.Kit.Id)).GetAwaiter().GetResult();
                return answer + " The project now uses it.";
            }
            catch (InvalidOperationException ex)
            {
                return answer + $" It could not be set as the style of the project: {ex.Message}";
            }
        }
        catch (JsonException)
        {
            return "Error: the arguments are not valid JSON.";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return $"Error: the kit could not be saved: {ex.Message}";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return $"Error: the tool could not answer ({ex.GetType().Name}).";
        }
    }

    /// <summary>
    ///     Asks the user and waits for the answer.
    /// </summary>
    /// <param name="confirm">Asks the user.</param>
    /// <param name="title">The title.</param>
    /// <param name="message">The question.</param>
    /// <param name="button">The label of the button that confirms.</param>
    /// <returns><see langword="true" /> when the user confirmed.</returns>
    private static bool Ask(Func<string, string, string, Task<bool>> confirm, string title, string message, string button) =>
        Task.Run(() => confirm(title, message, button)).GetAwaiter().GetResult();

    /// <summary>
    ///     Writes the kit.
    /// </summary>
    /// <param name="plan">What to write.</param>
    /// <param name="catalog">Writes the kit.</param>
    /// <returns>The entry that was saved.</returns>
    private static StyleKitEntry Write(SavePlan plan, IStyleKitCatalog catalog)
    {
        if (plan.CopyFrom is not { } source)
        {
            return catalog.Save(plan.Kit, plan.Target);
        }

        // A copy of a read-only kit has its own id and keeps the example files of the original
        var copy = catalog.Duplicate(source, plan.Kit.Name, plan.Target);
        return catalog.Save(plan.Kit with { Id = copy.Kit.Id, Examples = copy.Kit.Examples }, plan.Target);
    }

    /// <summary>
    ///     Works out the kit to save from the arguments.
    /// </summary>
    /// <param name="root">The arguments.</param>
    /// <param name="catalog">Finds the kits.</param>
    /// <param name="error">The message to answer when the arguments cannot be used.</param>
    /// <returns>The plan, or <see langword="null" /> when the arguments cannot be used.</returns>
    private static SavePlan? Plan(JsonElement root, IStyleKitCatalog catalog, out string error)
    {
        error = string.Empty;
        StyleKitEntry? existing = null;
        StyleKitEntry? copyFrom = null;
        var target = StyleKitLocation.Project;
        if (Text(root, "id") is { } id)
        {
            existing = catalog.Resolve(id);
            if (existing is null)
            {
                error = $"Error: no style kit has the id '{Clip(id)}'. To create a kit, leave id out and give name and palette.";
                return null;
            }

            if (existing.IsReadOnly)
            {
                error = $"Error: the kit '{existing.Kit.Name}' comes with the program or is shared, so it cannot be changed. "
                        + $"Call {ToolName} again with basedOn set to '{existing.Kit.Id}' and a name for the changed copy.";
                return null;
            }

            target = existing.Location;
        }
        else if (Text(root, "basedOn") is { } basedOn)
        {
            copyFrom = catalog.Resolve(basedOn);
            if (copyFrom is null)
            {
                error = $"Error: no style kit has the id '{Clip(basedOn)}'.";
                return null;
            }
        }

        if (existing is null)
        {
            if (Text(root, "name") is null)
            {
                error = "Error: a new kit needs a name.";
                return null;
            }

            if (copyFrom is null && !root.TryGetProperty("palette", out _))
            {
                error = "Error: a new kit needs a palette with at least background, text, and primary.";
                return null;
            }

            target = Text(root, "target") switch
            {
                "user" => StyleKitLocation.User,
                _ => StyleKitLocation.Project,
            };
        }

        var baseKit = (existing ?? copyFrom)?.Kit ?? Blank();
        var kit = Apply(baseKit, root, out error);
        if (kit is null)
        {
            return null;
        }

        // A new kit gets an id that no known kit has; an update keeps its own
        if (existing is null)
        {
            kit = kit with { Id = NewId(kit.Name, catalog) };
        }

        return new SavePlan(kit, target, existing, copyFrom);
    }

    /// <summary>
    ///     Applies the arguments over a kit.
    /// </summary>
    /// <param name="kit">The kit to start from.</param>
    /// <param name="root">The arguments.</param>
    /// <param name="error">The message to answer when an argument cannot be used.</param>
    /// <returns>The changed kit, or <see langword="null" /> when an argument cannot be used.</returns>
    private static StyleKit? Apply(StyleKit kit, JsonElement root, out string error)
    {
        error = string.Empty;
        var palette = new Dictionary<string, string>(kit.Palette, StringComparer.Ordinal);
        if (root.TryGetProperty("palette", out var colors))
        {
            if (colors.ValueKind != JsonValueKind.Object)
            {
                error = "Error: palette must be an object of role to #RRGGBB.";
                return null;
            }

            foreach (var property in colors.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String || !StyleColors.TryNormalize(property.Value.GetString(), out var normalized))
                {
                    error = $"Error: the color of '{Clip(property.Name)}' must be a #RRGGBB text.";
                    return null;
                }

                palette[property.Name] = normalized;
            }
        }

        var fonts = kit.Fonts;
        if (root.TryGetProperty("fonts", out var fontElement) && fontElement.ValueKind == JsonValueKind.Object)
        {
            fonts = new StyleFonts(
                Text(fontElement, "heading") ?? fonts.Heading,
                Text(fontElement, "body") ?? fonts.Body,
                Text(fontElement, "monospace") ?? fonts.Monospace);
        }

        var presets = kit.SizePresets;
        if (root.TryGetProperty("sizePresets", out var presetElement))
        {
            if (presetElement.ValueKind != JsonValueKind.Array)
            {
                error = "Error: sizePresets must be an array.";
                return null;
            }

            presets = [.. presetElement.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.Object).Select(ReadPreset)];
        }

        var guidance = new StyleGuidanceText(
            Text(root, "notes") ?? kit.Guidance.Notes,
            root.TryGetProperty("do", out var doElement) ? Strings(doElement) : kit.Guidance.Do,
            root.TryGetProperty("dont", out var dontElement) ? Strings(dontElement) : kit.Guidance.Dont);

        return kit with
        {
            Name = Text(root, "name") ?? kit.Name,
            Description = Text(root, "description") ?? kit.Description,
            Palette = palette,
            Fonts = fonts,
            StrokeWidth = Number(root, "strokeWidth") ?? kit.StrokeWidth,
            CornerRadius = Number(root, "cornerRadius") ?? kit.CornerRadius,
            Spacing = Number(root, "spacing") ?? kit.Spacing,
            Guidance = guidance,
            SizePresets = presets,
        };
    }

    /// <summary>
    ///     Reads a size preset.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <returns>The preset.</returns>
    private static StyleSizePreset ReadPreset(JsonElement element) =>
        new(
            Text(element, "name") ?? string.Empty,
            Number(element, "width") is { } width ? (int)width : null,
            Number(element, "height") is { } height ? (int)height : null,
            Number(element, "dpi"),
            element.TryGetProperty("transparent", out var transparent) && transparent.ValueKind == JsonValueKind.True);

    /// <summary>
    ///     Makes the kit that a new kit starts from.
    /// </summary>
    /// <returns>A kit with plain values and an empty palette.</returns>
    private static StyleKit Blank() =>
        new(
            "new-kit",
            "New kit",
            string.Empty,
            new Dictionary<string, string>(StringComparer.Ordinal),
            new StyleFonts("Arial", "Arial", "Consolas"),
            2,
            4,
            8,
            null,
            null,
            new StyleGuidanceText(string.Empty, [], []),
            [],
            []);

    /// <summary>
    ///     Makes an id from a name that no known kit has.
    /// </summary>
    /// <param name="name">The name of the kit.</param>
    /// <param name="catalog">Lists the known kits.</param>
    /// <returns>The id.</returns>
    private static string NewId(string name, IStyleKitCatalog catalog)
    {
        var builder = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
        {
            var keep = c is (>= 'a' and <= 'z') or (>= '0' and <= '9');
            if (keep)
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var stem = builder.ToString().Trim('-');
        stem = stem.Length == 0 ? "kit" : stem[..Math.Min(stem.Length, 40)].TrimEnd('-');
        var taken = catalog.Entries.Select(e => e.Kit.Id).ToHashSet(StringComparer.Ordinal);
        var id = stem;
        var number = 2;
        while (taken.Contains(id))
        {
            id = $"{stem}-{number.ToString(CultureInfo.InvariantCulture)}";
            number++;
        }

        return id;
    }

    /// <summary>
    ///     Writes what the user is asked to confirm.
    /// </summary>
    /// <param name="kit">The kit.</param>
    /// <returns>The colors, fonts, shape numbers, sizes, and advice, as lines of text.</returns>
    private static string Summarize(StyleKit kit)
    {
        var text = new StringBuilder();
        if (kit.Description.Length > 0)
        {
            text.Append(kit.Description).Append("\n\n");
        }

        text.Append("Colors:\n");
        foreach (var (role, color) in kit.Palette)
        {
            text.Append("  ").Append(role).Append("  ").Append(color).Append('\n');
        }

        text.Append("\nFonts: ").Append(kit.Fonts.Heading).Append(" (headings), ").Append(kit.Fonts.Body).Append(" (text), ").Append(kit.Fonts.Monospace).Append(" (code)\n");
        text.Append(CultureInfo.InvariantCulture, $"Stroke {kit.StrokeWidth}, corner radius {kit.CornerRadius}, spacing {kit.Spacing}\n");
        if (kit.SizePresets.Count > 0)
        {
            text.Append("Sizes: ").Append(string.Join(", ", kit.SizePresets.Select(p => p.Name))).Append('\n');
        }

        if (kit.Examples.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"Examples: {kit.Examples.Count} image(s) kept\n");
        }

        if (kit.Guidance.Notes.Length > 0)
        {
            text.Append("\nAdvice: ").Append(kit.Guidance.Notes).Append('\n');
        }

        return text.ToString().TrimEnd('\n');
    }

    /// <summary>
    ///     Reads a trimmed, non-empty string property.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The text, or <see langword="null" /> when absent or empty.</returns>
    private static string? Text(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = value.GetString()?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>
    ///     Reads a number property.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The number, or <see langword="null" /> when absent.</returns>
    private static double? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) ? number : null;

    /// <summary>
    ///     Reads an array of texts.
    /// </summary>
    /// <param name="element">The array.</param>
    /// <returns>The non-empty texts.</returns>
    private static List<string> Strings(JsonElement element) =>
        element.ValueKind == JsonValueKind.Array
            ? [.. element.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()?.Trim() ?? string.Empty).Where(s => s.Length > 0)]
            : [];

    /// <summary>
    ///     Shortens a text that an answer repeats.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>At most 80 characters.</returns>
    private static string Clip(string text) => text.Length <= 80 ? text : text[..80];

    /// <summary>
    ///     What the tool will write.
    /// </summary>
    /// <param name="Kit">The kit to write.</param>
    /// <param name="Target">Where to write it.</param>
    /// <param name="Existing">The kit that is updated, or <see langword="null" /> for a new kit.</param>
    /// <param name="CopyFrom">The read-only kit that a new kit is a copy of, or <see langword="null" />.</param>
    private sealed record SavePlan(StyleKit Kit, StyleKitLocation Target, StyleKitEntry? Existing, StyleKitEntry? CopyFrom);
}
