// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Misaki;
using Pixeval.Download;
using Pixeval.Models.Download.Tasks;
using Pixeval.Utilities;

namespace Pixeval.Models.Database.Managers;

public sealed class HistoryPersistHelper : IDisposable
{
    private readonly BrowseHistoryPersistentManager _browseHistoryPersistentManager;
    private readonly DownloadHistoryPersistentManager _downloadHistoryPersistentManager;
    private readonly SubscriptionDownloadHistoryPersistentManager _subscriptionDownloadHistoryPersistentManager;
    private readonly SearchHistoryPersistentManager _searchHistoryPersistentManager;
    private readonly Dictionary<string, string> _pixivTagTranslations = [];
    private readonly WatchLaterPersistentManager _watchLaterPersistentManager;
    private readonly CancellationTokenSource _downloadRestoreCancellationTokenSource = new();
    private readonly HashSet<DownloadTaskKey> _removedDownloadHistoryKeys = [];
    private readonly HashSet<int> _removedWorkSubscriptionIds = [];
    private HashSet<(string Platform, string Value)>? _editedSearchHistoryKeys = [];
    private readonly CancellationTokenSource _searchRestoreCancellationTokenSource = new();
    private readonly FileLogger _logger;
    private bool _isDownloadHistoryRestoreCompleted;
    private bool _isDisposed;
    private bool _isCommittingDownloadBatch;
    private bool _isRemovingSubscriptionDownloads;
    private bool _isRestoringDownloadHistory;
    private bool _isRestoringSearchHistory;
    private bool _isUpdatingSearchHistory;
    private int _longestPixivTagLength;

    public HistoryPersistHelper(
        [FromKeyedServices(IPlatformInfo.Pixiv)]
        IDownloadHttpClientService service,
        DownloadHistoryPersistentManager downloadHistoryPersistentManager,
        SubscriptionDownloadHistoryPersistentManager subscriptionDownloadHistoryPersistentManager,
        WorkSubscriptionPersistentManager workSubscriptionPersistentManager,
        SearchHistoryPersistentManager searchHistoryPersistentManager,
        BrowseHistoryPersistentManager browseHistoryPersistentManager,
        WatchLaterPersistentManager watchLaterPersistentManager,
        FileLogger logger)
    {
        _browseHistoryPersistentManager = browseHistoryPersistentManager;
        _downloadHistoryPersistentManager = downloadHistoryPersistentManager;
        _subscriptionDownloadHistoryPersistentManager = subscriptionDownloadHistoryPersistentManager;
        _logger = logger;
        _searchHistoryPersistentManager = searchHistoryPersistentManager;
        _watchLaterPersistentManager = watchLaterPersistentManager;
        _ = subscriptionDownloadHistoryPersistentManager.DeleteOrphans(
            workSubscriptionPersistentManager.GetHistoryEntryIds());
        BrowseHistorySource = browseHistoryPersistentManager;
        WatchLaterSource = watchLaterPersistentManager;

        DownloadManager = new(
            service.GetImageDownloadClient(),
            App.AppViewModel.AppSettings.DownloadSettings.MaxDownloadTaskConcurrencyLevel);
        SearchHistoryEntries = [];
        SearchHistoryEntries.CollectionChanged += OnSearchHistoryCollectionChanged;
        DownloadManager.QueuedTasks.CollectionChanged += OnDownloadHistoryCollectionChanged;
        RestoreTask = Task.WhenAll(
            RestoreSafelyAsync(
                RestoreSearchHistoryAsync,
                nameof(RestoreSearchHistoryAsync),
                _searchRestoreCancellationTokenSource.Token),
            RestoreSafelyAsync(
                RestoreDownloadHistoryAsync,
                nameof(RestoreDownloadHistoryAsync),
                _downloadRestoreCancellationTokenSource.Token));
    }

    public DownloadManager DownloadManager { get; }

    public ObservableCollection<SearchHistoryEntry> SearchHistoryEntries { get; }

    public Task RestoreTask { get; }

    public IArtworkHistorySource BrowseHistorySource { get; }

    public IArtworkHistorySource WatchLaterSource { get; }

    public event Action? PixivTagTranslationsChanged;

    public string GetPixivTagDisplayName(string query)
    {
        if (_pixivTagTranslations.Count is 0)
            return query;

        var translations = _pixivTagTranslations.GetAlternateLookup<ReadOnlySpan<char>>();
        var display = new StringBuilder(query.Length);
        for (var index = 0; index < query.Length;)
        {
            if (query[index] is '"')
            {
                var close = query.IndexOf('"', index + 1);
                if (close < 0)
                {
                    display.Append(query.AsSpan(index));
                    break;
                }

                var content = query.AsSpan(index + 1, close - index - 1);
                var name = content.TrimEnd('$');
                if (translations.TryGetValue(name, out var translation))
                {
                    display.Append(translation);
                    index = SkipExactSuffix(query, close + 1);
                }
                else
                {
                    display.Append(query.AsSpan(index, close - index + 1));
                    index = close + 1;
                }
                continue;
            }

            if (IsBoundary(query[index]) || query[index] is '-' or '~' or '+')
            {
                display.Append(query[index++]);
                continue;
            }

            var start = index;
            while (index < query.Length && !IsBoundary(query[index]))
                ++index;

            var word = query.AsSpan(start, index - start);
            if (word is "AND" or "OR" or "NOT")
            {
                display.Append(word);
                continue;
            }

            // A Pixiv tag can contain spaces. Prefer the longest complete name at this position.
            string? translatedName = null;
            for (var end = start + Math.Min(query.Length - start, _longestPixivTagLength); end >= index; --end)
            {
                if ((end == query.Length || IsBoundary(query[end]))
                    && translations.TryGetValue(query.AsSpan(start, end - start), out translatedName))
                {
                    index = SkipExactSuffix(query, end);
                    break;
                }
            }
            display.Append(translatedName is null ? word : translatedName.AsSpan());
        }
        return display.ToString();

        static int SkipExactSuffix(string query, int end) =>
            end < query.Length && query[end] is '$' && (end + 1 == query.Length || IsBoundary(query[end + 1]))
                ? end + 1
                : end;

        static bool IsBoundary(char character) => char.IsWhiteSpace(character) || character is '"' or '$' or '(' or ')' or '|';
    }

    public void RememberPixivTagTranslation(string name, string? translation)
    {
        if (string.IsNullOrWhiteSpace(translation) || name == translation || _pixivTagTranslations.GetValueOrDefault(name) == translation)
            return;

        _pixivTagTranslations[name] = translation;
        _longestPixivTagLength = Math.Max(_longestPixivTagLength, name.Length);
        PixivTagTranslationsChanged?.Invoke();
    }

    public void AddSearchHistory(string text, string platform = IPlatformInfo.Pixiv)
    {
        if (string.IsNullOrWhiteSpace(text)
            || (platform is IPlatformInfo.Pixiv && App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags.Contains(text)))
            return;
        var searchHistoryEntry = new SearchHistoryEntry
        {
            Platform = platform,
            Value = text,
            Time = DateTime.UtcNow
        };
        _searchHistoryPersistentManager.AddOrUpdate(searchHistoryEntry);
        _ = _editedSearchHistoryKeys?.Add(searchHistoryEntry.Key);
        _isUpdatingSearchHistory = true;
        try
        {
            for (var index = 0; index < SearchHistoryEntries.Count; ++index)
            {
                if (SearchHistoryEntries[index].Key != searchHistoryEntry.Key)
                    continue;

                SearchHistoryEntries.RemoveAt(index);
                break;
            }
            SearchHistoryEntries.Insert(0, searchHistoryEntry);
        }
        finally
        {
            _isUpdatingSearchHistory = false;
        }
    }

    public void AddBrowseHistory(IArtworkInfo entry)
    {
        if (!BrowseHistoryEntry.TryCreateWorkKey(entry, out _))
            return;
        _browseHistoryPersistentManager.AddOrReplace(new(entry));
    }

    public bool ContainsWatchLater(IArtworkInfo entry) =>
        WatchLaterEntry.TryCreateWorkKey(entry, out var workKey)
        && _watchLaterPersistentManager.ContainsWorkKey(workKey);

    public bool AddWatchLater(IArtworkInfo entry)
    {
        if (!WatchLaterEntry.TryCreateWorkKey(entry, out _))
            return false;
        _watchLaterPersistentManager.AddOrReplace(new(entry));
        return true;
    }

    public bool RemoveWatchLater(IArtworkInfo entry) =>
        WatchLaterEntry.TryCreateWorkKey(entry, out var workKey)
        && _watchLaterPersistentManager.TryDeleteByWorkKey(workKey);

    public void ClearBrowseHistory() => _browseHistoryPersistentManager.Clear();

    public void UpdateDownloadHistory(DownloadHistoryEntryBase entry)
    {
        switch (entry)
        {
            case DownloadHistoryEntry downloadEntry:
                _downloadHistoryPersistentManager.Update(downloadEntry);
                break;
            case SubscriptionDownloadHistoryEntry subscriptionEntry:
                _subscriptionDownloadHistoryPersistentManager.Update(subscriptionEntry);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(entry));
        }
    }

    public async Task QueueSubscriptionDownloadBatchAsync(IReadOnlyList<IDownloadTaskGroup> taskGroups)
    {
        ArgumentNullException.ThrowIfNull(taskGroups);
        if (taskGroups.Count is 0)
            return;

        // This method owns every task in the batch. Tasks not accepted by the download manager are disposed here.
        var ownedTaskGroups = taskGroups.ToArray();
        var queuedTaskGroups = new HashSet<IDownloadTaskGroup>(ReferenceEqualityComparer.Instance);
        try
        {
            var entries = ownedTaskGroups
                .Select(static task => task.DatabaseEntry)
                .OfType<SubscriptionDownloadHistoryEntry>()
                .ToArray();
            if (entries.Length != ownedTaskGroups.Length)
                throw new ArgumentException("A subscription download batch must only contain subscription history entries.", nameof(taskGroups));

            await Task.Run(() => _subscriptionDownloadHistoryPersistentManager.AddOrReplaceRange(entries)).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                List<Exception>? exceptions = null;
                _isCommittingDownloadBatch = true;
                try
                {
                    foreach (var taskGroup in ownedTaskGroups)
                    {
                        try
                        {
                            DownloadManager.QueueTask(taskGroup);
                        }
                        catch (Exception exception)
                        {
                            (exceptions ??= []).Add(exception);
                        }
                        finally
                        {
                            if (DownloadManager.QueuedTasks.Any(queuedTask => ReferenceEquals(queuedTask, taskGroup)))
                                _ = queuedTaskGroups.Add(taskGroup);
                        }
                    }
                }
                finally
                {
                    _isCommittingDownloadBatch = false;
                }

                if (exceptions is not null)
                    throw new AggregateException("One or more committed subscription downloads could not be queued.", exceptions);
            });
        }
        finally
        {
            foreach (var taskGroup in ownedTaskGroups)
                if (!queuedTaskGroups.Contains(taskGroup))
                    taskGroup.Dispose();
        }
    }

    internal async Task RemoveWorkSubscriptionDownloadsAsync(int workSubscriptionId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(workSubscriptionId);

        void RemoveQueuedTasks()
        {
            _ = _removedWorkSubscriptionIds.Add(workSubscriptionId);
            _isRemovingSubscriptionDownloads = true;
            try
            {
                foreach (var task in DownloadManager.QueuedTasks
                             .Where(task => task is IDownloadTaskGroup
                             {
                                 DatabaseEntry: SubscriptionDownloadHistoryEntry
                                 {
                                     WorkSubscriptionId: var id
                                 }
                             } && id == workSubscriptionId)
                             .ToArray())
                    _ = DownloadManager.TryRemoveTask(task);
            }
            finally
            {
                _isRemovingSubscriptionDownloads = false;
            }
        }

        if (Dispatcher.UIThread.CheckAccess())
            RemoveQueuedTasks();
        else
            await Dispatcher.UIThread.InvokeAsync(RemoveQueuedTasks);

        await Task.Run(() =>
                _subscriptionDownloadHistoryPersistentManager.DeleteByWorkSubscriptionId(workSubscriptionId))
            .ConfigureAwait(false);
    }

    private void OnSearchHistoryCollectionChanged(
        object? sender,
        NotifyCollectionChangedEventArgs args)
    {
        if (_isDisposed || _isRestoringSearchHistory || _isUpdatingSearchHistory)
            return;

        switch (args.Action)
        {
            case NotifyCollectionChangedAction.Add:
            case NotifyCollectionChangedAction.Remove:
            case NotifyCollectionChangedAction.Replace:
                if (args.OldItems is { } oldItems)
                    foreach (var oldItem in oldItems.OfType<SearchHistoryEntry>())
                    {
                        if (args.NewItems?.OfType<SearchHistoryEntry>().Any(item => item.Key == oldItem.Key) is true)
                            continue;
                        _ = _editedSearchHistoryKeys?.Add(oldItem.Key);
                        _ = _searchHistoryPersistentManager.TryDeleteByValue(oldItem.Value, oldItem.Platform);
                    }

                if (args.NewItems is { } newItems)
                    foreach (var newItem in newItems.OfType<SearchHistoryEntry>())
                    {
                        _searchHistoryPersistentManager.AddOrUpdate(newItem);
                        _ = _editedSearchHistoryKeys?.Add(newItem.Key);
                    }

                break;
            case NotifyCollectionChangedAction.Reset when args.NewItems is not { Count: > 0 }:
                _searchRestoreCancellationTokenSource.Cancel();
                _searchHistoryPersistentManager.Clear();
                break;
            case NotifyCollectionChangedAction.Move:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(args.Action), args.Action, null);
        }
    }

    private void OnDownloadHistoryCollectionChanged(
        object? sender,
        NotifyCollectionChangedEventArgs args)
    {
        if (_isDisposed
            || _isRestoringDownloadHistory
            || _isCommittingDownloadBatch
            || _isRemovingSubscriptionDownloads)
            return;

        switch (args.Action)
        {
            case NotifyCollectionChangedAction.Add:
                if (args.NewItems is { } newItems)
                    foreach (var newItem in newItems.OfType<IDownloadTaskGroup>())
                    {
                        _ = _removedDownloadHistoryKeys.Remove(newItem.Key);
                        AddOrReplaceDownloadHistory(newItem.DatabaseEntry);
                    }

                break;
            case NotifyCollectionChangedAction.Remove:
                if (args.OldItems is { } oldItems)
                    foreach (var oldItem in oldItems.OfType<IDownloadTaskGroup>())
                    {
                        if (!_isDownloadHistoryRestoreCompleted)
                            _ = _removedDownloadHistoryKeys.Add(oldItem.Key);
                        _ = TryDeleteDownloadHistory(oldItem.DatabaseEntry);
                    }

                break;
            case NotifyCollectionChangedAction.Replace:
                if (args.NewItems is { } replacementItems)
                    foreach (var newItem in replacementItems.OfType<IDownloadTaskGroup>())
                    {
                        _ = _removedDownloadHistoryKeys.Remove(newItem.Key);
                        AddOrReplaceDownloadHistory(newItem.DatabaseEntry);
                    }

                if (args.OldItems is { } replacedItems)
                    foreach (var oldItem in replacedItems.OfType<IDownloadTaskGroup>())
                        if (args.NewItems?.OfType<IDownloadTaskGroup>().Any(newItem =>
                                newItem.Key == oldItem.Key) is not true)
                        {
                            if (!_isDownloadHistoryRestoreCompleted)
                                _ = _removedDownloadHistoryKeys.Add(oldItem.Key);
                            _ = TryDeleteDownloadHistory(oldItem.DatabaseEntry);
                        }

                break;
            case NotifyCollectionChangedAction.Reset when args.NewItems is not { Count: > 0 }:
                _downloadRestoreCancellationTokenSource.Cancel();
                _downloadHistoryPersistentManager.Clear();
                _subscriptionDownloadHistoryPersistentManager.Clear();
                break;
            case NotifyCollectionChangedAction.Move:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(args.Action), args.Action, null);
        }
    }

    private void AddOrReplaceDownloadHistory(DownloadHistoryEntryBase entry)
    {
        switch (entry)
        {
            case DownloadHistoryEntry downloadEntry:
                _downloadHistoryPersistentManager.AddOrReplace(downloadEntry);
                break;
            case SubscriptionDownloadHistoryEntry subscriptionEntry:
                _subscriptionDownloadHistoryPersistentManager.AddOrReplace(subscriptionEntry);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(entry));
        }
    }

    private bool TryDeleteDownloadHistory(DownloadHistoryEntryBase entry) => entry switch
    {
        DownloadHistoryEntry downloadEntry =>
            _downloadHistoryPersistentManager.TryDeleteByDestination(downloadEntry.Destination),
        SubscriptionDownloadHistoryEntry subscriptionEntry =>
            _subscriptionDownloadHistoryPersistentManager.TryDeleteByIdentity(
                subscriptionEntry.WorkSubscriptionId,
                subscriptionEntry.ArtworkId,
                subscriptionEntry.Destination),
        _ => throw new ArgumentOutOfRangeException(nameof(entry))
    };

    private async Task RestoreSafelyAsync(
        Func<CancellationToken, Task> restoreAsync,
        string operationName,
        CancellationToken token)
    {
        try
        {
            await restoreAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            _logger.LogError(operationName, e);
        }
    }

    private async Task RestoreSearchHistoryAsync(CancellationToken token)
    {
        try
        {
            await foreach (var page in _searchHistoryPersistentManager
                               .StreamPagesAsync(token: token)
                               .ConfigureAwait(false))
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    _isRestoringSearchHistory = true;
                    try
                    {
                        foreach (var entry in page)
                        {
                            token.ThrowIfCancellationRequested();
                            if (_editedSearchHistoryKeys?.Contains(entry.Key) is not true)
                                SearchHistoryEntries.Add(entry);
                        }
                    }
                    finally
                    {
                        _isRestoringSearchHistory = false;
                    }
                });
            }
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _editedSearchHistoryKeys = null;
            });
        }
    }

    private async Task RestoreDownloadHistoryAsync(CancellationToken token)
    {
        try
        {
            await Task.WhenAll(
                    RestoreSourceAsync(_downloadHistoryPersistentManager.StreamTaskGroupsAsync(token: token)),
                    RestoreSourceAsync(_subscriptionDownloadHistoryPersistentManager.StreamTaskGroupsAsync(token: token)))
                .ConfigureAwait(false);

            return;

            async Task RestoreSourceAsync(IAsyncEnumerable<IDownloadTaskGroup> source)
            {
                await foreach (var taskGroup in source.ConfigureAwait(false))
                {
                    var isOwnedByDownloadManager = false;
                    try
                    {
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            token.ThrowIfCancellationRequested();
                            if (taskGroup.DatabaseEntry is SubscriptionDownloadHistoryEntry
                                {
                                    WorkSubscriptionId: var workSubscriptionId
                                } && _removedWorkSubscriptionIds.Contains(workSubscriptionId))
                                return;
                            if (_removedDownloadHistoryKeys.Contains(taskGroup.Key))
                                return;

                            _isRestoringDownloadHistory = true;
                            try
                            {
                                isOwnedByDownloadManager = DownloadManager.TryRestoreTask(taskGroup);
                            }
                            finally
                            {
                                _isRestoringDownloadHistory = false;
                            }
                        });
                    }
                    finally
                    {
                        if (!isOwnedByDownloadManager)
                            taskGroup.Dispose();
                    }
                }
            }
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _isDownloadHistoryRestoreCompleted = true;
                _removedDownloadHistoryKeys.Clear();
            });
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        if (_isDisposed)
            return;

        _isDisposed = true;
        _searchRestoreCancellationTokenSource.Cancel();
        _downloadRestoreCancellationTokenSource.Cancel();
        SearchHistoryEntries.CollectionChanged -= OnSearchHistoryCollectionChanged;
        DownloadManager.QueuedTasks.CollectionChanged -= OnDownloadHistoryCollectionChanged;
        DownloadManager.Dispose();
        _searchRestoreCancellationTokenSource.Dispose();
        _downloadRestoreCancellationTokenSource.Dispose();
    }
}
