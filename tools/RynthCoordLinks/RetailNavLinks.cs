using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;


namespace RynthCoordLinks;

// Access serialized by CoordPlugin. No chat text is executed or read through a native pointer.
internal sealed class RetailNavLinks
{
    private readonly Dictionary<int, ChatCoord> links = new();
    private readonly Queue<int> order = new();
    private int next = Random.Shared.Next(0x1000000,0x7000000);
    private static readonly Regex Existing = new(@"<Tell:IIDString:[0-9]+:[^<>]*>[^<>]*<\\Tell>",RegexOptions.CultureInvariant);
    internal void Clear() { links.Clear(); order.Clear(); }
    internal string Format(string raw)
    {
        if (raw.Length > 1900) return raw;
        foreach (char ch in raw) if (ch < 32 && ch != 9) return raw;
        var plain = raw.Contains('<') ? Existing.Replace(raw, m => new string('|',m.Length)) : raw;
        if (plain.Contains('<') || plain.Contains('>')) return raw;
        var found = ChatCoords.Find(plain);
        if (found.Count == 0 || found.Count > 8) return raw;
        string result = raw;
        for (int i=found.Count-1; i>=0; --i)
        {
            var c = found[i];
            if (c.Length > 40 || c.Start > 0 && raw[c.Start-1] == '>' ||
                c.Start+c.Length < raw.Length && raw[c.Start+c.Length] == '<') continue;
            var label = raw.Substring(c.Start,c.Length);
            if (label.Contains('\n') || label.Contains('\r')) continue;
            if (++next >= 0x0fffffff) next = 0x1000000;
            var tag = @"<Tell:IIDString:"+next.ToString(CultureInfo.InvariantCulture)+":"+label+">"+label+@"<\Tell>";
            if (result.Length + tag.Length - label.Length > 1900) continue;
            if (order.Count >= 1024) links.Remove(order.Dequeue());
            links.Add(next,c);
            order.Enqueue(next);
            result = result.Remove(c.Start,c.Length).Insert(c.Start,tag);
        }
        return result;
    }
    internal bool Click(int tag, int id, Action<string,double,double> arrow)
    {
        if (tag != 0x10000001 || !links.TryGetValue(id,out var c)) return false;
        arrow(c.Text,c.Ns,c.Ew);
        return true;
    }
}
