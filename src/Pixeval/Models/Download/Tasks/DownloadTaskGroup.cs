// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Mako.Model;
using Misaki;
using Pixeval.Download;
using Pixeval.Models.Database;
using Pixeval.Utilities;
using Pixeval.ViewModels;

namespace Pixeval.Models.Download.Tasks;

public abstract partial class DownloadTaskGroup(DownloadHistoryEntryBase entry) : ViewModelBase, IDownloadTaskGroup
{
    private readonly SemaphoreSlim _afterAllDownloadLock = new(1, 1);
    private readonly Lock _statisticsLock = new();
    private readonly Dictionary<DownloadState, int> _stateCounts = [];
    private double _totalProgress;

    public DownloadHistoryEntryBase DatabaseEntry { get; } = entry;

    public abstract ValueTask InitializeTaskGroupAsync();

    public string Id => DatabaseEntry.Entry.Id;

    protected DownloadTaskGroup(
        IArtworkInfo entry,
        string destination,
        int? workSubscriptionId = null) : this(DownloadHistoryEntryBase.Create(destination, entry, workSubscriptionId)) =>
        SetNotCreateFromEntry();

    /// <summary>
    /// 将<see cref="IsCreateFromEntry"/>设置为<see langword="false"/>以便启动。<br/>
    /// 具体逻辑查看<see cref="IsCreateFromEntry"/>文档。
    /// </summary>
    protected void SetNotCreateFromEntry()
    {
        if (!IsCreateFromEntry)
            return;
        IsCreateFromEntry = false;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is not nameof(CurrentState))
                return;
            // 子任务状态变化时，不一定需要任务组状态变化，也会进入此分支
            OnPropertyChanged(nameof(ActiveCount));
            OnPropertyChanged(nameof(CompletedCount));
            OnPropertyChanged(nameof(ErrorCount));
            var state = CurrentState;
            if (state is DownloadState.Running or DownloadState.Pending
                || (Count is not 0 && IsAllCompleted && !IsAfterAllDownloadCompleted))
                return;

            DatabaseEntry.State = state;
            DatabaseEntry.ErrorMessage = state is DownloadState.Error ? ErrorMessage : null;
            App.AppViewModel.HistoryPersistHelper.UpdateDownloadHistory(DatabaseEntry);
        };
        // 外部包裹了Task.Run
        AfterItemDownloadAsync += (_, _) => AllTasksDownloadedAsync();
        AfterAllDownloadAsync += AfterAllDownloadAsyncOverride;
    }

    protected async Task AllTasksDownloadedAsync()
    {
        await _afterAllDownloadLock.WaitAsync();
        try
        {
            if (!IsAllCompleted || IsAfterAllDownloadStarted || AfterAllDownloadAsync is null)
                return;

            IsAfterAllDownloadStarted = true;
            Dispatcher.UIThread.Invoke(() => IsPending = true);
            try
            {
                await AfterAllDownloadAsync.Invoke(this, CancellationTokenSource.Token);
                IsAfterAllDownloadCompleted = true;
                DatabaseEntry.State = DownloadState.Completed;
            }
            catch (TaskCanceledException)
            {
                // ignored
            }
            catch (Exception ex)
            {
                SetError(ex);
            }

            _ = Dispatcher.UIThread.Invoke(() => IsPending = false);
        }
        finally
        {
            _ = _afterAllDownloadLock.Release();
        }
    }

    /// <summary>
    /// 指示是否从<see cref="IWorkEntry"/>，而不是<see cref="EntryViewModel{T}"/>创建。<br/>
    /// 即从数据库加载的、并且没有启动过的任务组为<see langword="true"/>。<br/>
    /// 一旦启动过，此值将被设置为<see langword="false"/>。<br/>
    /// <br/>
    /// 此值相当于IsInitialized的作用，指示启动本下载任务的必要字段、事件订阅等是否已经被初始化。
    /// </summary>
    private bool IsCreateFromEntry { get; set; } = true;

    private bool IsAfterAllDownloadCompleted { get; set; }

    private bool IsAfterAllDownloadStarted { get; set; }

    private string? _errorMessage;

    protected abstract Task AfterAllDownloadAsyncOverride(DownloadTaskGroup sender, CancellationToken token = default);

    protected virtual void BeforeReset()
    {
    }

    /// <inheritdoc cref="DownloadHistoryEntry.Destination"/>
    public string TokenizedDestination => DatabaseEntry.Destination;

    public int Count => TasksSet.Count;

    public IReadOnlyList<string> Destinations => [.. TasksSet.Select(t => t.Destination)];

    protected IReadOnlyList<ImageDownloadTask> TasksSet => _tasksSet;

    private readonly List<ImageDownloadTask> _tasksSet = [];

    private bool _isDisposed;

    string IDownloadTaskBase.Destination => DatabaseEntry.Destination;

    public abstract string OpenLocalDestination { get; }

    public void Reset()
    {
        if (CurrentState is not (DownloadState.Completed or DownloadState.Error or DownloadState.Cancelled))
            return;
        IsProcessing = true;
        IsAfterAllDownloadCompleted = false;
        IsAfterAllDownloadStarted = false;
        _errorMessage = null;
        DatabaseEntry.ErrorMessage = null;
        OnPropertyChanged(nameof(ErrorMessage));
        BeforeReset();
        (CurrentState is DownloadState.Error
                ? TasksSet.Where(t => t.CurrentState is DownloadState.Error)
                : TasksSet)
            .ForEach(t => t.Reset());
        if (TasksSet.Count is 0)
            SetDatabaseState(DownloadState.Queued);
        if (CancellationTokenSource.IsCancellationRequested)
        {
            CancellationTokenSource.Dispose();
            CancellationTokenSource = new();
        }

        DownloadTryReset?.Invoke(this);
        IsProcessing = false;
    }

    public void Pause()
    {
        if (CurrentState is not (DownloadState.Queued or DownloadState.Running))
            return;
        IsProcessing = true;
        CancellationTokenSource.Cancel();
        if (TasksSet.Count is 0)
            SetDatabaseState(DownloadState.Paused);
        else
            TasksSet.ForEach(t => t.Pause());
        IsProcessing = false;
    }

    public void Resume()
    {
        IsProcessing = true;
        if (CancellationTokenSource.IsCancellationRequested)
        {
            CancellationTokenSource.Dispose();
            CancellationTokenSource = new();
        }

        if (TasksSet.Count is 0)
            SetDatabaseState(DownloadState.Queued);
        else
            TasksSet.ForEach(t => t.Resume());

        DownloadTryResume?.Invoke(this);
        IsProcessing = false;
    }

    /// <summary>
    /// 因为<see cref="DownloadState.Pending"/>只能变为<see cref="DownloadState.Cancelled"/>而不能变为<see cref="DownloadState.Paused"/>，所以只需要在此使用
    /// </summary>
    public void Cancel()
    {
        if (CurrentState is not (DownloadState.Paused or DownloadState.Pending or DownloadState.Running or DownloadState.Queued))
            return;
        IsProcessing = true;
        CancellationTokenSource.Cancel();
        if (TasksSet.Count is 0)
            SetDatabaseState(DownloadState.Cancelled);
        else
            TasksSet.ForEach(t => t.Cancel());
        IsProcessing = false;
    }

    public abstract void Delete();

    public DownloadToken GetToken() => new(this, CancellationTokenSource.Token);

    private CancellationTokenSource CancellationTokenSource { get; set; } = new();

    /// <summary>
    /// 本下载组是否处于<see cref="DownloadState.Pending"/>状态
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentState))]
    public partial bool IsPending { get; set; }

    [ObservableProperty]
    public partial bool IsProcessing { get; set; }

    public DownloadState CurrentState
    {
        get
        {
            if (IsCreateFromEntry)
                return DatabaseEntry.State;
            if (_errorMessage is not null)
                return DownloadState.Error;
            if (TasksSet.Count is 0)
                return IsPending ? DownloadState.Pending : DatabaseEntry.State;

            // Keep the controls for unfinished downloads available after a child fails.
            lock (_statisticsLock)
            {
                if (_stateCounts.GetValueOrDefault(DownloadState.Running) > 0)
                    return DownloadState.Running;
                if (_stateCounts.GetValueOrDefault(DownloadState.Queued) > 0)
                    return DownloadState.Queued;
                if (IsPending || _stateCounts.GetValueOrDefault(DownloadState.Pending) > 0)
                    return DownloadState.Pending;
                if (_stateCounts.GetValueOrDefault(DownloadState.Paused) > 0)
                    return DownloadState.Paused;
                if (_stateCounts.GetValueOrDefault(DownloadState.Cancelled) > 0)
                    return DownloadState.Cancelled;
                return _stateCounts.GetValueOrDefault(DownloadState.Error) > 0
                    ? DownloadState.Error
                    : DownloadState.Completed;
            }
        }
    }

    public event Func<ImageDownloadTask, Task>? ItemDownloadStartedAsync;

    public event Func<ImageDownloadTask, Task>? ItemDownloadStoppedAsync;

    public event Func<ImageDownloadTask, Task>? ItemDownloadErrorAsync;

    public event Func<ImageDownloadTask, CancellationToken, Task>? AfterItemDownloadAsync;

    public event Func<DownloadTaskGroup, CancellationToken, Task>? AfterAllDownloadAsync;

    private event Action<DownloadTaskGroup>? DownloadTryResume;

    private event Action<DownloadTaskGroup>? DownloadTryReset;

    protected void AddToTasksSet(ImageDownloadTask task)
    {
        var state = task.CurrentState;
        var progress = task.ProgressPercentage;
        lock (_statisticsLock)
        {
            _tasksSet.Add(task);
            _stateCounts[state] = _stateCounts.GetValueOrDefault(state) + 1;
            _totalProgress += progress;
        }

        task.AfterDownloadAsync += (x, t) => AfterItemDownloadAsync?.Invoke(x, t) ?? Task.CompletedTask;
        task.DownloadStartedAsync += x => ItemDownloadStartedAsync?.Invoke(x) ?? Task.CompletedTask;
        task.DownloadStoppedAsync += x => ItemDownloadStoppedAsync?.Invoke(x) ?? Task.CompletedTask;
        task.DownloadErrorAsync += x => ItemDownloadErrorAsync?.Invoke(x) ?? Task.CompletedTask;
        task.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(ImageDownloadTask.ProgressPercentage):
                    lock (_statisticsLock)
                    {
                        var current = task.ProgressPercentage;
                        _totalProgress += current - progress;
                        progress = current;
                    }
                    OnPropertyChanged(nameof(ProgressPercentage));
                    break;
                case nameof(ImageDownloadTask.CurrentState):
                    lock (_statisticsLock)
                    {
                        --_stateCounts[state];
                        state = task.CurrentState;
                        _stateCounts[state] = _stateCounts.GetValueOrDefault(state) + 1;
                    }
                    OnPropertyChanged(nameof(CurrentState));
                    break;
                case nameof(ImageDownloadTask.ErrorMessage):
                    OnPropertyChanged(nameof(ErrorMessage));
                    break;
            }
        };
    }

    private void SetDatabaseState(DownloadState state)
    {
        if (state is not DownloadState.Error)
        {
            _errorMessage = null;
            DatabaseEntry.ErrorMessage = null;
            OnPropertyChanged(nameof(ErrorMessage));
        }

        DatabaseEntry.State = state;
        App.AppViewModel.HistoryPersistHelper.UpdateDownloadHistory(DatabaseEntry);
        OnPropertyChanged(nameof(CurrentState));
    }

    private void SetError(Exception exception)
    {
        _errorMessage = exception.ToString();
        DatabaseEntry.State = DownloadState.Error;
        DatabaseEntry.ErrorMessage = _errorMessage;
        App.AppViewModel.HistoryPersistHelper.UpdateDownloadHistory(DatabaseEntry);
        OnPropertyChanged(nameof(ErrorMessage));
        OnPropertyChanged(nameof(CurrentState));
        OnPropertyChanged(nameof(ErrorCount));
    }

    public void SubscribeProgress(ChannelWriter<DownloadToken> writer)
    {
        DownloadTryResume += OnDownloadWrite;
        DownloadTryReset += OnDownloadWrite;

        return;
        void OnDownloadWrite(DownloadTaskGroup o) => writer.TryWrite(o.GetToken());
    }

    public string? ErrorMessage => _errorMessage
        ?? TasksSet.FirstOrDefault(task => task.ErrorMessage is not null)?.ErrorMessage
        ?? DatabaseEntry.ErrorMessage;

    public bool IsAllCompleted => CompletedCount == Count;

    public bool IsAnyError => CountInState(DownloadState.Error) > 0;

    public int ActiveCount
    {
        get
        {
            lock (_statisticsLock)
                return Count
                    - _stateCounts.GetValueOrDefault(DownloadState.Completed)
                    - _stateCounts.GetValueOrDefault(DownloadState.Error);
        }
    }

    public int CompletedCount => CountInState(DownloadState.Completed);

    public int ErrorCount => _errorMessage is not null ? 1 : CountInState(DownloadState.Error);

    private int CountInState(DownloadState state)
    {
        lock (_statisticsLock)
            return _stateCounts.GetValueOrDefault(state);
    }

    public double ProgressPercentage
    {
        get
        {
            if (IsCreateFromEntry)
                return DatabaseEntry.State is DownloadState.Queued ? 0 : 100;

            lock (_statisticsLock)
                return _stateCounts.GetValueOrDefault(DownloadState.Completed) == Count ? 100 : _totalProgress / Count;
        }
    }

    public IEnumerator<ISingleDownloadTaskBase> GetEnumerator() => TasksSet.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        if (_isDisposed)
            return;

        _isDisposed = true;
        CancellationTokenSource.Cancel();
        CancellationTokenSource.Dispose();
        foreach (var task in TasksSet)
            task.Dispose();
    }
}
