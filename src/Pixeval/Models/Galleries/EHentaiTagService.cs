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
    private long _retryAfter;

    public event Action? TranslationChanged;

    public void NotifyTranslationChanged()
    {
        Volatile.Write(ref _retryAfter, 0);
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
        if (tags.Count is 0 || await TryOpenDatabaseAsync(token).ConfigureAwait(false) is not { } database)
            return tags;

        return tags.SelectMany(group => group)
            .Select(tag => database.Find(tag.Category.Name, tag.Name) is { } translation
                ? new DisplayTag(tag, translation.TranslatedName)
                : tag)
            .ToLookup(tag => tag.Category);
    }

    public async Task<IReadOnlyList<TranslatedTag>> SuggestAsync(
        string text,
        CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        if (await TryOpenDatabaseAsync(token).ConfigureAwait(false) is { } database)
            return database.Suggest(text);

        var suggestions = await client.SuggestTagsAsync(text, token).ConfigureAwait(false);
        return suggestions.Select(tag => new TranslatedTag(tag.Namespace, tag.Name, tag.Name)).ToArray();
    }

    private async Task<TagDatabase?> TryOpenDatabaseAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!settings.EnableEHentaiTagTranslation || Environment.TickCount64 < Volatile.Read(ref _retryAfter))
            return null;

        try
        {
            return await store.OpenAsync(token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException
                                   || ex is OperationCanceledException && !token.IsCancellationRequested)
        {
            // Avoid retrying the same failed download on every keystroke.
            Volatile.Write(ref _retryAfter, Environment.TickCount64 + (long) TimeSpan.FromMinutes(1).TotalMilliseconds);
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
