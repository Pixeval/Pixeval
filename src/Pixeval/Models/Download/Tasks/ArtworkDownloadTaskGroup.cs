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
        _extensions = RestoreExtensions();
        CreatePages();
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
        _extensions = new string?[entry.PageCount];
        CreatePages();
    }

    private void CreatePages()
    {
        if (_selectedPage is { } selected)
        {
            AddToTasksSet(new ArtworkPageDownloadTask(this, selected, _extensions[selected]));
            return;
        }

        for (var index = 0; index < Entry.PageCount; ++index)
            AddToTasksSet(new ArtworkPageDownloadTask(this, index, _extensions[index]));
    }

    private string?[] RestoreExtensions()
    {
        var extensions = new string?[Entry.PageCount];
        if (DatabaseEntry.PageExtensions is { } saved)
        {
            if (_selectedPage is { } index)
                extensions[index] = saved;
            else if (saved.Split('\n') is { } pages && pages.Length == extensions.Length)
                return pages;
            return extensions;
        }

        // Early history entries contain only the provider's artwork and a tokenized destination.
        if (DatabaseEntry.AnimationFormatToken is not null)
            return extensions;
        if (Entry is Illustration { IsPicGif: true } animation)
        {
            var encoded = DatabaseEntry.FormatToken is { } format
                ? new UgoiraDownloadFormatToken(format).ExtensionFormatExtension
                : null;
            if (encoded is not null)
                extensions[0] = encoded;
            else if (animation.OriginalSingleUrl is { } url && animation.UgoiraMetadata is { } metadata)
            {
                var frames = metadata.GetUgoiraOriginalUrlsAndMsDelays(url);
                var extensionsByFrame = frames.Select(frame => Path.GetExtension(frame.Item1.AbsolutePath));
                extensions[0] = FramesPrefix + string.Join('|', extensionsByFrame);
            }
            else
                extensions[0] = FramesPrefix;
        }
        else if (Entry is Illustration illustration)
        {
            for (var i = 0; i < extensions.Length; ++i)
            {
                if (_selectedPage is { } selected && selected != i)
                    continue;

                var url = i == illustration.SetIndex || illustration.PageCount is 1
                    ? illustration.OriginalSingleUrl
                    : illustration.MetaPages.ElementAtOrDefault(i)?.OriginalUrl;
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                    extensions[i] = Path.GetExtension(uri.AbsolutePath);
            }
        }
        else if (Entry is Post post && Uri.TryCreate(post.OriginalUrl, UriKind.Absolute, out var uri))
            extensions[0] = Path.GetExtension(uri.AbsolutePath);
        return extensions;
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
        lock (_extensions)
        {
            _extensions[index] = extension;
            DatabaseEntry.PageExtensions = _selectedPage.HasValue ? extension : string.Join('\n', _extensions);
        }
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
