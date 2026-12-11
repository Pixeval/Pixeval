// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mako.Model;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.Views.ViewContainers;

namespace Pixeval.Views.Work;

public partial class NovelItem : WorkItem
{
    public NovelItem() => InitializeComponent();

    internal override void Recycle()
    {
        base.Recycle();
        DescriptionBlock.Opacity = 0;
        CoverImage.Opacity = 1;
    }

    private void TagButton_OnClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Tag tag } && DataContext is NovelItemViewModel vm)
            TopLevel.GetTopLevel(this)?.ViewContainer?.SearchWorkTag(vm.Entry, tag);
    }

    private void AuthorButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is NovelItemViewModel vm)
            TopLevel.GetTopLevel(this)?.ViewContainer?.SearchWorkAuthor(vm.Entry, vm.Entry.User);
    }

    private void InputElement_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        CoverImage.Opacity = 0;
        DescriptionBlock.Opacity = 1;
    }

    private void InputElement_OnPointerExited(object? sender, PointerEventArgs e)
    {
        DescriptionBlock.Opacity = 0;
        CoverImage.Opacity = 1;
    }
}
