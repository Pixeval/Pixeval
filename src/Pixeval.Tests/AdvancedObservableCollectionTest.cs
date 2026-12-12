using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.Collections;
using Pixeval.Utilities;

namespace Pixeval.Tests;

[TestClass]
public sealed class AdvancedObservableCollectionTest
{
    private class SampleClass : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public virtual int Val
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged();
            }
        }

        public int GetPropertyChangedEventHandlerSubscriberLength()
        {
            return PropertyChanged is null ? 0 : PropertyChanged.GetInvocationList().Length;
        }

        public SampleClass(int val) => Val = val;

        private void OnPropertyChanged([CallerMemberName] string name = "") => PropertyChanged?.Invoke(this, new(name));
    }

    private class DerivedClass(int val) : SampleClass(val)
    {
        public override int Val { get => 101; set { } }
    }

    private sealed class SampleViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public SampleViewModel(SampleClass source)
        {
            Source = source;
            Source.PropertyChanged += SourceOnPropertyChanged;
        }

        public SampleClass Source { get; }

        public int Val => Source.Val;

        private void SourceOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(SampleClass.Val))
                PropertyChanged?.Invoke(this, new(nameof(Val)));
        }
    }

    private sealed class ControlledIncrementalSource : IIncrementalSource<int>, IDisposable
    {
        private readonly Lock _gate = new();
        private readonly List<Call> _calls = [];
        private TaskCompletionSource _callChanged = CreateCompletionSource();

        public int CallCount
        {
            get
            {
                lock (_gate)
                {
                    return _calls.Count;
                }
            }
        }

        public bool IsDisposed { get; private set; }

        public bool HasMoreItems { get; set; } = true;

        public async Task<IReadOnlyCollection<int>> GetPagedItemsAsync(int pageIndex, int pageSize, CancellationToken token = default)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            var call = new Call(pageIndex, pageSize);
            lock (_gate)
            {
                _calls.Add(call);
                _callChanged.SetResult();
                _callChanged = CreateCompletionSource();
            }

            return await call.Completion.Task.WaitAsync(token);
        }

        public void Dispose() => IsDisposed = true;

        public async Task<Call> WaitForCallAsync(int index)
        {
            while (true)
            {
                Task waitTask;
                lock (_gate)
                {
                    if (_calls.Count > index)
                        return _calls[index];

                    waitTask = _callChanged.Task;
                }

                await waitTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        private static TaskCompletionSource CreateCompletionSource() => new(TaskCreationOptions.RunContinuationsAsynchronously);

        public sealed class Call(int pageIndex, int pageSize)
        {
            public int PageIndex { get; } = pageIndex;

            public int PageSize { get; } = pageSize;

            public TaskCompletionSource<IReadOnlyCollection<int>> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    private static async Task AssertOperationCanceledAsync(Task task)
    {
        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        Assert.Fail("Expected the task to be canceled.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AppendingToFilteredViewOnlyChecksNewItems(bool reversed)
    {
        var source = new ObservableCollection<SampleClass>();
        using var view = new AdvancedObservableCollection<SampleClass>(source) { IsReversed = reversed };
        var checks = 0;
        view.Filters.Add(IFilter<SampleClass>.Create(item =>
        {
            ++checks;
            return item.Val % 2 is 0;
        }, false));

        for (var index = 0; index < 100; ++index)
            source.Add(new SampleClass(index));

        Assert.AreEqual(source.Count, checks);
        var expected = source.Where(item => item.Val % 2 is 0);
        Assert.AreSequenceEqual(reversed ? expected.Reverse() : expected, view);

        view.Filters.Clear();
        Assert.AreSequenceEqual(reversed ? source.Reverse() : source, view);
    }

    [TestMethod]
    public void LiveViewSkipsFiltersForUnobservedProperties()
    {
        var item = new SampleClass(1);
        using var view = new AdvancedObservableCollection<SampleClass>([item], true);
        var checks = 0;
        view.Filters.Add(IFilter<SampleClass>.Create(_ =>
        {
            ++checks;
            return true;
        }, false));

        checks = 0;
        item.Val = 2;
        Assert.AreEqual(0, checks);
    }

    [TestMethod]
    public void Test_SourceNcc_CollectionChanged_Add()
    {
        // Create ref list with all test items:
        var refList = new List<SampleClass>();
        for (var e = 0; e < 100; e++)
        {
            refList.Add(new SampleClass(e));
        }

        var col = new ObservableCollection<SampleClass>();
        var aoc = new AdvancedObservableCollection<SampleClass>(col, true);

        Assert.HasCount(0, col);
        Assert.HasCount(0, aoc);

        foreach (var item in refList)
        {
            col.Add(item);
        }

        Assert.IsNotEmpty(col);
        Assert.AreNotEqual(0, aoc.Count);

        Assert.HasCount(refList.Count, col);
        Assert.HasCount(refList.Count, aoc);

        // Make sure each item added to source is in the expected place in the view:
        for (var i = 0; i < refList.Count; i++)
        {
            var sourceItem = col[i];
            var collectionViewItem = aoc[i];

            Assert.AreEqual(sourceItem.Val, collectionViewItem.Val);
        }

        // Check if subscribed to all items:
        foreach (var item in refList)
        {
            Assert.AreEqual(1, item.GetPropertyChangedEventHandlerSubscriberLength());
        }

        // Add a filter and item to filter
        var itemToFilter = new SampleClass(1000);
        aoc.Filters.Add(IFilter<SampleClass>.Create(x => !Filter(x), false));
        col.Add(itemToFilter);

        var filteredItemInAoc = aoc.FirstOrDefault(Filter);
        Assert.IsNull(filteredItemInAoc, $"Filtered item unexpectedly included in collection view: {filteredItemInAoc?.Val}.");

        _ = col.Remove(itemToFilter);

        // With filter set, create and add an item that isn't filtered
        var itemToNotFilter = new SampleClass(itemToFilter.Val + 1);
        col.Add(itemToNotFilter);

        var addedItemInAoc = aoc.FirstOrDefault(x => x.Val == itemToNotFilter.Val);

        Assert.IsNotNull(addedItemInAoc, $"Unfiltered item unexpectedly filtered out of collection view: {addedItemInAoc?.Val}.");

        // Ensure added (not filtered) item is added to the last position in view.
        var indexOfNotFilteredItemInAoc = aoc.IndexOf(addedItemInAoc);
        Assert.AreEqual(aoc.Count - 1, indexOfNotFilteredItemInAoc, "Unfiltered item added to source collection not last in view.");
        return;
        bool Filter(SampleClass x) => x.Val == itemToFilter.Val;
    }

    [TestMethod]
    public void Test_SourceNcc_CollectionChanged_Remove()
    {
        // Create ref list with all test items:
        var refList = new List<SampleClass>();
        for (var e = 0; e < 100; e++)
        {
            refList.Add(new(e));
        }

        var col = new ObservableCollection<SampleClass>();
        var aoc = new AdvancedObservableCollection<SampleClass>(col, true);

        // Add all items to collection:
        foreach (var item in refList)
        {
            col.Add(item);
        }

        while (col.Count > 0)
        {
            col.RemoveAt(0);
        }

        // Check if unsubscribed from all items:
        foreach (var item in refList)
        {
            Assert.AreEqual(0, item.GetPropertyChangedEventHandlerSubscriberLength());
        }
    }

    [TestMethod]
    public void Test_DerivedTypesInList()
    {
        // Create ref list with elements of different types:
        var refList = new List<SampleClass>();
        for (var e = 0; e < 100; e++)
        {
            if (e % 2 == 1)
            {
                refList.Add(new SampleClass(e));
            }
            else
            {
                refList.Add(new DerivedClass(e));
            }
        }
        var col = new ObservableCollection<SampleClass>();

        // Add all items to collection:
        foreach (var item in refList)
        {
            col.Add(item);
        }

        // Sort elements using a property that is overriden in the derived class
        var aoc = new AdvancedObservableCollection<SampleClass>(col, true);
        aoc.SortDescriptions.Add(ISortDescription<SampleClass>.Create(t => t.Val, true));
    }

    [TestMethod]
    public void Test_Adaptor_UsesFactoryForViewAndSourceSeparately()
    {
        var col = new ObservableCollection<SampleClass>();
        var adaptor = new AdvancedObservableAdaptor<SampleClass, SampleViewModel>(col, item => new(item), true);

        var sourceItem = new SampleClass(1);
        adaptor.Add(sourceItem);
        Assert.HasCount(1, col);
        Assert.AreEqual(1, adaptor.Count);
        _ = Assert.IsInstanceOfType<SampleViewModel>(adaptor[0]);
        Assert.AreSame(adaptor[0], ((IList) adaptor)[0]);
        Assert.IsTrue(((IList) adaptor).IsReadOnly);

        adaptor.Filters.Add(IFilter<SampleViewModel>.Create(new HashSet<string> { nameof(SampleViewModel.Val) }, item => item.Val > 1, false));
        Assert.AreEqual(0, adaptor.Count);

        sourceItem.Val = 2;
        Assert.AreEqual(1, adaptor.Count);
        Assert.AreEqual(2, adaptor[0].Val);

        var replacement = new SampleClass(3);
        col[0] = replacement;
        Assert.AreSame(replacement, col[0]);
        Assert.AreSame(replacement, adaptor[0].Source);
        Assert.AreEqual(3, adaptor[0].Val);
    }

    [TestMethod]
    public void Test_Adaptor_IsReversed_ReordersAndTracksInsertions()
    {
        var col = new ObservableCollection<SampleClass>
        {
            new(1),
            new(2),
            new(3)
        };

        var adaptor = new AdvancedObservableAdaptor<SampleClass, SampleViewModel>(col, item => new(item));
        Assert.AreSequenceEqual((int[]) [1, 2, 3], adaptor.Select(item => item.Val).ToArray());

        adaptor.IsReversed = true;
        Assert.AreSequenceEqual((int[]) [3, 2, 1], adaptor.Select(item => item.Val).ToArray());

        col.Insert(0, new(0));
        Assert.AreSequenceEqual((int[]) [3, 2, 1, 0], adaptor.Select(item => item.Val).ToArray());
    }

    [TestMethod]
    public void Test_Collection_IsReversed_ReordersAndTracksInsertions()
    {
        var col = new ObservableCollection<SampleClass>
        {
            new(1),
            new(2),
            new(3)
        };

        var aoc = new AdvancedObservableCollection<SampleClass>(col);
        Assert.AreSequenceEqual((int[]) [1, 2, 3], aoc.Select(item => item.Val).ToArray());

        aoc.IsReversed = true;
        Assert.AreSequenceEqual((int[]) [3, 2, 1], aoc.Select(item => item.Val).ToArray());

        col.Insert(0, new(0));
        Assert.AreSequenceEqual((int[]) [3, 2, 1, 0], aoc.Select(item => item.Val).ToArray());
    }

    [TestMethod]
    public void Test_Collection_Range_ResetsWhenSourceChanges()
    {
        var col = new ObservableCollection<SampleClass>
        {
            new(1),
            new(2),
            new(3),
            new(4),
            new(5)
        };

        var aoc = new AdvancedObservableCollection<SampleClass>(col)
        {
            Range = 1..4
        };
        var changes = new List<NotifyCollectionChangedEventArgs>();
        aoc.CollectionChanged += (_, e) => changes.Add(e);

        col.Insert(0, new(0));
        col.Insert(3, new(30));
        col.RemoveAt(2);

        Assert.AreSequenceEqual((int[]) [1, 30, 3], aoc.Select(item => item.Val).ToArray());
        Assert.HasCount(3, changes);
        Assert.IsTrue(changes.All(change => change.Action is NotifyCollectionChangedAction.Reset));
    }

    [TestMethod]
    public void Test_Collection_Range_AppliesBeforeFilterAndSort()
    {
        var col = new ObservableCollection<SampleClass>
        {
            new(4),
            new(3),
            new(2),
            new(1),
            new(0)
        };

        var aoc = new AdvancedObservableCollection<SampleClass>(col)
        {
            Range = 1..4
        };
        aoc.Filters.Add(IFilter<SampleClass>.Create(item => item.Val is not 2, false));
        aoc.SortDescriptions.Add(ISortDescription<SampleClass>.Create(item => item.Val, true));

        Assert.AreSequenceEqual((int[]) [3, 1], aoc.Select(item => item.Val).ToArray());
    }

    [TestMethod]
    public void Test_Adaptor_Range_AppliesBeforeFilterAndSort()
    {
        var col = new ObservableCollection<SampleClass>
        {
            new(4),
            new(3),
            new(2),
            new(1),
            new(0)
        };

        var adaptor = new AdvancedObservableAdaptor<SampleClass, SampleViewModel>(col, item => new(item))
        {
            Range = 1..4
        };
        adaptor.Filters.Add(IFilter<SampleViewModel>.Create(item => item.Val is not 2, false));
        adaptor.SortDescriptions.Add(ISortDescription<SampleViewModel>.Create(item => item.Val, true));

        Assert.AreSequenceEqual((int[]) [3, 1], adaptor.Select(item => item.Val).ToArray());
    }

    [TestMethod]
    public void Test_Adaptor_Range_UsesViewIndexForInsertAndRemove()
    {
        var col = new ObservableCollection<SampleClass>
        {
            new(0),
            new(1),
            new(2),
            new(3)
        };

        var adaptor = new AdvancedObservableAdaptor<SampleClass, SampleViewModel>(col, item => new(item))
        {
            Range = 1..3
        };

        adaptor.Insert(1, new(10));
        adaptor.RemoveAt(0);

        Assert.AreSequenceEqual((int[]) [0, 10, 2, 3], col.Select(item => item.Val).ToArray());
        Assert.AreSequenceEqual((int[]) [10, 2], adaptor.Select(item => item.Val).ToArray());
    }

    [TestMethod]
    public void Test_Collection_Range_AllowsIncrementalChangesWhenInactive()
    {
        var col = new ObservableCollection<SampleClass>
        {
            new(1)
        };

        var aoc = new AdvancedObservableCollection<SampleClass>(col);
        NotifyCollectionChangedEventArgs? change = null;
        aoc.CollectionChanged += (_, e) => change = e;

        col.Add(new(2));

        Assert.IsNotNull(change);
        Assert.AreEqual(NotifyCollectionChangedAction.Add, change.Action);
        Assert.AreEqual(1, change.NewStartingIndex);
    }

    [TestMethod]
    public void Test_AdvancedObservableCollection_DisposeDetachesSourceSubscription()
    {
        var source = new ObservableCollection<SampleClass>
        {
            new(1)
        };
        var view = new AdvancedObservableCollection<SampleClass>(source);

        view.Dispose();
        source.Add(new(2));

        Assert.AreEqual(1, view.Count);
    }

    [TestMethod]
    public void Test_AdvancedObservableCollection_SourceSubscriptionIsWeak()
    {
        var source = new ObservableCollection<SampleClass>();
        var weakView = CreateWeakView(source);

        ForceGarbageCollection();

        Assert.IsFalse(weakView.IsAlive);
        source.Add(new(1));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateWeakView(ObservableCollection<SampleClass> source)
    {
        var view = new AdvancedObservableCollection<SampleClass>(source);
        return new WeakReference(view);
    }

    private static void ForceGarbageCollection()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    [TestMethod]
    public async Task Test_IncrementalLoadingCollection_CoalescesConcurrentLoads()
    {
        var source = new ControlledIncrementalSource();
        var collection = new IncrementalLoadingCollection<int>(source, 3);

        var first = collection.LoadMoreItemsAsync(0);
        var call = await source.WaitForCallAsync(0);
        var second = collection.LoadMoreItemsAsync(0);
        var third = collection.LoadMoreItemsAsync(0);

        Assert.AreEqual(1, source.CallCount);

        call.Completion.SetResult([1, 2, 3]);
        Assert.AreSequenceEqual((int[]) [3, 3, 3], await Task.WhenAll(first, second, third));
        Assert.AreSequenceEqual((int[]) [1, 2, 3], collection.ToArray());
        Assert.IsTrue(collection.HasMoreItems);
    }

    [TestMethod]
    public async Task Test_IncrementalLoadingCollection_CancelingDuplicateWaitDoesNotCancelSharedLoad()
    {
        var source = new ControlledIncrementalSource();
        var collection = new IncrementalLoadingCollection<int>(source, 3);

        var first = collection.LoadMoreItemsAsync(0);
        var call = await source.WaitForCallAsync(0);
        using var cts = new CancellationTokenSource();
        var second = collection.LoadMoreItemsAsync(0, cts.Token);

        await cts.CancelAsync();
        await AssertOperationCanceledAsync(second);

        Assert.AreEqual(1, source.CallCount);

        call.Completion.SetResult([1, 2, 3]);
        Assert.AreEqual(3, await first);
        Assert.AreSequenceEqual((int[]) [1, 2, 3], collection.ToArray());
        Assert.IsTrue(collection.HasMoreItems);
    }

    [TestMethod]
    public async Task Test_IncrementalLoadingCollection_CancelingCallerDoesNotCancelSharedLoad()
    {
        var source = new ControlledIncrementalSource();
        var collection = new IncrementalLoadingCollection<int>(source, 3);
        using var cts = new CancellationTokenSource();

        var canceledLoad = collection.LoadMoreItemsAsync(0, cts.Token);
        var canceledCall = await source.WaitForCallAsync(0);
        await cts.CancelAsync();

        await AssertOperationCanceledAsync(canceledLoad);
        Assert.IsEmpty(collection);
        Assert.IsTrue(collection.HasMoreItems);
        Assert.AreEqual(0, canceledCall.PageIndex);

        var sharedLoad = collection.LoadMoreItemsAsync(0);
        Assert.AreEqual(1, source.CallCount);
        canceledCall.Completion.SetResult([1, 2, 3]);

        Assert.AreEqual(3, await sharedLoad);
        Assert.AreEqual(0, canceledCall.PageIndex);
        Assert.AreSequenceEqual((int[]) [1, 2, 3], collection.ToArray());
    }

    [TestMethod]
    public async Task Test_IncrementalLoadingCollection_UsesSourceHasMoreItemsForEmptyPage()
    {
        var source = new ControlledIncrementalSource();
        var collection = new IncrementalLoadingCollection<int>(source, 3);

        var first = collection.LoadMoreItemsAsync(0);
        var firstCall = await source.WaitForCallAsync(0);
        firstCall.Completion.SetResult([]);

        Assert.AreEqual(0, await first);
        Assert.IsTrue(collection.HasMoreItems);

        source.HasMoreItems = false;
        var second = collection.LoadMoreItemsAsync(0);
        var secondCall = await source.WaitForCallAsync(1);
        secondCall.Completion.SetResult([]);

        Assert.AreEqual(0, await second);
        Assert.IsFalse(collection.HasMoreItems);
    }

    [TestMethod]
    public async Task Test_IncrementalLoadingCollection_DisposeCancelsLoadAndSource()
    {
        var source = new ControlledIncrementalSource();
        var collection = new IncrementalLoadingCollection<int>(source, 3);

        var loading = collection.LoadMoreItemsAsync(0);
        _ = await source.WaitForCallAsync(0);

        collection.Dispose();

        await AssertOperationCanceledAsync(loading);
        Assert.IsTrue(source.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => collection.LoadMoreItemsAsync(0));
    }

    [TestMethod]
    public void Test_IncrementalLoadingCollection_SharedRefDisposesOnlyLastOwner()
    {
        var source = new ControlledIncrementalSource();
        var collection = new IncrementalLoadingCollection<int>(source, 3);
        var firstOwner = new object();
        var secondOwner = new object();
        var shared = new SharedRef<IncrementalLoadingCollection<int>>(collection, firstOwner);
        _ = shared.MakeShared(secondOwner);

        Assert.IsFalse(shared.TryDispose(firstOwner));
        Assert.IsFalse(source.IsDisposed);
        Assert.IsTrue(shared.TryDispose(secondOwner));
        Assert.IsTrue(source.IsDisposed);
    }
}
