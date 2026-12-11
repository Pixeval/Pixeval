// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.ComponentModel;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using Mako.Global.Enum;
using Mako.Model;
using Pixeval.Controls;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.Views.Entry;
using Pixeval.Views.Viewers;

namespace Pixeval.Views.Work;

public class WorkItem : EntryItem, IWorkAnimatable
{
    protected void AttachIllustrationMenu(Control target, Image thumbnail)
    {
        var menu = new IllustrationItemMenu();
        menu.Opening += WorkMenu_OnOpening;
        menu.BookmarkItem.ContextRequested += AddToBookmark_OnRightClick;
        menu.OpenUserItem.Click += OpenUserInfoPage_OnClicked;
        menu.BlockAuthorItem.Click += BlockAuthor_OnClicked;
        menu.SeriesItem.Click += OpenSeriesPage_OnClicked;
        menu.FollowAuthorItem.CommandParameter = this;
        menu.CopyThumbnailItem.CommandParameter = thumbnail;
        menu.CopyThumbnailItem[!IsEnabledProperty] = thumbnail[!Source.LoadedProperty];
        target.ContextMenu = menu;
    }

    internal virtual void Recycle()
    {
        foreach (var descendant in this.GetLogicalDescendants())
            if (descendant is Control { ContextMenu: { } menu })
                menu.Close();

        if (ElementComposition.GetElementVisual(this) is { } visual)
        {
            visual.StopAnimation(nameof(CompositionVisual.Opacity));
            visual.Opacity = 1;
        }

        DataContext = null;
    }

    public event EventHandler<Control, IWorkViewModel>? RequestOpenUserInfoPage;

    public event EventHandler<Control, IWorkViewModel>? RequestAddToBookmark;

    public event EventHandler<Control, IWorkViewModel>? RequestBlockAuthor;

    protected void WorkMenu_OnOpening(object? sender, CancelEventArgs e)
    {
        // Let the same context request bubble to the list's selection menu.
        e.Cancel = this.FindAncestorOfType<WorkListBox>()?.HasMultipleSelection is true;
        if (!e.Cancel && DataContext is IWorkViewModel work)
            work.FollowAuthorCommand.NotifyCanExecuteChanged();
    }

    protected void AddToBookmark_OnRightClick(object? sender, ContextRequestedEventArgs e)
    {
        RequestAddToBookmark?.Invoke(this, (IWorkViewModel) DataContext!);
    }

    protected void OpenUserInfoPage_OnClicked(object? sender, RoutedEventArgs e)
    {
        RequestOpenUserInfoPage?.Invoke(this, (IWorkViewModel) DataContext!);
    }

    protected void BlockAuthor_OnClicked(object? sender, RoutedEventArgs e)
    {
        RequestBlockAuthor?.Invoke(this, (IWorkViewModel) DataContext!);
    }

    protected void OpenSeriesPage_OnClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: IWorkViewModel { Entry: WorkBase { Series: { } series } work } }
            || TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;

        viewContainer.CreateSeriesPage(
            work is Novel ? SimpleWorkType.Novel : SimpleWorkType.Illustration,
            series.Id);
    }

    public void StartAnimation()
    {
        if (ElementComposition.GetElementVisual(this) is not { } visual)
            return;
        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 0, new LinearEasing());
        animation.InsertKeyFrame(1f, 1, new LinearEasing());
        animation.Duration = TimeSpan.FromSeconds(0.3);
        visual.StartAnimation(nameof(CompositionVisual.Opacity), animation);
    }
}
