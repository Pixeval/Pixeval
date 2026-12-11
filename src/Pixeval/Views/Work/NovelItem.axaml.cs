// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mako.Global.Enum;
using Mako.Model;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.Views.Search;
using Pixeval.Views.Viewers;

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
        if (sender is not Control { DataContext: Tag tag })
            return;
        if (TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;
        App.AppViewModel.HistoryPersistHelper.RememberPixivTagTranslation(tag.Name, tag.TranslatedName);
        App.AppViewModel.HistoryPersistHelper.AddSearchHistory(tag.Name);
        viewContainer.NavigateTo(new WorkSearchResultPage(tag.Name, SimpleWorkType.Novel));
    }

    private void AuthorButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: NovelItemViewModel vm })
            return;
        if (TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;
        viewContainer.CreateUserPage(vm.Entry.User.Id);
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
