// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Mako;
using Mako.Global.Enum;
using Mako.Model;
using Microsoft.Extensions.DependencyInjection;
using Misaki;
using Pixeval.Collections;
using Pixeval.Models.Database;
using Pixeval.Models.Galleries;
using Pixeval.Models.Options;
using Pixeval.ViewModels.Search;

namespace Pixeval.ViewModels;

public partial class SearchPageViewModel : ViewModelBase
{
    public static SearchPageViewModel Instance { get; } = new();

    private static MakoClient MakoClient => App.AppViewModel.MakoClient;

    private readonly CompositeObservableCollection<object> _pixivSearchTags;

    private readonly AdvancedObservableCollection<SearchHistoryEntry> _ehentaiSearchHistory;

    private int _tagTranslationVersion;

    internal SearchPageViewModel()
    {
        _pixivSearchTags = new(
            App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags,
            GetSearchHistory(IPlatformInfo.Pixiv));
        _ehentaiSearchHistory = GetSearchHistory(IPlatformInfo.EHentai);
        _ = LoadResourcesAsync();
    }

    private async Task LoadResourcesAsync()
    {
        await Task.WhenAll(RefreshIllustrationTagsAsync(), RefreshNovelTagsAsync(), RefreshSearchOptionsAsync());
    }

    private async Task RefreshIllustrationTagsAsync()
    {
        IllustrationTrendingTags = await MakoClient.GetWorkTrendingTagsAsync(SimpleWorkType.Illustration);
    }

    private async Task RefreshNovelTagsAsync()
    {
        NovelTrendingTags = await MakoClient.GetWorkTrendingTagsAsync(SimpleWorkType.Novel);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrendingTags))]
    public partial SimpleWorkType SelectedTrendingTagsType { get; set; } = App.AppViewModel.AppSettings.SearchSettings.DefaultSimpleWorkType;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPixiv))]
    [NotifyPropertyChangedFor(nameof(IsImageSearch))]
    [NotifyPropertyChangedFor(nameof(SearchTags))]
    public partial SearchTarget SelectedTarget { get; set; } =
        App.AppViewModel.AppSettings.SearchSettings.DefaultSimpleWorkType is SimpleWorkType.Novel
            ? SearchTarget.Novel
            : SearchTarget.Illustration;

    public bool IsPixiv => SelectedTarget is SearchTarget.Illustration or SearchTarget.Novel;

    public bool IsImageSearch => SelectedTarget is SearchTarget.SauceNao;

    [ObservableProperty]
    public partial Func<string, string> ResolveTagName { get; private set; } = static query => query;

    internal async Task RefreshTagNamesAsync()
    {
        var version = ++_tagTranslationVersion;
        if (SelectedTarget is SearchTarget.EHentai)
        {
            var loading = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>().PrepareDatabaseAsync();
            if (!loading.IsCompletedSuccessfully)
                ResolveTagName = static query => GalleryTagInput.FormatForDisplay(query, null);
            var database = await loading;
            if (version == _tagTranslationVersion)
                ResolveTagName = query => GalleryTagInput.FormatForDisplay(query, database);
        }
        else
        {
            var history = App.AppViewModel.HistoryPersistHelper;
            ResolveTagName = query => history.GetPixivTagDisplayName(query);
        }
    }

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    public IReadOnlyList<TrendingTag> TrendingTags => SelectedTrendingTagsType is SimpleWorkType.Novel ? NovelTrendingTags : IllustrationTrendingTags;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrendingTags))]
    public partial IReadOnlyList<TrendingTag> IllustrationTrendingTags { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrendingTags))]
    public partial IReadOnlyList<TrendingTag> NovelTrendingTags { get; private set; } = [];

    public IllustrationSearchFormViewModel IllustrationForm { get; } = new IllustrationSearchFormViewModel();

    public NovelSearchFormViewModel NovelForm { get; } = new NovelSearchFormViewModel();

    public EHentaiSearchFormViewModel EHentaiForm { get; } = new();

    public IReadOnlyList<object> SearchTags => SelectedTarget switch
    {
        SearchTarget.Illustration or SearchTarget.Novel => _pixivSearchTags,
        SearchTarget.EHentai => _ehentaiSearchHistory,
        _ => []
    };

    private static AdvancedObservableCollection<SearchHistoryEntry> GetSearchHistory(string platform) =>
        new(App.AppViewModel.HistoryPersistHelper.SearchHistoryEntries)
        {
            Filters = { IFilter<SearchHistoryEntry>.Create(entry => entry.Platform == platform, false) }
        };

    private async Task RefreshSearchOptionsAsync()
    {
        var options = await MakoClient.GetSearchOptionsAsync();
        IllustrationForm.ToolItems =
        [
            .. IllustrationForm.ToolItems,
            .. options.IllustrationOptions.Tools.Options
        ];
        NovelForm.LanguageItems =
        [
            .. NovelForm.LanguageItems,
            .. options.NovelOptions.Languages.Options
        ];
        NovelForm.GenreItems =
        [
            .. NovelForm.GenreItems,
            .. options.NovelOptions.Genres.Options
        ];
    }
}
