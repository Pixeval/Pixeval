// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Threading;
using Misaki;
using Pixeval.Download;
using SQLite;

namespace Pixeval.Models.Database;

public abstract class DownloadHistoryEntryBase : ArtworkHistoryEntry
{
    private readonly Lock _pageExtensionsLock = new();
    private string?[]? _pendingPageExtensions;

    protected DownloadHistoryEntryBase(string destination, IArtworkInfo entry) : base(entry)
    {
        Destination = destination;
    }

    protected DownloadHistoryEntryBase() : base(null)
    {
    }

    /// <summary>
    /// 数据库记录中，此属性不会变为<see cref="DownloadState.Running"/>或<see cref="DownloadState.Pending"/>（而是由外部ViewModel使用）
    /// </summary>
    public DownloadState State { get; set; }

    /// <inheritdoc cref="IDownloadTaskBase.Destination" />
    public abstract string Destination { get; init; }

    /// <summary>
    /// 此任务的格式令牌
    /// </summary>
    public string? FormatToken { get; set; }

    /// <summary>
    /// 单页下载在原作品中的页码，从零开始。
    /// </summary>
    public int? PageIndex { get; set; }

    /// <summary>
    /// 兼容曾将单页动图格式保存在 <see cref="FormatToken"/> 中的记录。
    /// </summary>
    public bool IsAnimationPage { get; set; }

    /// <summary>
    /// 下载动画页时使用的格式。
    /// </summary>
    public string? AnimationFormatToken { get; set; }

    /// <summary>
    /// 保存到磁盘的文件扩展名，按页序换行分隔。帧目录另外保存其中每帧的扩展名。
    /// </summary>
    public string? PageExtensions
    {
        get
        {
            lock (_pageExtensionsLock)
            {
                if (_pendingPageExtensions is { } pages)
                {
                    field = string.Join('\n', pages);
                    _pendingPageExtensions = null;
                }
                return field;
            }
        }
        set
        {
            lock (_pageExtensionsLock)
            {
                field = value;
                _pendingPageExtensions = null;
            }
        }
    }

    internal void UpdatePageExtension(string?[] pages, int index, string extension)
    {
        lock (_pageExtensionsLock)
        {
            pages[index] = extension;
            _pendingPageExtensions = pages;
        }
    }

    public string? ErrorMessage { get; set; }

    public static DownloadHistoryEntryBase Create(
        string destination,
        IArtworkInfo entry,
        int? workSubscriptionId = null) =>
        workSubscriptionId switch
        {
            null => new DownloadHistoryEntry(destination, entry),
            > 0 and var id => new SubscriptionDownloadHistoryEntry(destination, entry, id),
            _ => throw new ArgumentOutOfRangeException(nameof(workSubscriptionId))
        };

    [Ignore]
    public DownloadTaskKey DownloadTaskKey => this switch
    {
        DownloadHistoryEntry entry => DownloadTaskKey.CreateOrdinary(entry.Destination),
        SubscriptionDownloadHistoryEntry entry => DownloadTaskKey.CreateSubscription(
            entry.Destination,
            entry.WorkSubscriptionId,
            entry.ArtworkId),
        _ => throw new NotSupportedException(GetType().FullName)
    };
}
