using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Emaki;
using Emaki.TagTranslation;
using Mako;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;
using Pixeval.AppManagement;
using Pixeval.AppManagement.Settings;
using Pixeval.I18N;
using Pixeval.Models.Database;
using Pixeval.Models.Database.Managers;
using Pixeval.Models.Download;
using Pixeval.Models.Extensions;
using Pixeval.Models.Galleries;
using Pixeval.Models.Options;
using Pixeval.Models.Subscriptions;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.ViewModels.Search;
using Pixeval.Views.Capability;
using Pixeval.Views.Search;
using Pixeval.Views.ViewContainers;
using SQLite;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class EHentaiNavigationTest
{
    [TestMethod]
    [DataRow(2, "3")]
    [DataRow(0, null)]
    public Task GalleryRatingAndAdvancedFiltersReachTheSearchRequest(int ratingIndex, string? expectedRating) =>
        WithApplicationAsync(async () =>
        {
            var searchModel = new SearchPageViewModel { SelectedTarget = SearchTarget.EHentai };
            var form = searchModel.EHentaiForm;
            form.MinimumPages = 10;
            form.MaximumPages = 60;
            form.ExpungedOnly = true;
            form.WithTorrentsOnly = true;
            form.DisableLanguageFilter = true;
            form.DisableUploaderFilter = true;
            form.DisableTagFilter = true;
            foreach (var category in form.Categories)
                category.IsSelected = category.Category is GalleryCategories.Manga or GalleryCategories.NonH;

            var search = new SearchPage { DataContext = searchModel };
            var window = new Window { Content = search };
            try
            {
                window.Show();
                search.AdvancedExpander.IsExpanded = true;
                window.UpdateLayout();
                var tabs = search.AdvancedOptionsTabControl;
                var optionsPage = Assert.IsInstanceOfType<EHentaiSearchOptionsPage>(tabs.CurrentPage);
                var box = optionsPage.RatingBox;
                Assert.AreEqual(0, box.SelectedIndex);
                var unspecified = I18NManager.GetResource(SearchResources.Common.Unspecified);
                Assert.IsTrue(box.GetVisualDescendants().OfType<TextBlock>().Any(label => label.Text == unspecified));
                Assert.IsNull(form.BuildOptions(null).MinimumRating);
                box.SelectedIndex = 4;
                Assert.AreEqual(5, form.BuildOptions(null).MinimumRating);
                box.SelectedIndex = ratingIndex;
                tabs.SelectedIndex = (int) SearchTarget.Novel;
                window.UpdateLayout();
                tabs.SelectedIndex = (int) SearchTarget.EHentai;
                window.UpdateLayout();
                optionsPage = Assert.IsInstanceOfType<EHentaiSearchOptionsPage>(tabs.CurrentPage);
                Assert.AreEqual(ratingIndex, optionsPage.RatingBox.SelectedIndex);

                var options = form.BuildOptions(new GallerySearchTag("language", "japanese").ToSearchTerm());
                var page = new WorkSearchResultPage(options);
                using var view = page.WorkContainer.WorkView;
                var model = Assert.IsInstanceOfType<IllustrationViewViewModel>(view.DataContext);
                Assert.IsFalse(page.SimpleWorkTypeComboBox.IsVisible);

                _ = await model.View.LoadMoreItemsAsync(20);
                var result = model.View.Single();
                Assert.AreEqual(IPlatformInfo.EHentai, result.Entry.Platform);
                Assert.AreEqual("Gallery", result.Entry.Title);
                Assert.AreEqual(3, Assert.IsInstanceOfType<IPagedArtwork>(result.Entry).PageCount);
            }
            finally
            {
                window.Close();
            }
        }, expectedRating);

    [TestMethod]
    public Task GallerySearchesAndHistoryButtonsUseTheirOwnPlatform() =>
        WithApplicationAsync(async () =>
        {
            var history = App.AppViewModel.HistoryPersistHelper;
            await history.RestoreTask;
            history.AddSearchHistory("artbook");
            App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags.Add("landscape");
            var model = new SearchPageViewModel { SelectedTarget = SearchTarget.EHentai };
            var page = new SearchPage { DataContext = model };
            var host = new SearchNavigationHost { Content = page };
            var window = new Window { Content = host };
            try
            {
                window.Show();
                window.UpdateLayout();
                var submit = Assert.IsInstanceOfType<Button>(page.SearchAutoCompleteBox.InnerRightContent);
                submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual(1, host.Searches);
                Assert.AreEqual(I18NManager.GetResource(MainPageResources.SearchResultFormatted, "E-Hentai"), host.LastSearchHeader);
                Assert.IsEmpty(model.SearchTags);

                page.SearchAutoCompleteBox.Text = "artbook";
                submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual(2, host.Searches);
                Assert.HasCount(2, history.SearchHistoryEntries);
                var entry = Assert.IsInstanceOfType<SearchHistoryEntry>(model.SearchTags.Single());
                Assert.AreEqual(IPlatformInfo.EHentai, entry.Platform);
                window.UpdateLayout();
                var button = page.GetVisualDescendants().OfType<Button>().Single(control => control.DataContext == entry);
                page.SearchAutoCompleteBox.Text = "";
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual(3, host.Searches);
                Assert.AreEqual("artbook", model.SearchText);
                Assert.HasCount(2, history.SearchHistoryEntries);

                model.SelectedTarget = SearchTarget.Illustration;
                Assert.AreEqual("landscape", model.SearchTags[0]);
                Assert.AreEqual(IPlatformInfo.Pixiv, Assert.IsInstanceOfType<SearchHistoryEntry>(model.SearchTags[1]).Platform);
                var illustrationTags = model.SearchTags;
                model.SelectedTarget = SearchTarget.Novel;
                Assert.AreSame(illustrationTags, model.SearchTags);
                model.SelectedTarget = SearchTarget.SauceNao;
                Assert.IsEmpty(model.SearchTags);
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public Task AdvancedTabsSelectTheTargetOfTheSharedSearchBox() =>
        WithApplicationAsync(() =>
        {
            var page = new SearchPage();
            var model = Assert.IsInstanceOfType<SearchPageViewModel>(page.DataContext);
            var tabs = page.AdvancedOptionsTabControl;
            var previousTarget = model.SelectedTarget;
            var previousText = model.SearchText;
            var window = new Window { Content = page };
            try
            {
                window.Show();
                page.AdvancedExpander.IsExpanded = true;
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                model.SearchText = "artbook";
                tabs.SelectedIndex = 0;
                Assert.IsInstanceOfType<IllustrationSearchOptionsPage>(tabs.CurrentPage);
                tabs.SelectedIndex = 2;
                Assert.IsInstanceOfType<SauceNaoSearchPage>(tabs.CurrentPage);
                Assert.AreEqual(SearchTarget.SauceNao, model.SelectedTarget);
                tabs.SelectedIndex = 3;
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(SearchTarget.EHentai, model.SelectedTarget);
                var options = Assert.IsInstanceOfType<EHentaiSearchOptionsPage>(tabs.CurrentPage);
                Assert.AreSame(model.EHentaiForm, options.DataContext);
                window.UpdateLayout();
                var buttons = options.CategoryItems.GetVisualDescendants().OfType<ToggleButton>().ToArray();
                Assert.HasCount(10, buttons);
                Assert.IsTrue(buttons.All(button => button.IsChecked is true));
                var first = buttons[0];
                var item = Assert.IsInstanceOfType<GalleryCategoryOption>(first.DataContext);
                first.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
                Assert.AreEqual(GalleryCategories.All ^ item.Category, model.EHentaiForm.BuildOptions(null).IncludedCategories);
                first.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                Assert.IsFalse(model.IsPixiv);
                page.AdvancedExpander.IsExpanded = false;
                Assert.AreEqual(SearchTarget.EHentai, model.SelectedTarget);
                Assert.AreEqual("artbook", page.SearchAutoCompleteBox.Text);
                Assert.AreSame(page.SearchAutoCompleteBox, page.AdvancedExpander.Header);

                page.AdvancedExpander.IsExpanded = true;
                tabs.SelectedIndex = 1;
                Assert.IsInstanceOfType<NovelSearchOptionsPage>(tabs.CurrentPage);
                Assert.AreEqual(SearchTarget.Novel, model.SelectedTarget);
                Assert.IsTrue(model.IsPixiv);
                Assert.AreEqual("artbook", page.SearchAutoCompleteBox.Text);
            }
            finally
            {
                window.Close();
                model.SelectedTarget = previousTarget;
                model.SearchText = previousText;
            }
            return Task.CompletedTask;
        });

    [TestMethod]
    public Task SearchHistoryRestoreKeepsEditsAcrossPages() =>
        WithApplicationAsync(async () =>
        {
            var manager = App.AppViewModel.AppServiceProvider.GetRequiredService<SearchHistoryPersistentManager>();
            for (var index = 0; index < 210; ++index)
                manager.Insert(new SearchHistoryEntry { Value = index.ToString() });

            var history = App.AppViewModel.HistoryPersistHelper;
            history.AddSearchHistory("205");
            history.AddSearchHistory("204");
            history.SearchHistoryEntries.RemoveAt(0);
            history.AddSearchHistory("205", IPlatformInfo.EHentai);
            await history.RestoreTask;

            var entries = history.SearchHistoryEntries;
            Assert.HasCount(210, entries);
            Assert.AreEqual((IPlatformInfo.EHentai, "205"), entries[0].Key);
            Assert.AreEqual((IPlatformInfo.Pixiv, "205"), entries[1].Key);
            var expected = Enumerable.Range(0, 210).Reverse().Where(index => index is not 204 and not 205);
            Assert.AreSequenceEqual(expected.Select(index => index.ToString()), entries.Skip(2).Select(entry => entry.Value));
        });

    [TestMethod]
    public Task RestoredSearchHistoryKeepsTheSameKeywordOnBothPlatforms() =>
        WithApplicationAsync(async () =>
        {
            var manager = App.AppViewModel.AppServiceProvider.GetRequiredService<SearchHistoryPersistentManager>();
            manager.AddOrUpdate(new() { Value = "artbook", Platform = IPlatformInfo.Pixiv });
            manager.AddOrUpdate(new() { Value = "artbook", Platform = IPlatformInfo.EHentai });

            var history = App.AppViewModel.HistoryPersistHelper;
            await history.RestoreTask;
            Assert.HasCount(2, history.SearchHistoryEntries);

            history.AddSearchHistory("artbook", platform: IPlatformInfo.EHentai);
            Assert.HasCount(2, history.SearchHistoryEntries);
            var latest = history.SearchHistoryEntries[0];
            Assert.AreEqual(IPlatformInfo.EHentai, latest.Platform);
            _ = history.SearchHistoryEntries.Remove(latest);
            Assert.AreEqual(IPlatformInfo.Pixiv, history.SearchHistoryEntries.Single().Platform);
            Assert.IsNull(manager.GetByValue("artbook", IPlatformInfo.EHentai));
            Assert.IsNotNull(manager.GetByValue("artbook", IPlatformInfo.Pixiv));
        });

    internal static async Task WithApplicationAsync(
        Func<Task> verify,
        string? expectedRating = null,
        HttpMessageHandler? handler = null,
        string? tagCacheDirectory = null,
        bool withPixiv = false)
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(IllustrationItemLayoutTest.IllustrationTestApplication));
        _ = await session.Dispatch<bool>(async () =>
        {
            using var database = new SQLiteConnection(":memory:");
            using var http = new HttpClient(handler ?? new GalleryHandler(expectedRating));
            using var client = new EHentaiClient(http, http);
            var settings = new AppSettings();
            var logger = new FileLogger(Path.GetTempPath());
            var collection = new ServiceCollection()
                .AddSingleton(client)
                .AddSingleton(database)
                .AddSingleton(logger)
                .AddSingleton(_ => new ExtensionService(logger, settings, loadInstalledHosts: false))
                .AddSingleton(new EHentaiTagService(new TagDatabaseStore(http, tagCacheDirectory ?? Path.GetTempPath()), client, settings.SearchSettings, logger))
                .AddKeyedSingleton<IDownloadHttpClientService>(IPlatformInfo.Pixiv, client)
                .AddSingleton<DownloadHistoryPersistentManager>()
                .AddSingleton<SubscriptionDownloadHistoryPersistentManager>()
                .AddSingleton<WorkSubscriptionPersistentManager>()
                .AddSingleton<SearchHistoryPersistentManager>()
                .AddSingleton<BrowseHistoryPersistentManager>()
                .AddSingleton<WatchLaterPersistentManager>()
                .AddSingleton<HistoryPersistHelper>()
                .AddSingleton(new BlockedUserPersistentManager(database));
            if (withPixiv)
            {
                collection.AddKeyedSingleton<IGetArtworkService>(IPlatformInfo.Pixiv, (_, _) => new MakoClient(new(), NullLogger.Instance))
                    .AddSingleton<IllustrationDownloadTaskFactory>()
                    .AddSingleton<NovelDownloadTaskFactory>()
                    .AddSingleton<WorkSubscriptionDownloadService>()
                    .AddSingleton<IWorkSubscriptionService>(provider => provider.GetRequiredService<WorkSubscriptionDownloadService>());
            }
            await using var services = collection.BuildServiceProvider();
            var app = (AppViewModel) RuntimeHelpers.GetUninitializedObject(typeof(AppViewModel));
            typeof(AppViewModel).GetProperty(nameof(AppViewModel.AppServiceProvider))!.SetValue(app, services);
            typeof(AppViewModel).GetField("<AppSettings>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(app, settings);
            typeof(AppViewModel).GetField("<LoginContext>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(app, new LoginContext());
            var property = typeof(App).GetProperty(nameof(App.AppViewModel))!;
            var previous = App.AppViewModel;
            property.SetValue(null, app);
            try
            {
                await verify();
                return true;
            }
            finally
            {
                property.SetValue(null, previous);
            }
        }, CancellationToken.None);
    }

    internal sealed class SearchNavigationHost : ViewContainerBase
    {
        protected override Type StyleKeyOverride => typeof(ContentControl);

        public int Searches { get; private set; }

        public string? LastSearchHeader { get; private set; }

        public Page? LastPage { get; private set; }

        public override void NavigateTo(Page page, bool removeCurrentPage = false)
        {
            LastPage = page;
            LastSearchHeader = page.Header as string;
            if (page is WorkPostsPage posts)
                posts.WorkContainer.WorkView.Dispose();
            else
                Assert.IsInstanceOfType<WorkSearchResultPage>(page).WorkContainer.WorkView.Dispose();
            ++Searches;
        }
    }

    private sealed class GalleryHandler(string? expectedRating) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var content = request.Method == HttpMethod.Get
                ? SearchResults(request.RequestUri!)
                : """
                  {"gmetadata":[{"gid":22,"token":"2222222222","title":"Gallery","title_jpn":"",
                  "category":"Non-H","thumb":"https://example.org/cover.jpg","uploader":"user","posted":"1700000000",
                  "filecount":"3","filesize":123,"expunged":false,"rating":"4.50","tags":[]}]}
                  """;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) });
        }

        private string SearchResults(Uri uri)
        {
            Assert.AreEqual("e-hentai.org", uri.Host);
            var query = HttpUtility.ParseQueryString(uri.Query);
            Assert.AreEqual("language:\"japanese$\"", query["f_search"]);
            Assert.AreEqual("763", query["f_cats"]);
            Assert.AreEqual("10", query["f_spf"]);
            Assert.AreEqual("60", query["f_spt"]);
            Assert.AreEqual(expectedRating, query["f_srdd"]);
            Assert.AreEqual("on", query["f_sh"]);
            Assert.AreEqual("on", query["f_sto"]);
            Assert.AreEqual("on", query["f_sfl"]);
            Assert.AreEqual("on", query["f_sfu"]);
            Assert.AreEqual("on", query["f_sft"]);
            return """<table class="itg"><tr><td><a href="/g/22/2222222222/">Gallery</a></td></tr></table>""";
        }
    }
}
