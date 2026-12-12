// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Emaki;
using Emaki.TagTranslation;
using Misaki;
using Pixeval.AppManagement.Settings;
using Pixeval.Utilities;

namespace Pixeval.Models.Galleries;

internal sealed class EHentaiTagService(
    TagDatabaseStore store,
    EHentaiClient client,
    SearchSettingsGroup settings,
    FileLogger logger)
{
    private const int SuggestionLimit = 100;

    private readonly Lock _databaseGate = new();
    private Task<TagDatabase?>? _openDatabase;
    private long _retryAfter;

    public event Action? TranslationChanged;

    public void NotifyTranslationChanged()
    {
        lock (_databaseGate)
        {
            _openDatabase = null;
            _retryAfter = 0;
        }
        TranslationChanged?.Invoke();
    }

    public async Task UpdateAsync(CancellationToken token = default)
    {
        _ = await store.UpdateAsync(token).ConfigureAwait(false);
        NotifyTranslationChanged();
    }

    public async Task<ILookup<ITagCategory, ITag>> GetTagsAsync(
        Gallery gallery,
        CancellationToken token = default)
    {
        var tags = gallery.Tags;
        if (tags.Count is 0 || await PrepareDatabaseAsync().WaitAsync(token).ConfigureAwait(false) is not { } database)
            return tags;

        return tags.SelectMany(group => group)
            .Select(tag => TranslateTag(tag, database))
            .ToLookup(tag => tag.Category);
    }

    public static ITag TranslateTag(ITag tag, TagDatabase? database) =>
        database?.Find(tag.Category.Name, tag.Name) is { } translation
            ? new DisplayTag(tag, translation.TranslatedName)
            : tag;

    public async Task<IReadOnlyList<(GalleryTagInput Input, TranslatedTag Tag)>> SuggestAsync(
        string source,
        CancellationToken token = default)
    {
        var terms = GalleryTagInput.ParseTerms(source);
        if (terms.Count is 0)
            return [];

        if (await PrepareDatabaseAsync().WaitAsync(token).ConfigureAwait(false) is { } database)
        {
            var matches = new List<(GalleryTagInput Input, TranslatedTag Tag)>();
            var seen = new HashSet<TranslatedTag>();
            foreach (var input in terms)
            {
                token.ThrowIfCancellationRequested();
                if (input.Keyword is [var character] && (char.IsAsciiLetterOrDigit(character) || character is '_'))
                    continue;

                var group = input.Namespace is "tag" ? null : input.Namespace;
                foreach (var tag in database.Suggest(input.Keyword, group, SuggestionLimit))
                {
                    if (seen.Add(tag))
                        matches.Add((input, tag));
                    if (matches.Count is SuggestionLimit)
                        return matches;
                }
            }
            return matches;
        }

        var lastTerm = terms[^1];
        var query = lastTerm.Namespace is null or "tag" ? lastTerm.Keyword : $"{lastTerm.Namespace}:{lastTerm.Keyword}";
        var suggestions = await client.SuggestTagsAsync(query, token).ConfigureAwait(false);
        return suggestions
            .Select(tag => (lastTerm, new TranslatedTag(tag.Namespace, tag.Name, tag.Name)))
            .ToArray();
    }

    public Task<TagDatabase?> PrepareDatabaseAsync()
    {
        lock (_databaseGate)
        {
            if (!settings.EnableEHentaiTagTranslation || Environment.TickCount64 < _retryAfter)
                return Task.FromResult<TagDatabase?>(null);

            // The download and disk cache are shared by all searches. Each caller only cancels its own wait.
            if (_openDatabase is null or { IsCompletedSuccessfully: true, Result: null })
                _openDatabase = Task.Run(OpenDatabaseAsync);
            return _openDatabase;
        }
    }

    private async Task<TagDatabase?> OpenDatabaseAsync()
    {
        try
        {
            return await store.OpenAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException
                                   or OperationCanceledException)
        {
            lock (_databaseGate)
                _retryAfter = Environment.TickCount64 + (long) TimeSpan.FromMinutes(1).TotalMilliseconds;
            logger.LogWarning("Could not open the E-Hentai tag database.", ex);
            return null;
        }
    }

    private sealed record DisplayTag(ITag Tag, string TranslatedName) : ITag
    {
        public ITagCategory Category => Tag.Category;

        public string Name => Tag.Name;

        public string Description => Tag.Description;
    }
}
