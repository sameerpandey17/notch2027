using System.Text.RegularExpressions;
using Notch2027.Models;

namespace Notch2027.Services;

/// <summary>
/// Offline, zero-cost rule parser for "Clear Your Head" brain dumps.
/// Turns phrases like "gym every mon wed fri 7am, buy flowers, walk 6pm" into scheduled PlanTasks.
/// </summary>
public static class BrainDumpParser
{
    private static readonly Regex TimeRegex = new(@"\b(\d{1,2}(?::\d{2})?\s?(?:am|pm)|\d{1,2}:\d{2})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex FillerRegex = new(@"\b(every\s+day|daily|today|tomorrow|every\s+(?:mon|tue|wed|thu|fri|sat|sun)(?:\s+(?:mon|tue|wed|thu|fri|sat|sun))*)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<PlanTask> Parse(string rawInput)
    {
        var results = new List<PlanTask>();
        if (string.IsNullOrWhiteSpace(rawInput)) return results;

        var chunks = rawInput.Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
        var today = DateTime.Today.ToString("yyyy-MM-dd");

        foreach (var raw in chunks)
        {
            var text = raw.Trim();
            if (string.IsNullOrWhiteSpace(text)) continue;

            string timeSlot = "Anytime";
            var timeMatch = TimeRegex.Match(text);
            if (timeMatch.Success)
            {
                timeSlot = timeMatch.Value.Trim().ToLowerInvariant();
                text = text.Remove(timeMatch.Index, timeMatch.Length);
            }

            text = FillerRegex.Replace(text, "");
            text = Regex.Replace(text, @"\s+", " ").Trim(' ', '-', '·');

            if (string.IsNullOrWhiteSpace(text)) continue;

            // Capitalize first letter
            text = char.ToUpper(text[0]) + text[1..];

            results.Add(new PlanTask
            {
                Date = today,
                TimeSlot = timeSlot,
                Title = text,
                IsDone = false
            });
        }

        return results;
    }
}
