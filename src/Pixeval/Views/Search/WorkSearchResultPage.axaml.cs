// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Linq;
using System.Threading.Tasks;
using Emaki;
using Emaki.TagTranslation;
using Mako.Engine.Implements;
using Mako.Global.Enum;
using Mako.Model;
using Microsoft.Extensions.DependencyInjection;
using Pixeval.Controls;
using Pixeval.I18N;
using Pixeval.Models.Galleries;
using Pixeval.ViewModels;

namespace Pixeval.Views.Search;

public partial class WorkSearchResultPage : IconContentPage
{
    public WorkSearchResultPage() : this("")
    {
    }

    public WorkSearchResultPage(string searchText, SimpleWorkType preferredType) : this(
        searchText,
        new IllustrationSearchArguments(searchText),
        new NovelSearchArguments(searchText),
        preferredType)
    {
    }

    public WorkSearchResultPage(IllustrationSearchArguments illustrationSearchArguments)
        : this(illustrationSearchArguments.SearchText, illustrationSearchArguments)
    {
    }

    public WorkSearchResultPage(NovelSearchArguments novelSearchArguments)
        : this(novelSearchArguments.SearchText, null, novelSearchArguments, SimpleWorkType.Novel)
    {
    }

    public WorkSearchResultPage(GallerySearchOptions options)
    {
        InitializeComponent();
        WorkContainer.WorkView.LayoutType = App.AppViewModel.AppSettings.BrowsingExperienceSettings.EHentaiLayoutType;
        _ = SetGallerySearchHeaderAsync(options.Keyword);
        var client = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiClient>();
        WorkContainer.ResetEngine(client.SearchAsync(options));
    }

    public WorkSearchResultPage(
        string searchText,
        IllustrationSearchArguments? illustrationSearchArguments = null,
        NovelSearchArguments? novelSearchArguments = null,
        SimpleWorkType preferredType = default,
        IWorkViewViewModel? viewModel = null)
    {
        InitializeComponent();
        SetSearchHeader(App.AppViewModel.HistoryPersistHelper.GetPixivTagDisplayName(searchText));
        SimpleWorkTypeComboBox.SelectedValue = preferredType;
        _illustrationArguments = illustrationSearchArguments;
        _novelArguments = novelSearchArguments;
        if (_illustrationArguments is not null && _novelArguments is not null)
        {
            SimpleWorkTypeComboBox.IsEnabled = true;
            SimpleWorkTypeComboBox.IsVisible = true;
            SimpleWorkTypeComboBox.SelectionChanged += WorkTypeComboBox_OnSelectionChanged;
        }
        if (viewModel is not null)
            WorkContainer.SetViewModel(viewModel);
        else
            ChangeSource();
    }

    private void SetSearchHeader(string text) => Header = string.IsNullOrWhiteSpace(text)
        ? I18NManager.GetResource(MainPageResources.Tab.Search)
        : I18NManager.GetResource(MainPageResources.SearchResultFormatted, text);

    private async Task SetGallerySearchHeaderAsync(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            SetSearchHeader("E-Hentai");
            return;
        }

        var loading = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>().PrepareDatabaseAsync();
        if (!loading.IsCompletedSuccessfully)
            SetHeader(null);
        SetHeader(await loading);

        void SetHeader(TagDatabase? database) => SetSearchHeader($"E-Hentai · {GalleryTagInput.FormatForDisplay(query, database)}");
    }

    private void WorkTypeComboBox_OnSelectionChanged(SymbolComboBox sender, EventArgs e)
    {
        ChangeSource();
    }

    private void ChangeSource()
    {
        var engine = (_illustrationArguments, _novelArguments) switch
        {
            (null, null) => App.AppViewModel.MakoClient.Computed(AsyncEnumerable.Empty<IWorkEntry>()),
            (_, null) => App.AppViewModel.MakoClient.IllustrationSearch(_illustrationArguments),
            (null, _) => App.AppViewModel.MakoClient.NovelSearch(_novelArguments),
            _ => SimpleWorkTypeComboBox.GetSelectedValue<SimpleWorkType>() switch
            {
                SimpleWorkType.Novel => App.AppViewModel.MakoClient.NovelSearch(_novelArguments),
                _ => App.AppViewModel.MakoClient.IllustrationSearch(_illustrationArguments),
            }
        };

        WorkContainer.ResetEngine(engine);
    }

    private readonly IllustrationSearchArguments? _illustrationArguments;

    private readonly NovelSearchArguments? _novelArguments;
}
