// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using Avalonia.Controls;
using Emaki;
using Mako.Global.Enum;
using Mako.Model;
using Misaki;
using Pixeval.Models.Galleries;
using Pixeval.Views.Capability;
using Pixeval.Views.Search;

namespace Pixeval.Views.ViewContainers;

internal static class WorkSearchNavigation
{
    extension(ViewContainerBase container)
    {
        public void SearchWorkTag(IArtworkInfo entry, ITag tag)
        {
            if (entry is Gallery)
            {
                container.SearchGallery(GalleryTagInput.ToSearchTerm(new GallerySearchTag(tag.Category.Name, tag.Name)));
            }
            else if (entry is IWorkEntry)
            {
                var history = App.AppViewModel.HistoryPersistHelper;
                history.RememberPixivTagTranslation(tag.Name, tag.TranslatedName);
                history.AddSearchHistory(tag.Name);
                var type = entry is Novel ? SimpleWorkType.Novel : SimpleWorkType.Illustration;
                container.NavigateTo(new WorkSearchResultPage(tag.Name, type));
            }
        }

        public void SearchWorkAuthor(IArtworkInfo entry, IUser user)
        {
            if (entry is IWorkEntry && user is UserBasicInfo pixivUser)
            {
                var type = entry switch
                {
                    Novel => WorkType.Novel,
                    Illustration { Type: IllustrationType.Manga } => WorkType.Manga,
                    _ => WorkType.Illustration
                };
                container.NavigateTo(new WorkPostsPage(pixivUser, type));
            }
            else if (entry is Gallery && !user.Name.Contains('"'))
            {
                var query = user.WebsiteUri.AbsolutePath.StartsWith("/uploader/", StringComparison.Ordinal)
                    ? $"uploader:\"{user.Name}\""
                    : GalleryTagInput.ToSearchTerm(new GallerySearchTag("artist", user.Name));
                container.SearchGallery(query);
            }
            else if (TopLevel.GetTopLevel(container)?.Launcher is { } launcher)
                _ = launcher.LaunchUriAsync(user.WebsiteUri);
        }

        private void SearchGallery(string query)
        {
            App.AppViewModel.HistoryPersistHelper.AddSearchHistory(query, IPlatformInfo.EHentai);
            container.NavigateTo(new WorkSearchResultPage(new GallerySearchOptions { Keyword = query }));
        }
    }
}
