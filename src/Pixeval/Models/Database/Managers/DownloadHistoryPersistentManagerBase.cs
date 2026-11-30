// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Mako.Model;
using Misaki;
using Pixeval.Models.Download.Tasks;
using Pixeval.Utilities;
using SQLite;

namespace Pixeval.Models.Database.Managers;

public abstract class DownloadHistoryPersistentManagerBase<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    TEntry>(
    SQLiteConnection db,
    FileLogger logger) : ArtworkHistoryPersistentManager<TEntry>(db, logger)
    where TEntry : DownloadHistoryEntryBase, new()
{
    public async IAsyncEnumerable<IDownloadTaskGroup> StreamTaskGroupsAsync(
        int skip = 0,
        [EnumeratorCancellation] CancellationToken token = default)
    {
        await foreach (var entry in StreamEntriesAsync(skip, token).ConfigureAwait(false))
            yield return entry.Entry switch
            {
                IPagedArtwork => new ArtworkDownloadTaskGroup(entry),
                Novel => new NovelDownloadTaskGroup(entry),
                _ => throw new NotSupportedException($"Cannot restore a download for {entry.Entry.GetType().Name}.")
            };
    }
}
