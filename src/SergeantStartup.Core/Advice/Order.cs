using SergeantStartup.Core.Startup;

namespace SergeantStartup.Core.Advice;

/// <summary>An entry with its advice, as the Startup Apps page shows it.</summary>
public sealed record RatedItem(StartupItem Item, AppAdvice Advice)
{
    /// <summary>On now, not needed at start, and this version can change it.</summary>
    public bool IsSuggested => Item.Enabled && Item.CanChange && Advice.Verdict == Verdict.TurnOff;
}

/// <summary>The order and the short summary of the Startup Apps page.</summary>
public static class Order
{
    /// <summary>On before off; then "Turn off", "Your call", "Keep"; then the biggest boot cost; then by name.</summary>
    public static IReadOnlyList<RatedItem> Sort(IEnumerable<RatedItem> items) => items
        .OrderByDescending(r => r.Item.Enabled)
        .ThenBy(r => r.Advice.Verdict)
        .ThenBy(r => r.Advice.Impact)
        .ThenBy(r => r.Item.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    /// <summary>One short line for the top of the page.</summary>
    public static string Summary(IReadOnlyCollection<RatedItem> items, int newCount = 0)
    {
        var news = newCount switch { 0 => "", 1 => " 1 is new.", _ => $" {newCount} are new." };
        var on = items.Count(r => r.Item.Enabled);
        var suggested = items.Count(r => r.IsSuggested);
        if (items.Count == 0) return "No apps start with Windows. Nothing to do.";
        var start = on == 1 ? "1 app starts with Windows." : $"{on} apps start with Windows.";
        return suggested switch
        {
            0 => start + " None of them needs to go.",
            1 => start + " I suggest turning off 1.",
            _ => start + $" I suggest turning off {suggested}.",
        } + news;
    }
}
