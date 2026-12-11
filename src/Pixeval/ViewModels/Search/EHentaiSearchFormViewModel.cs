// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Emaki;
using Pixeval.I18N;
using Pixeval.Models.Galleries;

namespace Pixeval.ViewModels.Search;

public sealed partial class GalleryCategoryOption(EHentaiCategory category) : ViewModelBase
{
    public GalleryCategories Category => category.Value;

    public string Name => category.Name;

    public IBrush Brush => category.Brush;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = true;
}

public sealed record GalleryRatingOption(int Stars, string Label);

public sealed partial class EHentaiSearchFormViewModel : ViewModelBase
{
    public IReadOnlyList<GalleryCategoryOption> Categories { get; } =
        [.. EHentaiCategory.All.Select(category => new GalleryCategoryOption(category))];

    public IReadOnlyList<GalleryRatingOption> Ratings { get; } =
    [
        new(0, I18NManager.GetResource(SearchResources.Common.Unspecified)),
        new(2, "★★"),
        new(3, "★★★"),
        new(4, "★★★★"),
        new(5, "★★★★★")
    ];

    [ObservableProperty]
    public partial int? MinimumPages { get; set; }

    [ObservableProperty]
    public partial int? MaximumPages { get; set; }

    [ObservableProperty]
    public partial int MinimumRating { get; set; }

    [ObservableProperty]
    public partial bool ExpungedOnly { get; set; }

    [ObservableProperty]
    public partial bool WithTorrentsOnly { get; set; }

    [ObservableProperty]
    public partial bool DisableLanguageFilter { get; set; }

    [ObservableProperty]
    public partial bool DisableUploaderFilter { get; set; }

    [ObservableProperty]
    public partial bool DisableTagFilter { get; set; }

    public bool TryValidate(out string title, out string content)
    {
        if (MinimumPages > MaximumPages)
        {
            title = I18NManager.GetResource(SearchResources.Validation.InvalidNumericRange.Title);
            content = I18NManager.GetResource(SearchResources.Validation.InvalidNumericRange.Content);
            return false;
        }

        title = content = "";
        return true;
    }

    public GallerySearchOptions BuildOptions(string? keyword)
    {
        var mask = Categories.Where(item => item.IsSelected)
            .Aggregate(GalleryCategories.None, (selected, item) => selected | item.Category);
        if (mask is GalleryCategories.None)
        {
            // E-Hentai resets a search with no categories selected to all categories.
            foreach (var category in Categories)
                category.IsSelected = true;
            mask = GalleryCategories.All;
        }

        return new GallerySearchOptions
        {
            Keyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword,
            IncludedCategories = mask,
            MinimumRating = MinimumRating is 0 ? null : MinimumRating,
            MinimumPages = MinimumPages,
            MaximumPages = MaximumPages,
            ExpungedOnly = ExpungedOnly,
            WithTorrentsOnly = WithTorrentsOnly,
            DisableLanguageFilter = DisableLanguageFilter,
            DisableUploaderFilter = DisableUploaderFilter,
            DisableTagFilter = DisableTagFilter
        };
    }
}
