// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System.Collections.Generic;
using System.Text.RegularExpressions;
using Emaki;
using Emaki.TagTranslation;

namespace Pixeval.Models.Galleries;

internal sealed partial record GalleryTagInput(string Prefix, string? Namespace, string Keyword)
{
    // The gallery search form accepts up to 200 characters in f_search.
    private const int MaximumPhraseLength = 200;

    [GeneratedRegex("""(?:[^\s"]+|"[^"]*"?)+""")]
    private static partial Regex Terms { get; }

    public static string FormatForDisplay(string query, TagDatabase? database) => Terms.Replace(query, term =>
    {
        var token = term.Value;
        var qualified = token.TrimStart('-', '~');
        var colon = qualified.IndexOf(':');
        if (colon < 1)
            return token;

        var (ns, abbreviation) = GetNamespace(qualified[..colon]);
        if (abbreviation is null)
            return token;

        var value = qualified[(colon + 1)..];
        var name = value.TrimStart('"').TrimEnd('"', '$');
        if (name.Length > 0 && database?.Find(ns, name) is { } tag)
            value = tag.TranslatedName;
        var modifier = token[..(token.Length - qualified.Length)];
        return modifier + abbreviation + ":" + value;
    });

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
            var ns = colon > 0 ? GetNamespace(value[..colon]).Name : null;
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

    private static (string Name, string? Abbreviation) GetNamespace(string value) => value.ToLowerInvariant() switch
    {
        "artist" or "a" => ("artist", "a"),
        "character" or "c" or "char" => ("character", "c"),
        "cosplayer" or "cos" => ("cosplayer", "cos"),
        "female" or "f" => ("female", "f"),
        "group" or "g" or "circle" => ("group", "g"),
        "language" or "l" or "lang" => ("language", "l"),
        "location" or "loc" => ("location", "loc"),
        "male" or "m" => ("male", "m"),
        "mixed" or "x" => ("mixed", "x"),
        "other" or "o" => ("other", "o"),
        "parody" or "p" or "series" => ("parody", "p"),
        "reclass" or "r" => ("reclass", "r"),
        "temp" => ("temp", "temp"),
        var name => (name, null)
    };

    public static string GetSearchNamespace(string value) =>
        value.Length is 0 ? "tag" : GetNamespace(value).Abbreviation ?? value;

    public static string ToSearchTerm(GallerySearchTag tag) =>
        (tag with { Namespace = GetSearchNamespace(tag.Namespace) }).ToSearchTerm();

    public string Complete(GallerySearchTag tag) => Prefix + ToSearchTerm(tag) + " ";
}
