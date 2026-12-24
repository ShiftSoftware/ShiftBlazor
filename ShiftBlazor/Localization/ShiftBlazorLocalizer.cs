using ShiftSoftware.ShiftEntity.Core.Localization;

namespace ShiftSoftware.ShiftBlazor.Localization;

public class ShiftBlazorLocalizer : ShiftLocalizer
{
    public ShiftBlazorLocalizer(IServiceProvider services, Type resourceType) : base(services, resourceType)
    {
    }

    /// <summary>A text from the localization package, or <paramref name="fallback"/> for an app whose package does not have it yet.</summary>
    internal string Text(string key, string fallback)
    {
        var text = this[key];

        return text.ResourceNotFound ? fallback : text.Value;
    }
}
