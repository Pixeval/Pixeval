using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;
using Pixeval.I18N;
using Pixeval.Models.Galleries;
using Pixeval.Models.Options;
using Pixeval.ViewModels;
using Pixeval.Views.Search;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SearchHistoryMenuTest
{
    private readonly DirectoryInfo _tagCache = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _tagCache.Delete(true);

    [TestMethod]
    public Task GalleryHistoryUsesTheTranslationSettingAndReplaysTheExactQuery() =>
        EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            const string query = "language:\"japanese$\"  -female:\"unlisted tag$\" ~artist:\"sample name$\"";
            const string translated = "l:日语  -f:\"unlisted tag$\" ~a:示例作者";
            const string untranslated = "l:\"japanese$\"  -f:\"unlisted tag$\" ~a:\"sample name$\"";
            var history = App.AppViewModel.HistoryPersistHelper;
            await history.RestoreTask;
            history.AddSearchHistory(query, IPlatformInfo.EHentai);
            var dictionaryPath = Path.Combine(_tagCache.FullName, "db.text.json.gz");
            var release = EHentaiTagServiceTest.CreateRelease("""
                [
                    {"namespace":"language","data":{"japanese":{"name":"日语"}}},
                    {"namespace":"artist","data":{"sample name":{"name":"示例作者"}}}
                ]
                """);
            await File.WriteAllBytesAsync(dictionaryPath, release);
            var service = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>();
            _ = await service.PrepareDatabaseAsync();
            var entry = history.SearchHistoryEntries.Single();
            var model = new SearchPageViewModel { SelectedTarget = SearchTarget.EHentai };
            var page = new SearchPage { DataContext = model };
            var host = new EHentaiNavigationTest.SearchNavigationHost { Content = page };
            var window = new Window { Content = host };
            try
            {
                window.Show();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                var button = page.GetVisualDescendants().OfType<Button>().Single(control => control.DataContext == entry);
                var label = button.GetVisualDescendants().OfType<TextBlock>().Single();
                Assert.AreEqual(translated, label.Text);
                Assert.AreEqual(query, ToolTip.GetTip(button));
                App.AppViewModel.AppSettings.SearchSettings.EnableEHentaiTagTranslation = false;
                service.NotifyTranslationChanged();
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(untranslated, label.Text);
                App.AppViewModel.AppSettings.SearchSettings.EnableEHentaiTagTranslation = true;
                service.NotifyTranslationChanged();
                _ = await service.PrepareDatabaseAsync();
                await Dispatcher.Yield();
                Assert.AreEqual(translated, label.Text);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual(query, model.SearchText);
                Assert.AreEqual(1, host.Searches);
                Assert.AreEqual(I18NManager.GetResource(MainPageResources.SearchResultFormatted, $"E-Hentai · {translated}"), host.LastSearchHeader);
            }
            finally
            {
                window.Close();
            }
        }, tagCacheDirectory: _tagCache.FullName);

    [TestMethod]
    public Task PixivHistoryTranslatesWholeTagsAndPreservesSearchSyntax() =>
        EHentaiNavigationTest.WithApplicationAsync(() =>
        {
            var history = App.AppViewModel.HistoryPersistHelper;
            history.RememberPixivTagTranslation("blue", "蓝色");
            history.RememberPixivTagTranslation("blue hair", "蓝发");
            history.RememberPixivTagTranslation("cat", "猫");
            history.RememberPixivTagTranslation("OR", "或");

            var query = "  -(blue hair OR ~cat$)\t\"blue hair$\"   blue catfish";
            Assert.AreEqual("  -(蓝发 OR ~猫)\t蓝发   蓝色 catfish", history.GetPixivTagDisplayName(query));
            Assert.AreEqual("\"blue cat$\" NOT 猫", history.GetPixivTagDisplayName("\"blue cat$\" NOT \"cat\"$"));
            Assert.AreEqual("未知$ 蓝色", history.GetPixivTagDisplayName("未知$ \"blue\""));
            Assert.AreEqual("蓝发", history.GetPixivTagDisplayName("blue hair"));
            var resultPage = new WorkSearchResultPage(query, viewModel: new IllustrationViewViewModel());
            using var workView = resultPage.WorkContainer.WorkView;
            Assert.AreEqual(I18NManager.GetResource(MainPageResources.SearchResultFormatted, history.GetPixivTagDisplayName(query)), resultPage.Header);
            return Task.CompletedTask;
        });

    [TestMethod]
    public Task PinnedAndHistoryButtonsStretchToTheTallestTagInTheirRow() =>
        EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            var history = App.AppViewModel.HistoryPersistHelper;
            await history.RestoreTask;
            history.AddSearchHistory("aa");
            history.AddSearchHistory("ここがwebです");
            App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags.Add("空");
            var entry = history.SearchHistoryEntries[0];
            var page = new SearchPage { DataContext = new SearchPageViewModel { SelectedTarget = SearchTarget.Illustration } };
            var window = new Window { Width = 800, Height = 600, Content = page };
            try
            {
                window.Show();
                window.UpdateLayout();
                var buttons = page.GetVisualDescendants().OfType<Button>().ToArray();
                var pinned = buttons.Single(button => Equals(button.DataContext, "空"));
                var recent = buttons.Single(button => button.DataContext == entry);
                var latin = buttons.Single(button => button.DataContext == history.SearchHistoryEntries[1]);
                var mixedLabel = recent.GetVisualDescendants().OfType<TextBlock>().Single();
                mixedLabel.FontSize += 6;
                pinned.MinHeight = recent.Bounds.Height + 15;
                window.UpdateLayout();
                Assert.AreEqual(pinned.MinHeight, recent.Bounds.Height);
                recent.MinHeight = pinned.Bounds.Height + 15;
                window.UpdateLayout();
                Assert.AreEqual(recent.MinHeight, pinned.Bounds.Height);
                Assert.AreEqual(TextBottom(recent), TextBottom(pinned), 1);
                Assert.AreEqual(TextBottom(recent), TextBottom(latin), 1);

                double TextBottom(Button button)
                {
                    var label = button.GetVisualDescendants().OfType<TextBlock>().Single();
                    return label.TranslatePoint(new Point(0, label.TextLayout.Height), window)!.Value.Y;
                }
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public Task HistoryAndPinnedTagMenusRenderPlainHeadersAndActOnTheOriginalTag() =>
        EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            var history = App.AppViewModel.HistoryPersistHelper;
            await history.RestoreTask;
            history.AddSearchHistory("猫");
            var entry = history.SearchHistoryEntries.Single();
            var page = new SearchPage { DataContext = new SearchPageViewModel { SelectedTarget = SearchTarget.Illustration } };
            var window = new Window { Content = page };
            try
            {
                window.Show();
                window.UpdateLayout();
                var button = page.GetVisualDescendants().OfType<Button>().Single(control => control.DataContext == entry);
                Assert.AreEqual("猫", button.GetVisualDescendants().OfType<TextBlock>().Single().Text);
                history.RememberPixivTagTranslation("猫", "猫咪");
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual("猫咪", button.GetVisualDescendants().OfType<TextBlock>().Single().Text);
                var menu = OpenMenu(button);
                var pin = menu.Items.OfType<MenuItem>().ElementAt(1);
                pin.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                menu.Close();
                Assert.IsEmpty(history.SearchHistoryEntries);
                Assert.AreEqual("猫", App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags.Single());

                window.UpdateLayout();
                button = page.GetVisualDescendants().OfType<Button>().Single(control => Equals(control.DataContext, "猫"));
                Assert.AreEqual("猫咪", button.GetVisualDescendants().OfType<TextBlock>().Single().Text);
                Assert.AreEqual("猫", ToolTip.GetTip(button));
                menu = OpenMenu(button);
                var unpin = menu.Items.OfType<MenuItem>().Last();
                unpin.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                menu.Close();
                Assert.AreEqual("猫", history.SearchHistoryEntries.Single().Value);
                Assert.IsEmpty(App.AppViewModel.AppSettings.BrowsingExperienceSettings.PinnedTags);
            }
            finally
            {
                window.Close();
            }

            ContextMenu OpenMenu(Button chip)
            {
                var point = chip.TranslatePoint(new Point(chip.Bounds.Width / 2, chip.Bounds.Height / 2), window)!.Value;
                window.MouseDown(point, MouseButton.Right);
                window.MouseUp(point, MouseButton.Right);
                Dispatcher.UIThread.RunJobs();
                var menu = chip.ContextMenu!;
                Assert.IsTrue(menu.IsOpen);
                foreach (var item in menu.Items.OfType<MenuItem>())
                {
                    Assert.IsFalse(item.GetVisualDescendants().OfType<Button>().Any());
                    Assert.IsTrue(item.GetVisualDescendants().OfType<TextBlock>().Any(label => Equals(label.Text, item.Header)));
                }
                return menu;
            }
        });
}
