// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

namespace Pixeval.Views.Search;

public sealed record SearchCompletionItem(SearchCompletionKind Kind, string Text, string? Description = null)
{
    public string? CompletedQuery { get; private init; }

    public string? TranslatedName { get; private init; }

    public string Title => TranslatedName ?? Text;

    public string? Subtitle => TranslatedName is null ? Description : Text;

    public static SearchCompletionItem ForTag(string name, string? translation, string completedQuery)
    {
        if (string.IsNullOrWhiteSpace(translation) || translation == name)
            translation = null;

        return new(SearchCompletionKind.Tag, name)
        {
            CompletedQuery = completedQuery,
            TranslatedName = translation
        };
    }
}
