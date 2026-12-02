// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System.Collections.Generic;
using System.Text.RegularExpressions;
using Emaki;

namespace Pixeval.Models.Galleries;

internal sealed partial record GalleryTagInput(string Prefix, string? Namespace, string Keyword)
{
    // The gallery search form accepts up to 200 characters in f_search.
    private const int MaximumPhraseLength = 200;

    [GeneratedRegex("""(?:[^\s"]+|"[^"]*"?)+""")]
    private static partial Regex Terms { get; }

    public static IReadOnlyList<GalleryTagInput> ParseTerms(string query)
    {
        if (query.Length is 0 || char.IsWhiteSpace(query[^1]))
            return [];

        var terms = Terms.Matches(query);
        var inputs = new List<GalleryTagInput>();
        var phrase = "";
        for (var index = terms.Count - 1; index >= 0; --index)
        {
            var term = terms[index];
            var value = term.Value.TrimStart('-', '~');
            if (phrase.Length > 0 && (query.Length - term.Index > MaximumPhraseLength || value.Contains('"')))
                break;

            var start = term.Index + term.Length - value.Length;
            var colon = value.StartsWith('"') ? -1 : value.IndexOf(':');
            var ns = colon > 0 ? ExpandNamespace(value[..colon]) : null;
            var keyword = (ns is null ? value : value[(colon + 1)..]).Trim('"');
            if (keyword.Length is 0 || keyword.EndsWith('$'))
                break;

            phrase = phrase.Length is 0 ? keyword : keyword + " " + phrase;
            inputs.Add(new(query[..start], ns, phrase));
            if (start != term.Index || ns is not null || value.Contains('"'))
                break;
        }
        inputs.Reverse();
        return inputs;
    }

    private static string ExpandNamespace(string value) => value.ToLowerInvariant() switch
    {
        "a" => "artist",
        "c" or "char" => "character",
        "cos" => "cosplayer",
        "f" => "female",
        "g" or "circle" => "group",
        "l" or "lang" => "language",
        "loc" => "location",
        "m" => "male",
        "x" => "mixed",
        "o" => "other",
        "p" or "series" => "parody",
        "r" => "reclass",
        var name => name
    };

    public string Complete(GallerySearchTag tag)
    {
        if (tag.Namespace.Length is 0)
            tag = tag with { Namespace = "tag" };
        return Prefix + tag.ToSearchTerm() + " ";
    }
}
