// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Emaki;
using Mako.Global.Enum;
using Mako.Model;
using Microsoft.Extensions.DependencyInjection;
using Misaki;
using Pixeval.I18N;
using Pixeval.Models.Database;
using Pixeval.Models.Galleries;
using Pixeval.Models.Options;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.ViewModels.Search;
using Pixeval.Views.Capability;
using Pixeval.Views.Viewers;

namespace Pixeval.Views.Search;

public partial class SearchPage : IconContentPage
{
    private const string SearchTextBoxPart = "PART_TextBox";
    private const string SearchSelectingItemsControlPart = "PART_SelectingItemsControl";
    private static readonly TimeSpan _SearchTagCompletionDelay = TimeSpan.FromMilliseconds(300);

    private TextBox? _searchTextBox;
    private SelectingItemsControl? _searchSuggestionItemsControl;
    private IReadOnlyList<SearchCompletionItem> _searchCompletionItems = [];
    private CancellationTokenSource? _searchCompletionCancellationTokenSource;
    private int _searchCompletionUpdateVersion;
    private bool _isUpdatingSearchCompletions;
    private string? _searchCompletionSource;

    public SearchPage()
    {
        InitializeComponent();
        SearchAutoCompleteBox.AddHandler(KeyDownEvent, SearchAutoCompleteBox_OnKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>().TranslationChanged += OnTagTranslationChanged;
        App.AppViewModel.HistoryPersistHelper.PixivTagTranslationsChanged += OnTagTranslationChanged;
        if (DataContext is SearchPageViewModel viewModel)
            viewModel.PropertyChanged += OnSearchTargetChanged;
        RefreshSearchTarget();
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>().TranslationChanged -= OnTagTranslationChanged;
        App.AppViewModel.HistoryPersistHelper.PixivTagTranslationsChanged -= OnTagTranslationChanged;
        if (DataContext is SearchPageViewModel viewModel)
            viewModel.PropertyChanged -= OnSearchTargetChanged;
        ResetSearchCompletions();
        base.OnUnloaded(e);
    }

    private async void CopyButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var value = sender switch
        {
            Control { DataContext: SearchHistoryEntry entry } => entry.Value,
            Control { DataContext: string tag } => tag,
            _ => null
        };
        if (value is null
            || TopLevel.GetTopLevel(this) is not { ViewContainer: { } viewContainer, Clipboard: { } clipboard })
            return;

        await clipboard.SetTextAsync(value);
        viewContainer.ShowSuccess(I18NManager.GetResource(MiscResources.Copied));
    }

    private static void AddPinnedTagButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: SearchHistoryEntry { Platform: IPlatformInfo.Pixiv } entry })
            return;

        var pinnedTags = App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags;
        if (!pinnedTags.Contains(entry.Value))
            pinnedTags.Add(entry.Value);
        _ = App.AppViewModel.HistoryPersistHelper.SearchHistoryEntries.Remove(entry);
    }

    private static void UnpinButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: string tag })
            return;

        if (App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags.Remove(tag))
            App.AppViewModel.HistoryPersistHelper.AddSearchHistory(tag);
    }

    private void DeleteButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: SearchHistoryEntry entry })
            return;
        _ = App.AppViewModel.HistoryPersistHelper.SearchHistoryEntries.Remove(entry);
    }

    private void TrendingTagButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: TrendingTag tag })
            return;
        if (TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;
        if (DataContext is not SearchPageViewModel viewModel)
            return;

        App.AppViewModel.HistoryPersistHelper.RememberPixivTagTranslation(tag.Tag, tag.TranslatedName);
        viewContainer.NavigateTo(new WorkSearchResultPage(tag.Tag, viewModel.SelectedTrendingTagsType));
    }

    private void SearchButton_OnClick(object? sender, RoutedEventArgs e)
    {
        ExecuteSearch(SearchAutoCompleteBox.Text?.Trim(), AdvancedExpander.IsExpanded);
    }

    private void AdvancedOptionsTabControl_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TabbedPage
            {
                CurrentPage: SauceNaoSearchPage
                {
                    DataContext: SauceNaoSearchPageViewModel viewModel
                } page
            }
            || !SauceNaoSearchPageViewModel.IsApiKeyExisted)
            return;

        _ = KeyboardShortcut.TryExecutePaste(e, viewModel.PasteCommand, page);
    }

    private void SearchAutoCompleteBox_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Escape)
            ResetSearchCompletions();
        if (e.Key is not Key.Enter)
            return;

        if (SearchAutoCompleteBox.IsDropDownOpen && CommitSearchCompletion(SearchAutoCompleteBox.SelectedItem as SearchCompletionItem))
        {
            e.Handled = true;
            return;
        }

        ExecuteSearch(SearchAutoCompleteBox.Text?.Trim(), AdvancedExpander.IsExpanded);
        e.Handled = true;
    }

    private void SearchAutoCompleteBox_OnTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        DetachSearchSuggestionItemsControl();

        _searchTextBox =
            e.NameScope.Find<TextBox>(SearchTextBoxPart)
            ?? SearchAutoCompleteBox.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        _searchSuggestionItemsControl = e.NameScope.Find<SelectingItemsControl>(SearchSelectingItemsControlPart);
        if (_searchSuggestionItemsControl is not null)
        {
            _searchSuggestionItemsControl.AddHandler(
                InputElement.PointerPressedEvent,
                SearchSuggestionItemsControl_OnPointerPressed,
                RoutingStrategies.Bubble,
                handledEventsToo: true);
        }
    }

    private void DetachSearchSuggestionItemsControl()
    {
        if (_searchSuggestionItemsControl is not null)
        {
            _searchSuggestionItemsControl.RemoveHandler(
                InputElement.PointerPressedEvent,
                SearchSuggestionItemsControl_OnPointerPressed);
        }

        _searchSuggestionItemsControl = null;
    }

    private void SearchSuggestionItemsControl_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.Properties.IsLeftButtonPressed || e.Source is not Control source)
            return;

        var completion = source.GetSelfAndVisualAncestors()
            .OfType<Control>()
            .Select(control => control.DataContext)
            .OfType<SearchCompletionItem>()
            .FirstOrDefault();
        if (completion is not null)
        {
            var version = _searchCompletionUpdateVersion;
            Dispatcher.UIThread.Post(() =>
            {
                if (version == _searchCompletionUpdateVersion)
                    CommitSearchCompletion(completion);
            });
        }
    }

    private void SearchAutoCompleteBox_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (IsLoaded && !_isUpdatingSearchCompletions)
            UpdateSearchCompletions(SearchAutoCompleteBox.Text);
    }

    private void OnSearchTargetChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SearchPageViewModel.SelectedTarget))
            RefreshSearchTarget();
    }

    private void OnTagTranslationChanged() => Dispatcher.UIThread.Post(RefreshTagNames);

    private void RefreshTagNames()
    {
        if (DataContext is SearchPageViewModel viewModel)
            _ = viewModel.RefreshTagNamesAsync();
    }

    private void RefreshSearchTarget()
    {
        RefreshTagNames();
        ResetSearchCompletions();
        UpdateSearchCompletions(SearchAutoCompleteBox.Text);
    }

    private void SearchAutoCompleteBox_OnTapped(object? sender, TappedEventArgs e)
    {
        if (sender is AutoCompleteBox box)
            box.IsDropDownOpen = true;
    }

    private void UpdateSearchCompletions(string? text)
    {
        if (DataContext is not SearchPageViewModel viewModel)
            return;

        var source = text ?? "";
        if (string.Equals(source, _searchCompletionSource, StringComparison.Ordinal))
            return;

        _searchCompletionSource = source;
        CancelPendingSearchCompletions();
        _isUpdatingSearchCompletions = true;
        try
        {
            var normalized = source.Trim();
            if (viewModel.IsImageSearch || normalized.Length is 0 || TryGetGalleryId(normalized, out _))
            {
                SetSearchCompletionItems([]);
                return;
            }

            var immediateSuggestions = viewModel.IsPixiv ? CreateImmediateSearchCompletions(normalized) : [];
            SetSearchCompletionItems(immediateSuggestions);
            if (char.IsWhiteSpace(source[^1]))
                return;

            _searchCompletionCancellationTokenSource = new();
            _ = LoadTagCompletionsAsync(
                source,
                viewModel.SelectedTarget,
                immediateSuggestions,
                _searchCompletionUpdateVersion,
                _searchCompletionCancellationTokenSource.Token);
        }
        finally
        {
            _isUpdatingSearchCompletions = false;
        }
    }

    private static IReadOnlyList<SearchCompletionItem> CreateImmediateSearchCompletions(string normalized)
    {
        var suggestions = new List<SearchCompletionItem>();
        if (normalized.All(char.IsDigit))
        {
            suggestions.Add(new(
                SearchCompletionKind.OpenIllustration,
                I18NManager.GetResource(SearchResources.OpenId.Illustration),
                normalized));
            suggestions.Add(new(
                SearchCompletionKind.OpenNovel,
                I18NManager.GetResource(SearchResources.OpenId.Novel),
                normalized));
            suggestions.Add(new(
                SearchCompletionKind.OpenUser,
                I18NManager.GetResource(SearchResources.OpenId.User),
                normalized));
        }

        suggestions.Add(new(
            SearchCompletionKind.SearchUser,
            I18NManager.GetResource(SearchResources.SearchUser),
            normalized));

        return suggestions;
    }

    private async Task LoadTagCompletionsAsync(
        string source,
        SearchTarget target,
        IReadOnlyList<SearchCompletionItem> immediateSuggestions,
        int version,
        CancellationToken token)
    {
        try
        {
            await Task.Delay(_SearchTagCompletionDelay, token).ConfigureAwait(false);
            IEnumerable<SearchCompletionItem> tags;
            if (target is SearchTarget.EHentai)
            {
                var service = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>();
                var candidates = await service.SuggestAsync(source, token).ConfigureAwait(false);
                tags = candidates.Select(match => SearchCompletionItem.ForTag(
                    $"{GalleryTagInput.GetSearchNamespace(match.Tag.Namespace)}:{match.Tag.Name}",
                    match.Tag.TranslatedName == match.Tag.Name ? null : match.Tag.TranslatedName,
                    match.Input.Complete(new GallerySearchTag(match.Tag.Namespace, match.Tag.Name))));
            }
            else
            {
                var start = source.LastIndexOf(' ') + 1;
                var prefix = source[..start];
                var candidates = await App.AppViewModel.MakoClient
                    .GetAutoCompletionForKeyword(source[start..], true, token)
                    .ConfigureAwait(false);
                tags = candidates.Select(tag => SearchCompletionItem.ForTag(
                    tag.Name,
                    tag.TranslatedName,
                    prefix + tag.Name + " "));
            }
            token.ThrowIfCancellationRequested();
            var suggestions = immediateSuggestions.Concat(tags).ToArray();
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (version == _searchCompletionUpdateVersion && DataContext is SearchPageViewModel current
                    && current.SelectedTarget == target && string.Equals(source, SearchAutoCompleteBox.Text ?? "", StringComparison.Ordinal))
                {
                    SetSearchCompletionItems(suggestions);
                    if (target is SearchTarget.EHentai && suggestions.Length > 0 && SearchAutoCompleteBox.IsKeyboardFocusWithin)
                        SearchAutoCompleteBox.IsDropDownOpen = true;
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>().LogWarning("Could not load search suggestions.", ex);
        }
    }

    private void SetSearchCompletionItems(IReadOnlyList<SearchCompletionItem> suggestions)
    {
        if (!_searchCompletionItems.SequenceEqual(suggestions))
        {
            _searchCompletionItems = suggestions;
            SearchAutoCompleteBox.SelectedItem = null;
            SearchAutoCompleteBox.ItemsSource = suggestions;
        }
        if (suggestions.Count is 0)
            SearchAutoCompleteBox.IsDropDownOpen = false;
    }

    private void CancelPendingSearchCompletions()
    {
        ++_searchCompletionUpdateVersion;
        _searchCompletionCancellationTokenSource?.Cancel();
        _searchCompletionCancellationTokenSource?.Dispose();
        _searchCompletionCancellationTokenSource = null;
    }

    private void ResetSearchCompletions()
    {
        CancelPendingSearchCompletions();
        _searchCompletionSource = null;
        SetSearchCompletionItems([]);
    }

    private string SearchAutoCompleteBox_OnSelectItem(string? text, object item)
        => SearchAutoCompleteBox.Text ?? "";

    private void SearchHistoryButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: SearchHistoryEntry entry })
            return;

        if (DataContext is SearchPageViewModel viewModel)
            viewModel.SearchText = entry.Value;

        ExecuteSearch(entry.Value, false);
    }

    private void PinnedTagButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: string tag })
            return;

        if (DataContext is SearchPageViewModel viewModel)
            viewModel.SearchText = tag;

        ExecuteSearch(tag, false);
    }

    private void ExecuteSearch(string? searchText, bool advanced)
    {
        if (TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;
        if (DataContext is not SearchPageViewModel { IsImageSearch: false } viewModel)
            return;

        try
        {
            if (TryGetGalleryId(searchText, out var id))
            {
                viewContainer.CreateIllustrationPage(id.WebsiteUri.AbsoluteUri, IPlatformInfo.EHentai);
                return;
            }

            if (viewModel.SelectedTarget is SearchTarget.EHentai)
            {
                if (!viewModel.EHentaiForm.TryValidate(out var title, out var content))
                {
                    viewContainer.ShowWarning(title, content);
                    return;
                }

                var options = viewModel.EHentaiForm.BuildOptions(searchText);
                if (options.Keyword is { } keyword)
                    App.AppViewModel.HistoryPersistHelper.AddSearchHistory(keyword, platform: IPlatformInfo.EHentai);
                viewContainer.NavigateTo(new WorkSearchResultPage(options));
                return;
            }

            if (string.IsNullOrWhiteSpace(searchText))
            {
                viewContainer.ShowWarning(
                    I18NManager.GetResource(MainPageResources.SearchKeywordCannotBeBlank.Title),
                    I18NManager.GetResource(MainPageResources.SearchKeywordCannotBeBlank.Content));
                return;
            }

            if (!advanced)
            {
                var workType = viewModel.SelectedTarget is SearchTarget.Novel ? SimpleWorkType.Novel : SimpleWorkType.Illustration;
                App.AppViewModel.HistoryPersistHelper.AddSearchHistory(searchText);
                viewContainer.NavigateTo(new WorkSearchResultPage(searchText, workType));
                return;
            }

            if (viewModel.SelectedTarget is SearchTarget.Novel)
            {
                if (!viewModel.NovelForm.TryValidate(out var title, out var content))
                {
                    viewContainer.ShowWarning(title, content);
                    return;
                }

                var arguments = viewModel.NovelForm.BuildArguments(searchText);
                App.AppViewModel.HistoryPersistHelper.AddSearchHistory(searchText);
                viewContainer.NavigateTo(new WorkSearchResultPage(arguments));
            }
            else
            {
                if (!viewModel.IllustrationForm.TryValidate(out var title, out var content))
                {
                    viewContainer.ShowWarning(title, content);
                    return;
                }

                var arguments = viewModel.IllustrationForm.BuildArguments(searchText);
                App.AppViewModel.HistoryPersistHelper.AddSearchHistory(searchText);
                viewContainer.NavigateTo(new WorkSearchResultPage(arguments));
            }
        }
        catch (Exception ex)
        {
            viewContainer.ShowError(I18NManager.GetResource(SearchResources.Validation.SearchFailed.Title), ex.Message);
        }
    }

    private bool CommitSearchCompletion(SearchCompletionItem? completion)
    {
        if (completion is null)
            return false;

        ResetSearchCompletions();

        switch (completion.Kind)
        {
            case SearchCompletionKind.OpenIllustration:
                return TryOpenIllustrationPage();

            case SearchCompletionKind.OpenNovel:
                return TryOpenNovelPage();

            case SearchCompletionKind.OpenUser:
                return TryOpenUserPage();

            case SearchCompletionKind.SearchUser:
                OpenUserSearchPage();
                return true;

            case SearchCompletionKind.Tag when completion.CompletedQuery is { } query:
                if (DataContext is SearchPageViewModel { IsPixiv: true })
                    App.AppViewModel.HistoryPersistHelper.RememberPixivTagTranslation(completion.Text, completion.TranslatedName);
                SetCompletedText(query);
                return true;

            default:
                throw new ArgumentOutOfRangeException(nameof(completion));
        }
    }

    private bool TryOpenIllustrationPage()
    {
        if (!TryGetSearchId(out var id) || TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return false;

        viewContainer.CreateIllustrationPage(id.ToString(), IPlatformInfo.Pixiv);
        return true;
    }

    private bool TryOpenNovelPage()
    {
        if (!TryGetSearchId(out var id) || TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return false;

        viewContainer.CreateNovelPage(id);
        return true;
    }

    private bool TryOpenUserPage()
    {
        if (!TryGetSearchId(out var id) || TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return false;

        viewContainer.CreateUserPage(id);
        return true;
    }

    private void OpenUserSearchPage()
    {
        if (TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;

        viewContainer.NavigateTo(new UserSearchResultPage(SearchAutoCompleteBox.Text?.Trim()));
    }

    private void SetCompletedText(string text)
    {
        SearchAutoCompleteBox.Text = text;
        if (GetSearchTextBox() is { } textBox)
        {
            _ = textBox.Focus();
            textBox.CaretIndex = SearchAutoCompleteBox.Text?.Length ?? 0;
            textBox.SelectionStart = textBox.CaretIndex;
            textBox.SelectionEnd = textBox.CaretIndex;
        }
    }

    private bool TryGetSearchId(out long id)
        => long.TryParse(SearchAutoCompleteBox.Text?.Trim(), out id);

    private static bool TryGetGalleryId(string? text, out GalleryId id)
    {
        id = default;
        if (text?.Contains('/') is not true)
            return false;

        var client = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiClient>();
        return GalleryId.TryParse(text, out id, client.Configuration.Site);
    }

    private TextBox? GetSearchTextBox()
        => _searchTextBox ??= SearchAutoCompleteBox.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
}
