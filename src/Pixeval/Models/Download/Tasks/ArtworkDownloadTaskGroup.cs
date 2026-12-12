// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Imouto.BooruParser;
using Mako.Model;
using Misaki;
using Pixeval.Models.Database;
using Pixeval.Utilities;
using Pixeval.Utilities.IO;

namespace Pixeval.Models.Download.Tasks;

/// <summary>
/// Downloads the selected page or all pages. Each task resolves its media when it starts.
/// </summary>
public class ArtworkDownloadTaskGroup : DownloadTaskGroup
{
    internal const string FramesPrefix = "frames:";
    internal const string IntervalsFile = "intervals in milliseconds.csv";

    private readonly int? _selectedPage;
    private readonly string?[] _extensions;

    public IPagedArtwork Entry => (IPagedArtwork) DatabaseEntry.Entry;

    internal IllustrationDownloadFormatToken ImageFormat { get; }

    internal UgoiraDownloadFormatToken AnimationFormat { get; }

    public ArtworkDownloadTaskGroup(DownloadHistoryEntryBase entry) : base(entry)
    {
        var legacyAnimation = entry.IsAnimationPage
            || (entry.AnimationFormatToken is null && Entry.ImageType is ImageType.SingleAnimatedImage);
        ImageFormat = !legacyAnimation && entry.FormatToken is { } image
            ? new IllustrationDownloadFormatToken(image)
            : IllustrationDownloadFormatToken.Default;
        AnimationFormat = (legacyAnimation ? entry.FormatToken : entry.AnimationFormatToken) is { } animation
            ? new UgoiraDownloadFormatToken(animation)
            : UgoiraDownloadFormatToken.Default;
        _selectedPage = entry.PageIndex;
        if (_selectedPage is null)
        {
            if (Entry is Illustration { SetIndex: >= 0 } selected)
                _selectedPage = selected.SetIndex;
            else if (Entry.ImageType is not ImageType.ImageSet)
                _selectedPage = 0;
        }
        _extensions = CreatePages(restore: true);
    }

    public ArtworkDownloadTaskGroup(
        IPagedArtwork entry,
        string destination,
        int? pageIndex,
        int? workSubscriptionId = null)
        : base(entry, destination, workSubscriptionId)
    {
        _selectedPage = DatabaseEntry.PageIndex = pageIndex;
        ImageFormat = IoHelper.GetAvailableIllustrationDownloadFormatToken();
        AnimationFormat = IoHelper.GetAvailableUgoiraDownloadFormatToken();
        DatabaseEntry.FormatToken = ImageFormat.Value;
        DatabaseEntry.AnimationFormatToken = AnimationFormat.Value;
        _extensions = CreatePages(restore: false);
    }

    private string?[] CreatePages(bool restore)
    {
        var saved = DatabaseEntry.PageExtensions;
        var legacy = restore && saved is null && DatabaseEntry.AnimationFormatToken is null;
        if (_selectedPage is { } selected)
        {
            var extension = legacy ? GetLegacyExtension(selected) : saved;
            AddToTasksSet(new ArtworkPageDownloadTask(this, selected, extension));
            return [];
        }

        string?[]? extensions = saved?.Split('\n');
        if (extensions?.Length != Entry.PageCount)
            extensions = new string?[Entry.PageCount];

        for (var index = 0; index < extensions.Length; ++index)
        {
            if (legacy)
                extensions[index] = GetLegacyExtension(index);
            AddToTasksSet(new ArtworkPageDownloadTask(this, index, extensions[index]));
        }
        return extensions;
    }

    private string? GetLegacyExtension(int index)
    {
        // Early history entries contain only the provider's artwork and a tokenized destination.
        if (Entry is Illustration { IsPicGif: true } animation)
        {
            if (DatabaseEntry.FormatToken is { } format
                && new UgoiraDownloadFormatToken(format).ExtensionFormatExtension is { } encoded)
                return encoded;
            if (animation.OriginalSingleUrl is not { } original || animation.UgoiraMetadata is not { } metadata)
                return FramesPrefix;

            var frames = metadata.GetUgoiraOriginalUrlsAndMsDelays(original);
            return FramesPrefix + string.Join('|', frames.Select(frame => Path.GetExtension(frame.Item1.AbsolutePath)));
        }

        var url = Entry switch
        {
            Illustration illustration when index == illustration.SetIndex || illustration.PageCount is 1
                => illustration.OriginalSingleUrl,
            Illustration illustration => illustration.MetaPages.ElementAtOrDefault(index)?.OriginalUrl,
            Post post => post.OriginalUrl,
            _ => null
        };
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? Path.GetExtension(uri.AbsolutePath) : null;
    }

    internal string GetPagePath(int index, string? extension)
    {
        var path = IoHelper.ReplaceTokenSetIndex(TokenizedDestination, index);
        return extension switch
        {
            null or "" => path,
            _ when extension.StartsWith(FramesPrefix, StringComparison.Ordinal) => IoHelper.RemoveTokenExtension(path),
            _ => IoHelper.ChangeExtension(path, extension)
        };
    }

    internal void SaveExtension(int index, string extension)
    {
        if (_selectedPage.HasValue)
            DatabaseEntry.PageExtensions = extension;
        else
            DatabaseEntry.UpdatePageExtension(_extensions, index, extension);
    }

    public override ValueTask InitializeTaskGroupAsync()
    {
        SetNotCreateFromEntry();
        return ValueTask.CompletedTask;
    }

    protected override Task AfterAllDownloadAsyncOverride(DownloadTaskGroup sender, CancellationToken token = default) =>
        Task.CompletedTask;

    public override string OpenLocalDestination => _selectedPage.HasValue
        ? TasksSet[0].Destination
        : Path.GetDirectoryName(TokenizedDestination)!;

    public override void Delete()
    {
        foreach (var task in TasksSet)
            task.Delete();
        if (!_selectedPage.HasValue)
            FileHelper.DeleteEmptyFolder(OpenLocalDestination);
    }
}
