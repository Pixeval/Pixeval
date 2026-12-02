using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.I18N;
using Pixeval.Models.Options;
using Pixeval.ViewModels;
using Pixeval.Views.Search;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class PixivSearchOptionsTest
{
    [TestMethod]
    public Task OptionsKeepTheirLabelsAndSelectionWhenLoadedAndReopened() =>
        EHentaiNavigationTest.WithApplicationAsync(() =>
        {
            var model = new SearchPageViewModel { SelectedTarget = SearchTarget.Illustration };
            var illustration = model.IllustrationForm;
            var novel = model.NovelForm;
            novel.IsOriginalOnly = true;
            var search = new SearchPage { DataContext = model };
            var tabs = search.AdvancedOptionsTabControl;
            var window = new Window { Content = search };
            try
            {
                window.Show();
                search.AdvancedExpander.IsExpanded = true;
                var unspecified = I18NManager.GetResource(SearchResources.Common.Unspecified);
                var tool = Box(illustration.ToolItems);
                AssertLabel(tool, unspecified);
                illustration.ToolItems = [.. illustration.ToolItems, "Krita"];
                AssertLabel(tool, unspecified);
                tool.SelectedIndex = 1;
                Assert.AreEqual("Krita", illustration.BuildArguments("test").Tool);

                tabs.SelectedIndex = 1;
                var language = Box(novel.LanguageItems);
                var genre = Box(novel.GenreItems);
                AssertLabel(language, unspecified);
                AssertLabel(genre, unspecified);
                novel.LanguageItems = [.. novel.LanguageItems, new() { Code = "ja", Name = "日本語" }];
                novel.GenreItems = [.. novel.GenreItems, new() { Id = 7, Label = "Fantasy" }];
                AssertLabel(language, unspecified);
                AssertLabel(genre, unspecified);
                language.SelectedIndex = 1;
                genre.SelectedIndex = 1;
                var arguments = novel.BuildArguments("test");
                Assert.AreEqual("ja", arguments.LangCode);
                Assert.AreEqual(7, arguments.GenreId);

                tabs.SelectedIndex = 0;
                AssertLabel(Box(illustration.ToolItems), "Krita");
                tabs.SelectedIndex = 1;
                AssertLabel(Box(novel.LanguageItems), "日本語");
                AssertLabel(Box(novel.GenreItems), "Fantasy");

                var reopened = new SearchPage { DataContext = model };
                window.Content = reopened;
                reopened.AdvancedExpander.IsExpanded = true;
                AssertLabel(Box(novel.LanguageItems), "日本語");
                AssertLabel(Box(novel.GenreItems), "Fantasy");
                reopened.AdvancedOptionsTabControl.SelectedIndex = 0;
                AssertLabel(Box(illustration.ToolItems), "Krita");
            }
            finally
            {
                window.Close();
            }
            return Task.CompletedTask;

            ComboBox Box(object items)
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                return window.GetVisualDescendants().OfType<ComboBox>()
                    .Single(box => ReferenceEquals(box.ItemsSource, items));
            }

            void AssertLabel(ComboBox box, string expected)
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(box.SelectedIndex >= 0, $"Expected a selection for {expected}.");
                Assert.Contains(label => label.Text == expected, box.GetVisualDescendants().OfType<TextBlock>());
            }
        });
}
