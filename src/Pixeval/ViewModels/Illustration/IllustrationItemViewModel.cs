// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;
using Emaki;
using Mako.Model;
using Misaki;
using Pixeval.Controls;
using Pixeval.I18N;
using Pixeval.Models.Blocking;
using Pixeval.Models.Galleries;
using Pixeval.Utilities;
using Pixeval.Views.Work;

namespace Pixeval.ViewModels;

/// <summary>
/// A view model that communicates between the model <see cref="Illustration" /> and the view <see cref="WorkView" />.
/// It is responsible for being the elements of the <see cref="ListBox" /> to present the thumbnail of an illustration
/// </summary>
public partial class IllustrationItemViewModel(IArtworkInfo entry)
    : WorkEntryViewModel<IArtworkInfo>(BlockedContentHelper.Replace(entry)), IFactory<IArtworkInfo, IllustrationItemViewModel>
{
    /// <summary>
    /// 旧版 Pixiv 单页记录中的漫画页码。
    /// </summary>
    public int SetIndex => Entry is Illustration illustration ? illustration.SetIndex : -1;

    public bool IsPicSet => Entry.ImageType is ImageType.ImageSet;

    public bool IsPicGif => Entry.ImageType is ImageType.SingleAnimatedImage;

    public bool IsPicOne => Entry.ImageType is ImageType.SingleImage;

    public double AspectRatio => Entry is { Width: > 0, Height: > 0 }
        ? (double) Entry.Width / Entry.Height
        : 1;

    public string? SizeText =>
        Entry is { Width: > 0, Height: > 0 } ? $"{Entry.Width} x {Entry.Height}" : null;

    public int PageCount => Entry is IPagedArtwork image ? image.PageCount : 1;

    public IReadOnlyList<IUser> GalleryCredits => Entry.Authors.Count > 0 ? Entry.Authors : Entry.Uploaders;

    public string? GalleryCategory => (Entry as Gallery)?.Category;

    public IBrush GalleryCategoryBrush => EHentaiCategory.GetBrush(GalleryCategory);

    public double? GalleryRating => Entry is Gallery { Rating: > 0 } gallery ? gallery.Rating : null;

    public bool HasFavoriteCount => Entry.TotalFavorite >= 0;

    public string Tooltip
    {
        get
        {
            var sb = new StringBuilder(Entry.Title);
            if (IsPicGif)
                _ = sb.AppendLine()
                    .Append(I18NManager.GetResource(EntryItemResources.TheIllustrationIsAnUgoira));
            else if (IsPicSet)
                _ = sb.AppendLine()
                    .Append(string.Format(I18NManager.GetResource(EntryItemResources.TheIllustrationIsAMangaFormatted), PageCount));

            return sb.ToString();
        }
    }

    public override Uri AppUri => Entry.AppUri;

    public override Uri WebsiteUri => Entry.WebsiteUri;

    public static IllustrationItemViewModel CreateInstance(IArtworkInfo entry) => new(entry);

    protected override Task<bool> SetBookmarkAsync(bool favorite, bool privately = false, IReadOnlyCollection<string>? tags = null)
        => MakoHelper.SetWorkBookmarkAsync((Illustration) Entry, favorite, privately, tags);
}
