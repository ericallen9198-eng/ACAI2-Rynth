// Adapted from RynthCore ChatCoords.cs, release 2026.12.26.1. See RynthCore-LICENSE.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace RynthCoordLinks;

internal readonly record struct ChatCoord(int Start, int Length, double Ns, double Ew)
{
    /// <summary>"42.1N, 33.6E".</summary>
    public string Text => Fmt(Ns, 'N', 'S') + ", " + Fmt(Ew, 'E', 'W');

    private static string Fmt(double v, char pos, char neg) =>
        Math.Abs(v).ToString("0.0##", CultureInfo.InvariantCulture) + (v >= 0 ? pos : neg);
}

internal static class ChatCoords
{
    private const double MaxDegrees = 102.0;

    // number, optional space, letter; then a separator; then the other axis.
    private static readonly Regex NsFirst = new(
        @"(?<![\w.])(\d{1,3}(?:\.\d+)?)\s?([NnSs])(?![A-Za-z])[\s,;/]*(\d{1,3}(?:\.\d+)?)\s?([EeWw])(?![\w])",
        RegexOptions.CultureInvariant);
    private static readonly Regex EwFirst = new(
        @"(?<![\w.])(\d{1,3}(?:\.\d+)?)\s?([EeWw])(?![A-Za-z])[\s,;/]*(\d{1,3}(?:\.\d+)?)\s?([NnSs])(?![\w])",
        RegexOptions.CultureInvariant);

    /// <summary>Every coordinate pair in <paramref name="text"/>, in order, without overlaps.</summary>
    public static List<ChatCoord> Find(string? text)
    {
        var found = new List<ChatCoord>();
        if (string.IsNullOrEmpty(text) || text.Length > 4000) return found;
        Collect(NsFirst, text, nsFirst: true, found);
        Collect(EwFirst, text, nsFirst: false, found);
        found.Sort((a, b) => a.Start.CompareTo(b.Start));
        // Forward: a pair is kept when it starts after the last kept one ends. The old backward pass
        // compared each pair with the one before it even when that one was being dropped, so in
        // "33.4S, 73.3E  34.1S, 74.9E" the EW-first match straddling the two ("73.3E  34.1S") took
        // the second pair down with it and only the first was a link (R-20261214-223000-ddcf).
        var kept = new List<ChatCoord>(found.Count);
        int end = -1;
        foreach (ChatCoord c in found)
            if (c.Start >= end) { kept.Add(c); end = c.Start + c.Length; }
        return kept;
    }

    /// <summary>Cheap pre-check before the coordinate regex: a digit followed (soon) by a compass letter.
    /// Never false for a line <see cref="Find"/> would find something in.</summary>
    public static bool MayHaveCoords(string text)
    {
        for (int i = 0; i + 1 < text.Length; i++)
            if (char.IsDigit(text[i]))
                for (int j = i + 1; j < text.Length && j <= i + 2; j++)
                    if ("NnSsEeWw".IndexOf(text[j]) >= 0) return true;
        return false;
    }

    private static void Collect(Regex rx, string text, bool nsFirst, List<ChatCoord> found)
    {
        foreach (Match m in rx.Matches(text))
        {
            string n1 = m.Groups[1].Value, l1 = m.Groups[2].Value, n2 = m.Groups[3].Value, l2 = m.Groups[4].Value;
            bool capitals = char.IsUpper(l1[0]) && char.IsUpper(l2[0]);
            bool decimals = n1.Contains('.') && n2.Contains('.');
            if (!capitals && !decimals) continue;
            if (!double.TryParse(n1, NumberStyles.Float, CultureInfo.InvariantCulture, out double a)) continue;
            if (!double.TryParse(n2, NumberStyles.Float, CultureInfo.InvariantCulture, out double b)) continue;
            if (a > MaxDegrees || b > MaxDegrees) continue;
            double v1 = "SsWw".IndexOf(l1[0]) >= 0 ? -a : a;
            double v2 = "SsWw".IndexOf(l2[0]) >= 0 ? -b : b;
            found.Add(nsFirst ? new ChatCoord(m.Index, m.Length, v1, v2) : new ChatCoord(m.Index, m.Length, v2, v1));
        }
    }
}
