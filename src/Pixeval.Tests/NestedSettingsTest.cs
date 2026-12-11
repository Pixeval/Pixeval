using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AutoSettingsPage;
using AutoSettingsPage.Avalonia;
using AutoSettingsPage.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Avalonia.Controls;
using Emaki;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.AppManagement;
using Pixeval.AppManagement.Settings;
using Pixeval.I18N;
using Pixeval.Models.Options;
using Pixeval.Models.Settings;
using Pixeval.Utilities;
using Pixeval.ViewModels;
using Pixeval.Views.Settings;
using SharpYaml;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class NestedSettingsTest
{
    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        var projectPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Pixeval"));
        if (Directory.Exists(projectPath))
            I18NManager.CandidatePaths.Add(projectPath);
        I18NManager.Register(new JsonMarkdownLangPlugin(), LanguageHelper.DefaultLanguage);
        LocalSettingsEntryHelper.Initialize();
    }

    [TestMethod]
    public Task SiteGroupsShareEntriesWithTheFunctionalGroupsAndDisplayTheirLogos() =>
        EHentaiNavigationTest.WithApplicationAsync(() =>
        {
            var application = Application.Current!;
            application.Resources["SettingStackPanelSpacing"] = 8d;
            application.Styles.Add(new AutoSettingsPageTheme());
            var model = new SettingsPageViewModel();
            var localEntries = model.LocalGroups.SelectMany(group => group).ToArray();
            foreach (var group in model.SiteGroups)
            {
                Assert.IsNotEmpty(group);
                foreach (var entry in group)
                    Assert.AreEqual(1, localEntries.Count(item => ReferenceEquals(item, entry)));
            }

            var site = model.SiteGroups.Single(group => group.Header == "E-Hentai");
            var groupTokens = new (string Entry, string Group)[]
            {
                (nameof(LoginContext.EHentaiSessionCookies), nameof(AppSettings.NetworkSettings)),
                (nameof(NetworkSettingsGroup.EHentaiSite), nameof(AppSettings.NetworkSettings)),
                (nameof(NetworkSettingsGroup.PreferEHentai), nameof(AppSettings.NetworkSettings)),
                (nameof(BrowsingExperienceSettingsGroup.EHentaiLayoutType), nameof(AppSettings.BrowsingExperienceSettings)),
                (nameof(SearchSettingsGroup.EnableEHentaiTagTranslation), nameof(AppSettings.SearchSettings)),
                (nameof(DownloadSettingsGroup.UseEHentaiOriginalImages), nameof(AppSettings.DownloadSettings))
            };
            foreach (var (entryToken, groupToken) in groupTokens)
            {
                var canonical = model.LocalGroups.Single(group => group.Token == groupToken).Single(entry => entry.Token == entryToken);
                Assert.AreSame(canonical, site.Single(entry => entry.Token == entryToken));
                Assert.IsFalse(model.SiteGroups.Where(group => group != site).SelectMany(group => group).Any(entry => entry.Token == entryToken));
            }
            var original = Assert.IsInstanceOfType<ISingleValueSettingsEntry<bool>>(
                site.Single(entry => entry.Token == nameof(DownloadSettingsGroup.UseEHentaiOriginalImages)));
            var client = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiClient>();
            original.Value = true;
            Assert.IsTrue(model.AppSettings.DownloadSettings.UseEHentaiOriginalImages);
            Assert.IsTrue(client.Configuration.UseOriginalImages);
            localEntries.Single(entry => entry.Token == original.Token).LocalValueReset(new AppSettings());
            Assert.IsFalse(original.Value);
            Assert.IsFalse(client.Configuration.UseOriginalImages);

            var page = new SettingsMainView { DataContext = model };
            var window = new Window { Content = page };
            try
            {
                window.Show();
                window.UpdateLayout();
                var cards = page.GetVisualDescendants().OfType<SettingsCard>()
                    .Where(card => card.DataContext is ISettingsGroup)
                    .ToArray();
                CollectionAssert.AreEqual(
                    model.LocalGroups.Concat(model.ExtensionGroups).Concat(model.SiteGroups).ToArray(),
                    cards.Select(card => (ISettingsGroup) card.DataContext!).ToArray());
                foreach (var card in cards.TakeLast(model.SiteGroups.Count))
                {
                    var group = Assert.IsInstanceOfType<ImageSettingsGroup>(card.DataContext);
                    Assert.AreEqual(group.Header, card.Header);
                    Assert.IsTrue(card.HeaderIcon is Image { Source: not null } or PathIcon { Data: not null });
                }
            }
            finally
            {
                window.Close();
            }

            return Task.CompletedTask;
        });

    [TestMethod]
    public async Task GallerySiteSettingsApplyToRequestsAfterEditingImportAndReset()
    {
        var handler = new GalleryRoutingHandler();
        await EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            var application = Application.Current!;
            application.Resources["SettingStackPanelSpacing"] = 8d;
            application.Styles.Add(new AutoSettingsPageTheme());
            var model = new SettingsPageViewModel();
            var group = model.SiteGroups.Single(group => group.Header is "E-Hentai");
            var site = group.Single(entry => entry.Token == nameof(NetworkSettingsGroup.EHentaiSite));
            var preferEHentai = group.Single(entry => entry.Token == nameof(NetworkSettingsGroup.PreferEHentai));
            var page = new SettingsSubView(group);
            var window = new Window { Width = 760, Height = 640, Content = page };
            try
            {
                window.Show();
                window.UpdateLayout();
                var sites = page.GetVisualDescendants().OfType<EnumComboBox>().Single(box => box.DataContext == site);
                var preference = page.GetVisualDescendants().OfType<ToggleSwitch>().Single(toggle => toggle.DataContext == preferEHentai);
                await VerifyRoutesAsync(GallerySite.EHentai, true);

                sites.SelectedIndex = 1;
                await VerifyRoutesAsync(GallerySite.ExHentai, true);
                preference.SetCurrentValue(ToggleSwitch.IsCheckedProperty, false);
                await VerifyRoutesAsync(GallerySite.ExHentai, false);

                var defaults = new AppSettings();
                site.LocalValueReset(defaults);
                preferEHentai.LocalValueReset(defaults);
                await VerifyRoutesAsync(GallerySite.EHentai, true);

                var imported = new AppSettings();
                imported.NetworkSettings.EHentaiSite = GallerySite.ExHentai;
                imported.NetworkSettings.PreferEHentai = false;
                site.LocalValueReset(imported);
                preferEHentai.LocalValueReset(imported);
                await VerifyRoutesAsync(GallerySite.ExHentai, false);

                async Task VerifyRoutesAsync(GallerySite expectedSite, bool expectedPreference)
                {
                    Assert.AreEqual(expectedSite, sites.SelectedEnum);
                    Assert.AreEqual(expectedPreference, preference.IsChecked);
                    Assert.AreEqual(expectedSite, model.AppSettings.NetworkSettings.EHentaiSite);
                    Assert.AreEqual(expectedPreference, model.AppSettings.NetworkSettings.PreferEHentai);
                    var client = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiClient>();
                    _ = await client.SearchPageAsync(new GallerySearchOptions());
                    _ = await client.GetGalleryDetailsAsync(new GalleryId(123, "0123456789", GallerySite.ExHentai));
                    var listHost = expectedSite is GallerySite.EHentai ? "e-hentai.org" : "exhentai.org";
                    var detailHost = expectedPreference ? "e-hentai.org" : "exhentai.org";
                    CollectionAssert.AreEqual(new[] { listHost, detailHost }, handler.Hosts);
                    handler.Hosts.Clear();
                }
            }
            finally
            {
                window.Close();
            }
        }, handler: handler);
    }

    [TestMethod]
    public Task PastingGalleryCookiesFillsTheEditorWithoutCommittingTheDraft() =>
        EHentaiNavigationTest.WithApplicationAsync(async () =>
        {
            var application = Application.Current!;
            application.Resources["SettingStackPanelSpacing"] = 8d;
            application.Styles.Add(new AutoSettingsPageTheme());
            var page = new SettingsSubView(new SettingsPageViewModel().SiteGroups.Single(group => group.Header is "E-Hentai"));
            var window = new Window { Width = 760, Height = 820, Content = page };
            try
            {
                var clipboard = window.Clipboard!;
                await clipboard.SetTextAsync("Cookie: ipb_member_id=42; ipb_pass_hash=test-hash; igneous=test-gate; cf_clearance=test-extra");
                window.Show();
                window.UpdateLayout();
                var editor = page.GetVisualDescendants().OfType<EHentaiSessionSettingsExpander>().Single();
                editor.IsExpanded = true;
                window.UpdateLayout();
                var fields = editor.GetVisualDescendants().OfType<TextBox>().ToArray();
                CollectionAssert.AreEquivalent(new[] { editor.MemberIdBox, editor.PassHashBox, editor.IgneousBox }, fields);
                Assert.IsTrue(fields.All(field => string.IsNullOrEmpty(field.Text)));
                Assert.IsTrue(editor.PasteButton.IsEffectivelyEnabled);
                Assert.IsTrue(editor.SaveButton.IsEffectivelyEnabled);
                Assert.IsGreaterThan(200, editor.PassHashBox.Bounds.Width);
                Assert.IsNull(App.AppViewModel.LoginContext.EHentaiSessionCookies);

                ClickPaste();
                Assert.AreEqual("42", editor.MemberIdBox.Text);
                Assert.AreEqual("test-hash", editor.PassHashBox.Text);
                Assert.AreEqual("test-gate", editor.IgneousBox.Text);
                Assert.IsNull(App.AppViewModel.LoginContext.EHentaiSessionCookies);
                Assert.IsTrue(editor.SaveButton.IsEffectivelyEnabled);

                editor.MemberIdBox.Text = "81";
                foreach (var invalid in new[] { "", "invalid cookie", "cf_clearance=test-extra; unrelated=other-value" })
                {
                    await clipboard.SetTextAsync(invalid);
                    ClickPaste();
                    Assert.AreEqual("81", editor.MemberIdBox.Text);
                    Assert.AreEqual("test-hash", editor.PassHashBox.Text);
                    Assert.AreEqual("test-gate", editor.IgneousBox.Text);
                    Assert.IsNull(App.AppViewModel.LoginContext.EHentaiSessionCookies);
                }

                void ClickPaste()
                {
                    var button = editor.PasteButton;
                    button.BringIntoView();
                    window.UpdateLayout();
                    var point = button.TranslatePoint(button.Bounds.Center - button.Bounds.Position, window)!.Value;
                    window.MouseMove(point);
                    window.MouseDown(point, MouseButton.Left);
                    window.MouseUp(point, MouseButton.Left);
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public void SwitchAndChildrenShouldUpdateAndResetTheSameSubSettings()
    {
        var settings = new ApplicationSettingsGroup();
        var changes = 0;
        var entries = SettingsBuilder.CreateGroup(settings)
            .MultiValuesWithSwitch(t => t.FileCache, t => t.LimitFileCacheSize,
                children => children.Int(t => t.FileCacheSizeLimitInMegabytes, 1, 10000, 1),
                entry => entry.MainValue.ValueChanged += _ => ++changes)
            .Build();
        var expander = (MultiValuesWithMainValueEntry<ApplicationSettingsGroup, FileCacheSettings, BoolSettingsEntry<FileCacheSettings>>) entries[0];
        var size = (ISingleValueSettingsEntry<int>) expander.Entries[0];

        expander.MainValue.Value = true;
        size.Value = 1234;

        Assert.AreSame(settings.FileCache, expander.Settings);
        Assert.IsTrue(settings.FileCache.LimitFileCacheSize);
        Assert.AreEqual(1234, settings.FileCache.FileCacheSizeLimitInMegabytes);
        Assert.AreEqual(nameof(ApplicationSettingsGroup.FileCache), expander.Token);
        expander.LocalValueReset(new AppSettings());
        Assert.IsFalse(settings.FileCache.LimitFileCacheSize);
        Assert.AreEqual(2048, settings.FileCache.FileCacheSizeLimitInMegabytes);
        Assert.AreEqual(2, changes);

        size.Value = 512;
        expander.Entries[0].LocalValueReset(new AppSettings());
        Assert.AreEqual(2048, size.Value);
    }

    [TestMethod]
    public void EnumMainValueShouldUseTheSubSettingsAndReset()
    {
        var settings = new BrowsingExperienceSettingsGroup();
        var entries = SettingsBuilder.CreateGroup(settings)
            .MultiValuesWithMainValue(t => t.ThumbnailLayout, t => t.ThumbnailLayoutType,
                children => children.Int(t => t.IllustrationGridItemSize, 50, 1000, 10))
            .Build();
        var expander = (IMultiValuesWithMainValueSettingsEntry<ISingleValueSettingsEntry<object>>) entries[0];
        var mainValue = expander.MainValue;
        var alternative = ThumbnailLayoutType.Grid;
        mainValue.Value = alternative;
        ((ISingleValueSettingsEntry<int>) expander.Entries[0]).Value = 300;

        Assert.AreEqual(alternative, settings.ThumbnailLayout.ThumbnailLayoutType);
        Assert.AreEqual(300, settings.ThumbnailLayout.IllustrationGridItemSize);
        entries[0].LocalValueReset(new AppSettings());
        Assert.AreEqual(ThumbnailLayoutType.LinedFlow, settings.ThumbnailLayout.ThumbnailLayoutType);
        Assert.AreEqual(150, settings.ThumbnailLayout.IllustrationGridItemSize);
    }

    [TestMethod]
    public void MultiValuesShouldResetChildrenFromTheSuppliedNestedSettings()
    {
        var settings = new SearchSettingsGroup();
        var entries = SettingsBuilder.CreateGroup(settings)
            .MultiValues(t => t.RankOptions, children => children
                .SingleValue(t => t.IllustrationRankOption)
                .SingleValue(t => t.NovelRankOption))
            .Build();
        var imported = new AppSettings();
        imported.SearchSettings.RankOptions.IllustrationRankOption = Mako.Global.Enum.RankOption.Month;
        imported.SearchSettings.RankOptions.NovelRankOption = Mako.Global.Enum.RankOption.Week;

        entries[0].LocalValueReset(imported);

        Assert.AreEqual(imported.SearchSettings.RankOptions, settings.RankOptions);
        Assert.AreEqual(nameof(SearchSettingsGroup.RankOptions), entries[0].Token);
    }

    [TestMethod]
    public void ProxyChangesShouldUseTheNestedProxySettings()
    {
        var settings = new NetworkSettingsGroup();
        string? proxy = null;
        var entries = SettingsBuilder.CreateGroup(settings)
            .Proxy(entry => entry.ProxyChanged += value => proxy = value)
            .Build();
        var expander = (IMultiValuesWithMainValueSettingsEntry<ISingleValueSettingsEntry<object>>) entries[0];
        expander.MainValue.Value = ProxyType.Custom;
        ((ISingleValueSettingsEntry<string>) expander.Entries[0]).Value = "http://localhost:1234";

        Assert.AreEqual("http://localhost:1234", proxy);
        Assert.AreEqual(ProxyType.Custom, settings.ProxySettings.ProxyType);
        entries[0].LocalValueReset(new AppSettings());
        Assert.IsNull(proxy);
        Assert.AreEqual(new ProxySettings(), settings.ProxySettings);
    }

    [TestMethod]
    public void ExpanderShouldReadItsOwnMetadataAndResolveSubSettingsOnce()
    {
        var settings = new TestSettings();
        var entries = SettingsBuilder.CreateGroup(settings)
            .MultiValuesWithSwitch(t => t.Child, t => t.Enabled,
                children => children.String(t => t.Text))
            .Build();
        var expander = (IMultiValuesWithMainValueSettingsEntry<ISingleValueSettingsEntry<bool>>) entries[0];

        Assert.AreEqual(1, settings.ReadCount);
        Assert.AreEqual("Group header", entries[0].Header);
        Assert.AreEqual("Value header", expander.MainValue.Header);
        expander.MainValue.Value = true;
        ((ISingleValueSettingsEntry<string>) expander.Entries[0]).Value = "changed";
        Assert.IsTrue(settings.Child.Enabled);
        Assert.AreEqual("changed", settings.Child.Text);
    }

    [TestMethod]
    public void NullSubSettingsShouldBeRejected()
    {
        var settings = new ApplicationSettingsGroup { FileCache = null! };

        Assert.ThrowsExactly<InvalidOperationException>(() => SettingsBuilder.CreateGroup(settings)
            .MultiValues(t => t.FileCache, null));
        Assert.ThrowsExactly<InvalidOperationException>(() => SettingsBuilder.CreateGroup(settings)
            .MultiValuesWithSwitch(t => t.FileCache, t => t.LimitFileCacheSize, null));
    }

    [TestMethod]
    public void NestedSettingsShouldRoundTripThroughGeneratedYamlSerializer()
    {
        var settings = new AppSettings();
        settings.ApplicationSettings.HomePage.HomePageRows = 10;
        settings.BrowsingExperienceSettings.AutoPlay.IllustrationViewerAutoPlayInterval = 17;
        settings.ApplicationSettings.FileCache.LimitFileCacheSize = true;
        settings.ApplicationSettings.FileCache.FileCacheSizeLimitInMegabytes = 1234;
        settings.BrowsingExperienceSettings.ThumbnailLayout.IllustrationGridItemSize = 321;
        settings.SearchSettings.RankOptions.NovelRankOption = Mako.Global.Enum.RankOption.Week;
        settings.DownloadSettings.DownloadFormats.NovelDownloadFormat = "test-format";
        settings.DownloadSettings.UseEHentaiOriginalImages = true;
        settings.NetworkSettings.PixivDomainFronting.EnablePixivDomainFronting = false;
        settings.NetworkSettings.GitHubDomainFronting.GitHubNameResolver = ["127.0.0.1"];
        settings.NetworkSettings.ProxySettings.Proxy = "http://localhost:1234";
        settings.NetworkSettings.ProxySettings.ProxyType = ProxyType.Custom;
        settings.NetworkSettings.EHentaiSite = GallerySite.ExHentai;
        settings.NetworkSettings.PreferEHentai = false;
        using var stream = new MemoryStream();

        YamlSerializer.Serialize(stream, settings, SettingsSerializerContext.Default.AppSettings);
        stream.Position = 0;
        var restored = YamlSerializer.Deserialize(stream, SettingsSerializerContext.Default.AppSettings)!;

        Assert.AreEqual(settings.ApplicationSettings.FileCache, restored.ApplicationSettings.FileCache);
        Assert.AreEqual(settings.ApplicationSettings.HomePage, restored.ApplicationSettings.HomePage);
        Assert.AreEqual(settings.BrowsingExperienceSettings.AutoPlay, restored.BrowsingExperienceSettings.AutoPlay);
        Assert.AreEqual(settings.BrowsingExperienceSettings.ThumbnailLayout, restored.BrowsingExperienceSettings.ThumbnailLayout);
        Assert.AreEqual(settings.SearchSettings.RankOptions, restored.SearchSettings.RankOptions);
        Assert.AreEqual(settings.DownloadSettings.DownloadFormats, restored.DownloadSettings.DownloadFormats);
        Assert.IsTrue(restored.DownloadSettings.UseEHentaiOriginalImages);
        Assert.AreEqual(settings.NetworkSettings.ProxySettings, restored.NetworkSettings.ProxySettings);
        Assert.AreEqual(GallerySite.ExHentai, restored.NetworkSettings.EHentaiSite);
        Assert.IsFalse(restored.NetworkSettings.PreferEHentai);
        Assert.IsFalse(restored.NetworkSettings.PixivDomainFronting.EnablePixivDomainFronting);
        CollectionAssert.AreEqual(new[] { "127.0.0.1" }, restored.NetworkSettings.GitHubDomainFronting.GitHubNameResolver);
    }

    [TestMethod]
    public void HomePageAndAutoPlayExpandersShouldImportAndResetTheirChildren()
    {
        var settings = new AppSettings();
        var home = SettingsBuilder.CreateGroup(settings.ApplicationSettings)
            .MultiValues(t => t.HomePage, entries => entries
                .Int(t => t.HomePageRows, 1, 12, 1)
                .Int(t => t.HomePageColumns, 1, 12, 1)
                .Bool(t => t.HideHomePageToolbar)
                .Bool(t => t.HideHomePageCardTitle))
            .Build()[0];
        var autoPlay = SettingsBuilder.CreateGroup(settings.BrowsingExperienceSettings)
            .MultiValues(t => t.AutoPlay, entries => entries
                .Int(t => t.IllustrationViewerAutoPlayInterval, 1, 60, 1)
                .Enum(t => t.IllustrationViewerAutoPlayMode)
                .Enum(t => t.IllustrationViewerAutoPlayScope))
            .Build()[0];
        var imported = new AppSettings();
        imported.ApplicationSettings.HomePage = new()
        {
            HomePageRows = 9,
            HomePageColumns = 3,
            HideHomePageToolbar = true,
            HideHomePageCardTitle = true
        };
        imported.BrowsingExperienceSettings.AutoPlay = new()
        {
            IllustrationViewerAutoPlayInterval = 13,
            IllustrationViewerAutoPlayMode = IllustrationViewerAutoPlayMode.Loop,
            IllustrationViewerAutoPlayScope = IllustrationViewerAutoPlayScope.AllWorks
        };

        home.LocalValueReset(imported);
        autoPlay.LocalValueReset(imported);
        Assert.AreEqual(imported.ApplicationSettings.HomePage, settings.ApplicationSettings.HomePage);
        Assert.AreEqual(imported.BrowsingExperienceSettings.AutoPlay, settings.BrowsingExperienceSettings.AutoPlay);

        home.LocalValueReset(new AppSettings());
        autoPlay.LocalValueReset(new AppSettings());
        Assert.AreEqual(new HomePageSettings(), settings.ApplicationSettings.HomePage);
        Assert.AreEqual(new AutoPlaySettings(), settings.BrowsingExperienceSettings.AutoPlay);
    }

    private sealed class GalleryRoutingHandler : HttpMessageHandler
    {
        public List<string> Hosts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var uri = request.RequestUri!;
            Hosts.Add(uri.Host);
            var html = uri.AbsolutePath switch
            {
                "/" => """<table class="itg"></table>""",
                "/g/123/0123456789/" => """<h1 id="gn">Sketchbook</h1>""",
                _ => throw new AssertFailedException($"Unexpected request to {uri.AbsolutePath}.")
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) });
        }
    }

    private sealed class TestSettings
    {
        private readonly TestSubSettings _child = new();

        public int ReadCount { get; private set; }

        [SettingsEntry(Header = "Group header")]
        public TestSubSettings Child
        {
            get
            {
                ++ReadCount;
                return _child;
            }
        }
    }

    private sealed class TestSubSettings
    {
        [SettingsEntry(Header = "Value header")]
        public bool Enabled { get; set; }

        public string Text { get; set; } = "";
    }
}
