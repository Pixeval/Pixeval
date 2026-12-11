// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Emaki;

namespace Pixeval.Models.Galleries;

public sealed class EHentaiCategory(GalleryCategories value, string name, uint color)
{
    public GalleryCategories Value { get; } = value;

    public string Name { get; } = name;

    public IBrush Brush { get; } = new ImmutableSolidColorBrush(color);

    // Keep the category order and colours of the gallery search on E-Hentai.
    public static IReadOnlyList<EHentaiCategory> All { get; } =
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

    public static IBrush GetBrush(string? name)
    {
        foreach (var category in All)
            if (string.Equals(name, category.Name, StringComparison.OrdinalIgnoreCase))
                return category.Brush;
        return Brushes.Gray;
    }
}
