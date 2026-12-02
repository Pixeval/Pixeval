// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using Emaki;
using Pixeval.I18N;

namespace Pixeval.ViewModels.Search;

public sealed partial class GalleryCategoryOption(GalleryCategories category, string name, uint color) : ViewModelBase
{
    public GalleryCategories Category { get; } = category;

    public string Name { get; } = name;

    public IBrush Brush { get; } = new ImmutableSolidColorBrush(color);

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = true;
}

public sealed record GalleryRatingOption(int Stars, string Label);

public sealed partial class EHentaiSearchFormViewModel : ViewModelBase
{
    // Keep the category order and colours of the gallery search on E-Hentai.
    public IReadOnlyList<GalleryCategoryOption> Categories { get; } =
    [
        new(GalleryCategories.Doujinshi, "Doujinshi", 0xFFFC4E4E),
        new(GalleryCategories.Manga, "Manga", 0xFFE78C1A),
        new(GalleryCategories.ArtistCg, "Artist CG", 0xFFC7BF07),
        new(GalleryCategories.GameCg, "Game CG", 0xFF1A9317),
        new(GalleryCategories.Western, "Western", 0xFF5DC13B),
        new(GalleryCategories.NonH, "Non-H", 0xFF0F9EBD),
        new(GalleryCategories.ImageSet, "Image Set", 0xFF2756AA),
        new(GalleryCategories.Cosplay, "Cosplay", 0xFF8800C3),
        new(GalleryCategories.AsianPorn, "Asian Porn", 0xFFB452A5),
        new(GalleryCategories.Misc, "Misc", 0xFF707070)
    ];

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
