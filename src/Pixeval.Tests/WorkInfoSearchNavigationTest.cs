using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Emaki;
using Mako.Global.Enum;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;
using Pixeval.Utilities;
using Pixeval.Views.Capability;
using Pixeval.Views.Search;
using Pixeval.Views.Viewers;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class WorkInfoSearchNavigationTest
{
    [TestMethod]
    public Task GalleryAuthorUploaderAndTagButtonsSearchTheirOwnFields() =>
        EHentaiNavigationTest.WithApplicationAsync(() =>
        {
            var gallery = new Gallery
            {
                Gid = 1,
                GalleryToken = "0123456789",
                Title = "Gallery",
                PageCount = 1,
                Uploader = "A + B & C",
                TagNames = ["artist:a + b & c", "language:japanese"]
            };
            App.AppViewModel.AppSettings.SearchSettings.EnableEHentaiTagTranslation = false;
            VerifyPane(gallery, (pane, host) =>
            {
                Click(pane, gallery.Authors.Single());
                AssertSearch("a:\"a + b & c$\"");
                Click(pane, gallery.Uploaders.Single());
                AssertSearch("uploader:\"A + B & C\"");
                Click(pane, gallery.Tags.SelectMany(group => group).Single(tag => tag.Name == "japanese"));
                AssertSearch("l:\"japanese$\"");

                void AssertSearch(string query)
                {
                    Assert.IsInstanceOfType<WorkSearchResultPage>(host.LastPage);
                    var entry = App.AppViewModel.HistoryPersistHelper.SearchHistoryEntries[0];
                    Assert.AreEqual(IPlatformInfo.EHentai, entry.Platform);
                    Assert.AreEqual(query, entry.Value);
                }
            });
            return Task.CompletedTask;
        });

    [TestMethod]
    public Task PixivNovelAuthorButtonOpensTheAuthorsNovels() =>
        EHentaiNavigationTest.WithApplicationAsync(() =>
        {
            var novel = DesignHelper.DesignNovel;
            VerifyPane(novel, (pane, host) =>
            {
                Click(pane, novel.User);
                var posts = Assert.IsInstanceOfType<WorkPostsPage>(host.LastPage);
                Assert.AreEqual(WorkType.Novel, posts.WorkTypeComboBox.SelectedValue);
                Assert.IsEmpty(App.AppViewModel.HistoryPersistHelper.SearchHistoryEntries);
            });
            return Task.CompletedTask;
        }, withPixiv: true);

    private static void VerifyPane(IArtworkInfo entry, Action<WorkInfoPane, EHentaiNavigationTest.SearchNavigationHost> verify)
    {
        var pane = new WorkInfoPane { ArtworkInfo = entry };
        var host = new EHentaiNavigationTest.SearchNavigationHost { Content = pane };
        var window = new Window { Width = 800, Height = 800, Content = host };
        foreach (var path in new[] { "Themes/TextBlockStyles.axaml", "Views/Viewers/WorkInfoPane.axaml" })
        {
            var uri = new Uri($"avares://Pixeval/{path}");
            Application.Current!.Resources.MergedDictionaries.Add(new ResourceInclude(uri) { Source = uri });
        }
        pane.Theme = (ControlTheme) Application.Current!.FindResource(typeof(WorkInfoPane))!;
        try
        {
            window.Show();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            verify(pane, host);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Click(WorkInfoPane pane, object parameter)
    {
        var button = pane.GetVisualDescendants().OfType<Button>().Single(control => Equals(control.CommandParameter, parameter));
        ((IInvokeProvider) new ButtonAutomationPeer(button)).Invoke();
        Dispatcher.UIThread.RunJobs();
    }
}
