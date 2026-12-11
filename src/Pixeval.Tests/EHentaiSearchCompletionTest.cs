using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.Models.Options;
using Pixeval.ViewModels;
using Pixeval.Views.Search;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class EHentaiSearchCompletionTest
{
    private readonly DirectoryInfo _tagCache = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _tagCache.Delete(true);

    [TestMethod]
    [DataRow(false, "artbook -", false)]
    [DataRow(true, "artbook -", false)]
    [DataRow(false, "", true)]
    [DataRow(true, "artbook -", true)]
    public Task AcceptingASuggestionShowsItsLabelAndSearchesForTheOriginalTag(bool click, string prefix, bool translated) =>
        EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            var input = prefix + "artist:sam";
            if (translated)
            {
                var release = EHentaiTagServiceTest.CreateRelease(
                    """[{"namespace":"artist","data":{"sample one":{"name":"示例一"},"sample two":{"name":"示例二"}}}]""");
                await File.WriteAllBytesAsync(Path.Combine(_tagCache.FullName, "db.text.json.gz"), release);
            }
            App.AppViewModel.AppSettings.SearchSettings.EnableEHentaiTagTranslation = translated;
            var model = new SearchPageViewModel { SelectedTarget = SearchTarget.EHentai };
            var page = new SearchPage { DataContext = model };
            var box = page.SearchAutoCompleteBox;
            ListBox? list = null;
            box.TemplateApplied += (_, e) => list = e.NameScope.Find<ListBox>("PART_SelectingItemsControl");
            var host = new EHentaiNavigationTest.SearchNavigationHost { Content = page };
            var window = new Window { Width = 800, Height = 600, Content = host };
            try
            {
                window.Show();
                window.UpdateLayout();
                var textBox = box.GetVisualDescendants().OfType<TextBox>().Single();
                Assert.IsTrue(textBox.Focus());
                var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                box.DropDownOpened += (_, _) =>
                {
                    if (list?.ItemCount == 2)
                        opened.TrySetResult();
                };
                window.KeyTextInput(input);
                await opened.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.IsNotNull(list);
                CollectionAssert.AreEqual(
                    translated ? new[] { "示例一", "示例二" } : new[] { "artist:sample one", "artist:sample two" },
                    list.Items.Cast<SearchCompletionItem>().Select(item => item.Title).ToArray());
                if (translated)
                {
                    CollectionAssert.AreEqual(
                        new[] { "artist:sample one", "artist:sample two" },
                        list.Items.Cast<SearchCompletionItem>().Select(item => item.Subtitle).ToArray());
                }
                if (click)
                {
                    await Dispatcher.Yield();
                    window.UpdateLayout();
                    var item = Assert.IsInstanceOfType<ListBoxItem>(list.ContainerFromIndex(1));
                    var popup = TopLevel.GetTopLevel(item)!;
                    popup.UpdateLayout();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                    var point = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), popup)!.Value;
                    var hit = Assert.IsInstanceOfType<Visual>(popup.InputHitTest(point));
                    Assert.Contains(item, hit.GetSelfAndVisualAncestors().ToArray());
                    popup.MouseMove(point);
                    popup.MouseDown(point, MouseButton.Left);
                    popup.MouseUp(point, MouseButton.Left);
                }
                else
                {
                    Press(PhysicalKey.ArrowDown);
                    Assert.AreEqual(0, list.SelectedIndex);
                    Press(PhysicalKey.ArrowDown);
                    Assert.AreEqual(1, list.SelectedIndex);
                    Press(PhysicalKey.ArrowUp);
                    Assert.AreEqual(0, list.SelectedIndex);
                    Assert.AreEqual(input, textBox.Text);
                    Press(PhysicalKey.Enter);
                }
                Dispatcher.UIThread.RunJobs();
                var expected = prefix + (click ? "artist:\"sample two$\" " : "artist:\"sample one$\" ");
                Assert.AreEqual(expected, textBox.Text);
                Assert.AreEqual(expected, model.SearchText);
                Assert.AreEqual(expected.Length, textBox.CaretIndex);
                Assert.IsFalse(box.IsDropDownOpen);
                Assert.AreEqual(0, host.Searches);
                Assert.IsEmpty(App.AppViewModel.HistoryPersistHelper.SearchHistoryEntries);
                Press(PhysicalKey.Enter);
                Assert.AreEqual(1, host.Searches);
                Assert.AreEqual(expected.TrimEnd(), App.AppViewModel.HistoryPersistHelper.SearchHistoryEntries.Single().Value);

                void Press(PhysicalKey key)
                {
                    window.KeyPressQwerty(key, RawInputModifiers.None);
                    window.KeyReleaseQwerty(key, RawInputModifiers.None);
                }
            }
            finally
            {
                window.Close();
            }
        }, handler: new SuggestionHandler(), tagCacheDirectory: _tagCache.FullName);

    private sealed class SuggestionHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.AreEqual(HttpMethod.Post, request.Method);
            Assert.AreEqual("https://api.e-hentai.org/api.php", request.RequestUri!.AbsoluteUri);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            Assert.AreEqual("tagsuggest", json.RootElement.GetProperty("method").GetString());
            Assert.AreEqual("artist:sam", json.RootElement.GetProperty("text").GetString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"tags":{"1":{"ns":"artist","tn":"sample one"},"2":{"ns":"artist","tn":"sample two"}}}
                    """)
            };
        }
    }
}
