// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Emaki;
using Emaki.TagTranslation;
using Microsoft.Extensions.DependencyInjection;
using Misaki;
using Pixeval.Models.Galleries;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.Views.ViewContainers;

namespace Pixeval.Views.Work;

public partial class GalleryItem : WorkItem
{
    private EHentaiTagService? _tagService;
    private int _tagVersion;

    public static FuncValueConverter<ITag, string?> TagNameConverter { get; } =
        new(tag => string.IsNullOrWhiteSpace(tag?.TranslatedName) ? tag?.Name : tag.TranslatedName);

    public GalleryItem()
    {
        InitializeComponent();
        AttachIllustrationMenu(MenuTarget, ThumbnailImage);
        DataContextChanged += OnWorkChanged;
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        SetTagSource(true);
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        SetTagSource(false);
        base.OnUnloaded(e);
    }

    private void OnWorkChanged(object? sender, EventArgs e)
    {
        AuthorScroller.Offset = default;
        LanguageScroller.Offset = default;
        SetTagSource(IsLoaded);
    }

    private void SetTagSource(bool loaded)
    {
        ++_tagVersion;
        if (_tagService is not null)
            _tagService.TranslationChanged -= OnTranslationChanged;
        _tagService = null;
        if (!loaded || DataContext is not IllustrationItemViewModel { Entry: var entry })
        {
            TagLinks.ItemsSource = null;
            LanguageLinks.ItemsSource = null;
            return;
        }

        if (entry is not Gallery { TagNames.Count: > 0 }
            || App.AppViewModel?.AppServiceProvider?.GetService<EHentaiTagService>() is not { } service)
        {
            SetTagLinks(entry.Tags, null);
            return;
        }

        _tagService = service;
        _tagService.TranslationChanged += OnTranslationChanged;
        _ = RefreshTranslationsAsync();
    }

    private void OnTranslationChanged() => Dispatcher.UIThread.Post(() => _ = RefreshTranslationsAsync());

    private async Task RefreshTranslationsAsync()
    {
        if (_tagService is null || DataContext is not IllustrationItemViewModel { Entry: Gallery gallery })
            return;

        var version = ++_tagVersion;
        var loading = _tagService.PrepareDatabaseAsync();
        var showOriginal = !loading.IsCompletedSuccessfully;
        if (showOriginal)
            SetTagLinks(gallery.Tags, null);

        var database = await loading;
        if (version == _tagVersion && (!showOriginal || database is not null))
            SetTagLinks(gallery.Tags, database);
    }

    private void SetTagLinks(ILookup<ITagCategory, ITag> tags, TagDatabase? database)
    {
        LanguageLinks.ItemsSource = tags
            .Where(group => group.Key.Name is "language")
            .SelectMany(group => group)
            .DistinctBy(tag => tag.Name)
            .Select(tag => EHentaiTagService.TranslateTag(tag, database))
            .ToArray();
        TagLinks.ItemsSource = tags
            .Where(group => group.Key.Name is not "artist" and not "language" and not "reclass")
            .SelectMany(group => group)
            .DistinctBy(tag => (tag.Category.Name, tag.Name))
            .Take(6)
            .Select(tag => EHentaiTagService.TranslateTag(tag, database))
            .ToArray();
    }

    private void SearchLink_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not IllustrationItemViewModel model || TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;

        e.Handled = true;
        switch ((sender as Button)?.DataContext)
        {
            case IUser user:
                viewContainer.SearchWorkAuthor(model.Entry, user);
                break;
            case ITag tag:
                viewContainer.SearchWorkTag(model.Entry, tag);
                break;
        }
    }
}

internal sealed class GallerySearchButton : Button
{
    protected override Type StyleKeyOverride => typeof(Button);

    // Let the list handle modifier clicks and clicks in selection mode.
    private bool IsSelectionGesture(KeyModifiers modifiers) =>
        (modifiers & (KeyModifiers.Control | KeyModifiers.Shift)) is not KeyModifiers.None
        || this.FindAncestorOfType<WorkListBox>()?.SelectionMode.HasFlag(SelectionMode.Multiple) is true;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!IsSelectionGesture(e.KeyModifiers))
            base.OnPointerPressed(e);
    }

    protected override void OnTapped(TappedEventArgs e) => e.Handled = !IsSelectionGesture(e.KeyModifiers);

    protected override void OnDoubleTapped(TappedEventArgs e) => e.Handled = !IsSelectionGesture(e.KeyModifiers);
}
