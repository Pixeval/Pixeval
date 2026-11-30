// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using Misaki;
using Pixeval.Models.Download.Tasks;
using Pixeval.Utilities.IO;

namespace Pixeval.Models.Download;

public class IllustrationDownloadTaskFactory : IDownloadTaskFactory<IArtworkInfo, IDownloadTaskGroup, int>
{
    public IDownloadTaskGroup Create(
        IArtworkInfo context,
        string rawPath,
        int setIndex = -1) =>
        Create(new ParserContext(context), rawPath, setIndex);

    public IDownloadTaskGroup Create(
        ParserContext parserContext,
        string rawPath,
        int setIndex = -1)
    {
        var entry = parserContext.ArtworkInfo;
        var path = IoHelper.NormalizePath(DownloadPathMacroParser.Reduce(rawPath, parserContext));
        var subscriptionId = parserContext.WorkSubscription?.HistoryEntryId;
        if (entry is not IPagedArtwork artwork)
            throw new NotSupportedException($"Cannot download {entry.GetType().Name} as an image.");
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(setIndex, artwork.PageCount);
        int? pageIndex = setIndex < 0 ? null : setIndex;
        if (pageIndex is null && artwork.ImageType is not ImageType.ImageSet)
            pageIndex = 0;
        if (pageIndex is { } index)
            path = IoHelper.ReplaceTokenSetIndex(path, index);
        return new ArtworkDownloadTaskGroup(artwork, path, pageIndex, subscriptionId);
    }

}
