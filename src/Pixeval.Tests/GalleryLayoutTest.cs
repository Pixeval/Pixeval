using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Emaki;
using Mako.Global.Enum;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;
using Pixeval.AppManagement;
using Pixeval.Models.Galleries;
using Pixeval.Models.Options;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.ViewModels.Search;
using Pixeval.Views.Capability;
using Pixeval.Views.Search;
using Pixeval.Views.Work;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class GalleryLayoutTest
{
    private readonly DirectoryInfo _tagCache = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _tagCache.Delete(true);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task GalleryResultsUseTheSiteLayoutAndRenderListMetadata(bool overrideLayout)
    {
        var handler = new GalleryListHandler();
        await File.WriteAllBytesAsync(Path.Combine(_tagCache.FullName, "db.text.json.gz"), EHentaiTagServiceTest.CreateRelease());
        await EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            var settings = App.AppViewModel.AppSettings.BrowsingExperienceSettings;
            if (overrideLayout)
                settings.EHentaiLayoutType = ThumbnailLayoutType.Grid;
            var page = new WorkSearchResultPage(new GallerySearchOptions());
            using var view = page.WorkContainer.WorkView;
            var model = Assert.IsInstanceOfType<IllustrationViewViewModel>(view.DataContext);
            _ = await model.View.LoadMoreItemsAsync(20);
            var window = Show(page);
            try
            {
                var list = view.WorkListBox;
                var first = CardAt(list, 0);
                if (overrideLayout)
                {
                    Assert.AreEqual(ThumbnailLayoutType.Grid, view.LayoutType);
                    Assert.IsInstanceOfType<IllustrationItem>(first);
                }
                else
                {
                    Assert.AreEqual(ThumbnailLayoutType.Gallery, view.LayoutType);
                    var gallery = Assert.IsInstanceOfType<GalleryItem>(first);
                    var radius = Assert.IsInstanceOfType<CornerRadius>(gallery.FindResource("ControlCornerRadius"));
                    var border = Assert.IsInstanceOfType<Border>(gallery.GetVisualChildren().Single());
                    Assert.AreEqual(radius, gallery.CornerRadius);
                    Assert.AreEqual(radius, border.CornerRadius);
                    Assert.IsTrue(border.ClipToBounds);
                    var tag = gallery.TagLinks.GetVisualDescendants().OfType<Button>().First();
                    Assert.AreEqual(radius, tag.CornerRadius);
                    var tagPanel = Assert.IsInstanceOfType<WrapPanel>(gallery.TagLinks.ItemsPanelRoot);
                    Assert.AreEqual(5, tagPanel.ItemSpacing);
                    Assert.AreEqual(5, tagPanel.LineSpacing);
                    VerifyCategoryColors(list);
                    var panel = list.ItemsPanelRoot!;
                    var firstBounds = CardBounds(0);
                    var secondBounds = CardBounds(1);
                    var thirdBounds = CardBounds(2);
                    Assert.AreEqual(5, secondBounds.X - firstBounds.Right, 0.01);
                    Assert.AreEqual(firstBounds.Y, secondBounds.Y, 0.01);
                    Assert.AreEqual(firstBounds.X, thirdBounds.X, 0.01);
                    Assert.AreEqual(5, thirdBounds.Y - firstBounds.Bottom, 0.01);
                    VerifyLinkSpacing(Assert.IsInstanceOfType<GalleryItem>(CardAt(list, 1)));
                    VerifyLanguageAndAuthorLayout();

                    window.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
                    window.Width = 380;
                    UpdateLayout(window);
                    VerifyCategoryColors(list);
                    firstBounds = CardBounds(0);
                    Assert.AreEqual(0, firstBounds.X, 0.01);
                    Assert.AreEqual(panel.Bounds.Width, firstBounds.Width, 0.01);
                    Assert.AreEqual(5, CardBounds(1).Y - firstBounds.Bottom, 0.01);
                    VerifyLinkSpacing(Assert.IsInstanceOfType<GalleryItem>(CardAt(list, 1)));
                    VerifyLanguageAndAuthorLayout();

                    void VerifyLanguageAndAuthorLayout()
                    {
                        var firstCard = Assert.IsInstanceOfType<GalleryItem>(CardAt(list, 0));
                        var authors = firstCard.AuthorLinks.GetVisualDescendants().OfType<Button>().ToArray();
                        Assert.HasCount(5, authors);
                        var authorY = authors[0].TranslatePoint(default, firstCard)!.Value.Y;
                        Assert.IsTrue(authors.All(author => Math.Abs(author.TranslatePoint(default, firstCard)!.Value.Y - authorY) < 0.01));
                        var authorScroller = firstCard.AuthorLinks.FindAncestorOfType<ScrollViewer>()!;
                        Assert.IsGreaterThan(authorScroller.Viewport.Width, authorScroller.Extent.Width);
                        authors[^1].BringIntoView();
                        UpdateLayout(window);
                        Assert.IsGreaterThan(0, authorScroller.Offset.X);
                        var languageButtons = firstCard.LanguageLinks.GetVisualDescendants().OfType<Button>().ToArray();
                        CollectionAssert.AreEqual(new[] { "japanese", "english" },
                            languageButtons.Select(button => ((ITag) button.DataContext!).Name).ToArray());
                        Assert.IsFalse(firstCard.TagLinks.Items.OfType<ITag>().Any(tag => tag.Category.Name is "language"));
                        var firstLanguage = languageButtons[0].TranslatePoint(default, firstCard)!.Value;
                        var secondLanguage = languageButtons[1].TranslatePoint(default, firstCard)!.Value;
                        Assert.AreEqual(firstLanguage.Y, secondLanguage.Y, 0.1);
                        Assert.IsGreaterThan(firstLanguage.X, secondLanguage.X);
                        var pages = firstCard.GetVisualDescendants().OfType<Pixeval.Controls.IconText>().Single(icon => icon.Text is "16");
                        Assert.AreEqual(pages.TranslatePoint(pages.Bounds.Center - pages.Bounds.Position, firstCard)!.Value.Y,
                            firstLanguage.Y + languageButtons[0].Bounds.Height / 2, 2);

                        var initialBindings = list.GetVisualDescendants().OfType<GalleryItem>()
                            .ToDictionary(card => card, card => card.DataContext);
                        var last = list.ItemCount - 1;
                        list.ScrollIntoView(last);
                        UpdateLayout(window);
                        var recycled = Assert.IsInstanceOfType<GalleryItem>(CardAt(list, last));
                        Assert.AreSame(model.View[last], recycled.DataContext);
                        Assert.IsTrue(list.GetVisualDescendants().OfType<GalleryItem>()
                            .Any(card => initialBindings.TryGetValue(card, out var previous) && previous != card.DataContext));
                        Assert.IsTrue(recycled.GetVisualDescendants().OfType<TextBlock>()
                            .Any(label => label.Text == model.View[last].Entry.Title));
                        Assert.IsEmpty(recycled.LanguageLinks.Items);
                        var languageSection = recycled.LanguageLinks.FindAncestorOfType<DockPanel>()!;
                        Assert.IsFalse(languageSection.IsVisible);
                        Assert.AreEqual(default, languageSection.DesiredSize);
                        Assert.AreEqual("river stone", recycled.AuthorLinks.GetVisualDescendants().OfType<Button>().Single().Content);
                        list.ScrollIntoView(0);
                        UpdateLayout(window);
                        firstCard = Assert.IsInstanceOfType<GalleryItem>(CardAt(list, 0));
                        Assert.AreEqual(0, firstCard.AuthorScroller.Offset.X, 0.01);
                        Assert.HasCount(2, firstCard.LanguageLinks.Items);
                    }

                    Rect CardBounds(int index)
                    {
                        var card = Assert.IsInstanceOfType<GalleryItem>(CardAt(list, index));
                        return new Rect(card.TranslatePoint(default, panel)!.Value, card.Bounds.Size);
                    }
                }
                Assert.AreEqual(1, handler.ListRequests);
                Assert.AreEqual(1, handler.MetadataRequests);
                Assert.AreEqual(0, handler.UnexpectedRequests);
            }
            finally
            {
                window.Close();
            }
        }, handler: handler, tagCacheDirectory: _tagCache.FullName);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task PixivResultsUseTheirConfiguredIllustrationLayoutAndKeepNovelCards(bool useGallery) =>
        EHentaiNavigationTest.WithApplicationAsync(() =>
        {
            if (useGallery)
                App.AppViewModel.AppSettings.BrowsingExperienceSettings.ThumbnailLayout.ThumbnailLayoutType = ThumbnailLayoutType.Gallery;
            var page = new WorkSearchResultPage("landscape", viewModel: new IllustrationViewViewModel());
            using var view = page.WorkContainer.WorkView;
            view.SetSource([DesignHelper.DesignIllustration], SimpleWorkType.Illustration);
            var window = Show(page);
            try
            {
                var list = view.WorkListBox;
                if (useGallery)
                    Assert.IsInstanceOfType<GalleryItem>(CardAt(list, 0));
                else
                    Assert.IsInstanceOfType<IllustrationItem>(CardAt(list, 0));
                view.SetSource([DesignHelper.DesignNovel], SimpleWorkType.Novel);
                UpdateLayout(window);
                Assert.IsInstanceOfType<NovelItem>(CardAt(list, 0));
            }
            finally
            {
                window.Close();
            }
            return Task.CompletedTask;
        });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task GalleryCardLinksNavigateOnceAndAllowSelection(bool useEHentai)
    {
        await File.WriteAllBytesAsync(Path.Combine(_tagCache.FullName, "db.text.json.gz"), EHentaiTagServiceTest.CreateRelease());
        await EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            var history = App.AppViewModel.HistoryPersistHelper;
            await history.RestoreTask;
            var page = new WorkSearchResultPage("landscape", viewModel: new IllustrationViewViewModel());
            using var view = page.WorkContainer.WorkView;
            view.LayoutType = ThumbnailLayoutType.Gallery;
            IArtworkInfo entry = useEHentai
                ? new Gallery
                {
                    Gid = 1,
                    GalleryToken = "0123456789",
                    Title = "Coastal sketchbook",
                    PageCount = 16,
                    TagNames = ["language:japanese", "artist:studio tide", "other:artbook"]
                }
                : DesignHelper.DesignIllustration;
            view.SetSource([entry], SimpleWorkType.Illustration);
            if (useEHentai)
                _ = await App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>().PrepareDatabaseAsync();
            var host = new EHentaiNavigationTest.SearchNavigationHost { Content = page };
            var window = Show(host);
            try
            {
                var list = view.WorkListBox;
                var card = Assert.IsInstanceOfType<GalleryItem>(CardAt(list, 0));
                var tag = card.TagLinks.GetVisualDescendants().OfType<Button>().First();
                var author = card.AuthorLinks.GetVisualDescendants().OfType<Button>().Single();
                Assert.AreEqual(useEHentai ? "artbook" : "Tag A", tag.Content);
                Click(tag);
                Assert.AreEqual(1, host.Searches);
                Assert.IsInstanceOfType<WorkSearchResultPage>(host.LastPage);
                var searched = history.SearchHistoryEntries.Single();
                Assert.AreEqual(entry.Platform, searched.Platform);
                Assert.AreEqual(useEHentai ? "o:\"artbook$\"" : "Tag A", searched.Value);

                Click(author);
                Assert.AreEqual(2, host.Searches);
                if (useEHentai)
                {
                    Assert.IsInstanceOfType<WorkSearchResultPage>(host.LastPage);
                    Assert.AreEqual("a:\"studio tide$\"", history.SearchHistoryEntries[0].Value);
                    Assert.AreEqual(entry.Platform, history.SearchHistoryEntries[0].Platform);
                    var language = card.LanguageLinks.GetVisualDescendants().OfType<Button>().Single();
                    Assert.AreEqual("日语", language.Content);
                    Click(language);
                    Assert.AreEqual(3, host.Searches);
                    Assert.IsInstanceOfType<WorkSearchResultPage>(host.LastPage);
                    Assert.AreEqual("l:\"japanese$\"", history.SearchHistoryEntries[0].Value);
                    Assert.AreEqual(entry.Platform, history.SearchHistoryEntries[0].Platform);
                }
                else
                {
                    Assert.IsInstanceOfType<WorkPostsPage>(host.LastPage);
                    Assert.HasCount(1, history.SearchHistoryEntries);
                    Assert.IsEmpty(card.LanguageLinks.Items);
                }

                Click(tag, RawInputModifiers.Control);
                Assert.AreEqual(useEHentai ? 3 : 2, host.Searches);
                Assert.AreEqual(0, list.SelectedIndex);
                Click(author);
                Assert.AreEqual(useEHentai ? 3 : 2, host.Searches);
                Assert.IsEmpty(list.Selection.SelectedIndexes);
            }
            finally
            {
                window.Close();
            }

            void Click(Control target, RawInputModifiers modifiers = RawInputModifiers.None)
            {
                var point = target.TranslatePoint(target.Bounds.Center - target.Bounds.Position, window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left, modifiers);
                window.MouseUp(point, MouseButton.Left, modifiers);
                UpdateLayout(window);
            }
        }, tagCacheDirectory: _tagCache.FullName, withPixiv: !useEHentai);
    }

    private static Window Show(Control content)
    {
        _ = Application.Current!.Resources.Remove("RoundedButtonStyle");
        foreach (var path in new[] { "Themes/TextBlockStyles.axaml", "Themes/Brushes.axaml", "Themes/Controls.axaml" })
        {
            var uri = new Uri($"avares://Pixeval/{path}");
            Application.Current!.Resources.MergedDictionaries.Add(new ResourceInclude(uri) { Source = uri });
        }
        var window = new Window { Width = 900, Height = 580, Content = content };
        window.Show();
        UpdateLayout(window);
        return window;
    }

    private static WorkItem CardAt(WorkListBox list, int index) =>
        Assert.IsInstanceOfType<WorkItem>(Assert.IsInstanceOfType<ListBoxItem>(list.ContainerFromIndex(index)).Content);

    private static void VerifyLinkSpacing(GalleryItem card)
    {
        var author = card.AuthorLinks.GetVisualDescendants().OfType<Button>().Single();
        var tag = card.TagLinks.GetVisualDescendants().OfType<Button>().First();
        var authorBottom = author.TranslatePoint(new Point(0, author.Bounds.Height), card)!.Value.Y;
        var tagTop = tag.TranslatePoint(default, card)!.Value.Y;
        var gap = tagTop - authorBottom;
        Assert.IsTrue(gap is >= 0 and <= 8, $"Author and tag rows are {gap} DIP apart.");
        Assert.IsTrue(author.Bounds.Height <= 24 && tag.Bounds.Height <= 24);
    }

    private static void VerifyCategoryColors(WorkListBox list)
    {
        var colors = new EHentaiSearchFormViewModel().Categories.ToDictionary(option => option.Name, option => option.Brush);
        var names = new[] { "Image Set", "Manga", "Non-H", "Unlisted" };
        for (var index = 0; index < names.Length; ++index)
        {
            var name = names[index];
            var card = Assert.IsInstanceOfType<GalleryItem>(CardAt(list, index));
            var label = card.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == name);
            var badge = label.FindAncestorOfType<Grid>()!;
            var expected = name is "Unlisted" ? Brushes.Gray : colors[name];
            Assert.IsTrue(badge.IsEffectivelyVisible);
            Assert.AreEqual(expected, badge.Children.OfType<Border>().Single().Background);
        }
    }

    private static void UpdateLayout(Window window)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private sealed class GalleryListHandler : HttpMessageHandler
    {
        public int ListRequests { get; private set; }
        public int MetadataRequests { get; private set; }
        public int UnexpectedRequests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request is { Method.Method: "GET", RequestUri.AbsolutePath: "/" })
            {
                ++ListRequests;
                var links = Enumerable.Range(1, 20).Select(id =>
                    $"""<tr><td><a href="/g/{id}/0123456789/">Gallery {id}</a></td></tr>""");
                return new(HttpStatusCode.OK) { Content = new StringContent($"""<table class="itg">{string.Concat(links)}</table>""") };
            }

            if (request is { Method.Method: "POST", RequestUri.AbsolutePath: "/api.php" })
            {
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
                if (body.RootElement.GetProperty("method").GetString() is "gdata")
                {
                    ++MetadataRequests;
                    var galleries = body.RootElement.GetProperty("gidlist").EnumerateArray().Select(id => new
                    {
                        gid = id[0].GetInt64(),
                        token = id[1].GetString(),
                        title = id[0].GetInt64() switch
                        {
                            1 => "城市光影手记：夜色里的街道、建筑与行人",
                            2 => "Forest light",
                            3 => "Glacier studies · A photographer’s notebook from the northern highlands",
                            4 => "林间小径",
                            _ => $"Coastal sketchbook · Volume {id[0].GetInt64()}"
                        },
                        category = (id[0].GetInt64() % 4) switch
                        {
                            1 => "Image Set",
                            2 => "Manga",
                            3 => "Non-H",
                            _ => "Unlisted"
                        },
                        uploader = "Studio Tide",
                        posted = "1700000000",
                        filecount = "16",
                        filesize = 2302400,
                        rating = "4.5",
                        tags = GetTagNames(id[0].GetInt64())
                    }).ToArray();
                    return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { gmetadata = galleries }) };
                }
            }

            ++UnexpectedRequests;
            return new(HttpStatusCode.NotFound);
        }

        private static string[] GetTagNames(long id) => (id % 3) switch
        {
            1 =>
            [
                "artist:studio tide", "artist:mina park", "artist:atelier cedar",
                "artist:lake valley project", "artist:north shore print collective",
                "language:japanese", "language:english", "other:landscape", "other:artbook",
                "other:photography", "other:architecture", "other:sketchbook"
            ],
            2 => ["artist:river stone", "other:artbook"],
            _ => ["artist:river stone", "language:english", "other:landscape"]
        };
    }
}
