// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AutoSettingsPage;
using AutoSettingsPage.Models;
using Avalonia;
using Avalonia.Styling;
using Emaki;
using Mako;
using Mako.Global.Enum;
using Microsoft.Extensions.DependencyInjection;
using Pixeval.AppManagement;
using Pixeval.AppManagement.Settings;
using Pixeval.Models.Extensions;
using Pixeval.Models.Galleries;
using Pixeval.Models.Options;
using Pixeval.Models.Settings;
using Pixeval.Models.Settings.Entries;
using Pixeval.Utilities;
using Pixeval.Utilities.IO.Caching;

namespace Pixeval.ViewModels;

public class SettingsPageViewModel : ViewModelBase
{
    public string CurrentVersion => AppInfo.AppVersion.CurrentVersionShortText;

    public DateTime LastCheckedUpdate
    {
        get => AppSettings.ApplicationSettings.LastCheckedUpdate;
        set => SetProperty(AppSettings.ApplicationSettings.LastCheckedUpdate, value, AppSettings.ApplicationSettings, (setting, v) => setting.LastCheckedUpdate = v);
    }

    public void RefreshLastCheckedUpdate() => OnPropertyChanged(nameof(LastCheckedUpdate));

    public AppSettings AppSettings => App.AppViewModel.AppSettings;

    public IEnumerable<ISettingsGroup> Groups => LocalGroups.Concat(ExtensionGroups).Concat(SiteGroups);

    public IReadOnlyList<ISettingsGroup> LocalGroups { get; }

    public IReadOnlyList<ImageSettingsGroup> SiteGroups { get; }

    public IReadOnlyList<ExtensionSettingsGroup> ExtensionGroups { get; } =
        App.AppViewModel.AppServiceProvider.GetRequiredService<ExtensionService>().SettingsGroups;

    public SettingsPageViewModel()
    {
        LocalSettingsEntryHelper.Initialize();

        var pixiv = ImageSettingsGroup.FromBitmap("Pixiv", new Uri("avares://Pixeval/Assets/Platforms/pixiv.png"));
        var ehentai = ImageSettingsGroup.FromBitmap("E-Hentai", new Uri("avares://Pixeval/Assets/Platforms/ehentai.png"));
        var sauceNao = ImageSettingsGroup.FromBitmap("SauceNAO", new Uri("avares://Pixeval/Assets/Platforms/saucenao.png"));
        var gitHub = ImageSettingsGroup.FromPath("GitHub", SvgResources.GitHub);
        SiteGroups = [pixiv, ehentai, sauceNao, gitHub];

        // Site groups reference entries here so import and reset only visit each setting once.
        LocalGroups = SettingsBuilder.CreateGroupList(AppSettings)
            .NewGroup(t => t.ApplicationSettings, group => group
                .Language(t => t.CultureName)
                .Enum(t => t.Theme,
                    entry => entry.ValueChanged += t => Application.Current?.RequestedThemeVariant = t switch
                    {
                        ApplicationTheme.Light => ThemeVariant.Light,
                        ApplicationTheme.Dark => ThemeVariant.Dark,
                        _ => ThemeVariant.Default
                    })
                .Font(t => t.AppFontFamily, entry => entry.ValueChanged += App.ApplyAppFontFamily)
                .Bool(t => t.UseFileCache)
                .MultiValuesWithSwitch(t => t.FileCache, t => t.LimitFileCacheSize,
                    entry => entry.Int(t => t.FileCacheSizeLimitInMegabytes, 1, 0x100000, 0x80,
                        t => t.ValueChanged += _value => _ = CacheHelper.EnforceCacheSizeLimitAsync()),
                    t => t.MainValue.ValueChanged += enabled =>
                    {
                        if (enabled)
                            _ = CacheHelper.EnforceCacheSizeLimitAsync();
                    })
                .MultiValues(t => t.HomePage, entries => entries
                    .Int(t => t.HomePageRows, 1, 12, 1)
                    .Int(t => t.HomePageColumns, 1, 12, 1)
                    .Bool(t => t.HideHomePageToolbar)
                    .Bool(t => t.HideHomePageCardTitle)))
            .NewGroup(t => t.NetworkSettings, group => group
                .Int(t => t.ApiRequestCooldown, 0, 5000, 100,
                    entry => entry.ValueChanged += value => App.AppViewModel.MakoClient.Configuration.ApiRequestCooldown = value)
                .ConfigLast(pixiv.Add)
                .DomainFronting(t => t.PixivDomainFronting, t => t.EnablePixivDomainFronting, entry =>
                        entry.Enum(t => t.PixivDomainFrontingType,
                                e => e.ValueChanged += t => App.AppViewModel.MakoClient.Configuration.DomainFrontingType = (DomainFrontingType) t)
                            .IPSet(t => t.PixivAppApiNameResolver)
                            .IPSet(t => t.PixivImageNameResolver)
                            .IPSet(t => t.PixivImageNameResolver2)
                            .IPSet(t => t.PixivOAuthNameResolver)
                            .IPSet(t => t.PixivAccountNameResolver)
                            .IPSet(t => t.PixivWebApiNameResolver),
                    entry => entry.MainValue.ValueChanged += t => App.AppViewModel.MakoClient.Configuration.DomainFronting = t)
                .ConfigLast(pixiv.Add)
                .DomainFronting(t => t.GitHubDomainFronting, t => t.EnableGitHubDomainFronting, entry => entry
                    .IPSet(t => t.GitHubNameResolver)
                    .IPSet(t => t.GitHubApiNameResolver)
                    .IPSet(t => t.GitHubAvatarNameResolver)
                    .IPSet(t => t.GitHubUserContentNameResolver)
                    .IPSet(t => t.GitHubAssetsNameResolver)
                    .IPSet(t => t.GitHubCodeloadNameResolver), gitHub.Add)
                .Proxy(entry => entry.ProxyChanged += t => App.AppViewModel.MakoClient.Configuration.Proxy = t)
                .String(t => t.MirrorHost,
                    entry => entry.ValueChanged += t => App.AppViewModel.MakoClient.Configuration.MirrorHost = t)
                .ConfigLast(pixiv.Add)
                .String(t => t.WebCookie,
                    entry => entry.ValueChanged += t => App.AppViewModel.MakoClient.Configuration.Cookie = t)
                .ConfigLast(pixiv.Add)
                .Enum(t => t.EHentaiSite,
                    entry => entry.ValueChanged += site => App.AppViewModel.AppServiceProvider
                        .GetRequiredService<EHentaiClient>().Configuration.Site = (GallerySite) site)
                .ConfigLast(ehentai.Add)
                .Add(new EHentaiSessionSettingsEntry())
                .ConfigLast(ehentai.Add)
                .Bool(t => t.PreferEHentai,
                    entry => entry.ValueChanged += enabled => App.AppViewModel.AppServiceProvider
                        .GetRequiredService<EHentaiClient>().Configuration.PreferEHentai = enabled)
                .ConfigLast(ehentai.Add))
            .NewGroup(t => t.BrowsingExperienceSettings, group => group
                .MultiValuesWithMainValue(t => t.ThumbnailLayout, t => t.ThumbnailLayoutType, entries => entries
                    .Int(t => t.IllustrationLinedFlowItemHeight, 50, 1000, 10)
                    .Int(t => t.IllustrationGridItemSize, 50, 1000, 10)
                    .Int(t => t.IllustrationGridLineSize, 50, 1000, 10)
                    .Int(t => t.IllustrationMasonryColumnWidth, 50, 1000, 10))
                .Enum(t => t.EHentaiLayoutType, ehentai.Add)
                .Enum(t => t.BrowseMode)
                .Enum(t => t.BrowseDirection)
                .MultiValues(t => t.AutoPlay, entries => entries
                    .Int(t => t.IllustrationViewerAutoPlayInterval, 1, 60, 1)
                    .Enum(t => t.IllustrationViewerAutoPlayMode)
                    .Enum(t => t.IllustrationViewerAutoPlayScope))
                .Enum(t => t.TargetFilter, pixiv.Add)
                .Collection(t => t.BlockedTags)
                .Collection(t => t.PinnedTags, pixiv.Add)
                .BlockedUsers(t => t.BlockedUsers, pixiv.Add)
                .Bool(t => t.OpenWorkInfoByDefault)
                .Bool(t => t.OpenUserInfoByDefault))
            .NewGroup(t => t.SearchSettings, group => group
                .String(t => t.SauceNaoApiKey, sauceNao.Add)
                .Add(new EHentaiTagTranslationSettingsEntry(group.Settings), entry =>
                    entry.ValueChanged += _ => App.AppViewModel.AppServiceProvider
                        .GetRequiredService<EHentaiTagService>().NotifyTranslationChanged())
                .ConfigLast(ehentai.Add)
                .Enum(t => t.DefaultSimpleWorkType, pixiv.Add)
                .MultiValues(t => t.RankOptions, entry =>
                    entry.Enum(
                            WorkTypeEnum.Illustration,
                            t => t.IllustrationRankOption,
                            SimpleWorkType.Illustration)
                        .Enum(
                            WorkTypeEnum.Novel,
                            t => t.NovelRankOption,
                            SimpleWorkType.Novel), pixiv.Add))
            .NewGroup(t => t.DownloadSettings, group => group
                .Bool(t => t.OverwriteDownloadedFile)
                .Bool(t => t.UseEHentaiOriginalImages,
                    entry => entry.ValueChanged += enabled => App.AppViewModel.AppServiceProvider
                        .GetRequiredService<EHentaiClient>().Configuration.UseOriginalImages = enabled)
                .ConfigLast(ehentai.Add)
                .Int(t => t.MaxDownloadTaskConcurrencyLevel, 1, Environment.ProcessorCount, 1,
                    entry => entry.ValueChanged += t => App.AppViewModel.HistoryPersistHelper.DownloadManager.ConcurrencyDegree = t)
                .DownloadMacro(t => t.DownloadPathMacro)
                .MultiValues(t => t.DownloadFormats, entry =>
                    entry.IllustrationDownloadFormat()
                        .UgoiraDownloadFormat()
                        .NovelDownloadFormat())
                .WorkSubscriptions(t => t.WorkSubscriptions, pixiv.Add))
#if PIXEVAL_MCP
            .NewGroup(t => t.McpSettings, group => group
                .Bool(t => t.EnableServer, entry => entry.ValueChanged += value =>
                {
                    _ = ApplyMcpSettingsAsync();
                })
                .Int(t => t.Port, 1, 65535, 1, entry => entry.ValueChanged += value =>
                {
                    _ = ApplyMcpSettingsAsync();
                })
                .Bool(t => t.EnableWriteTools)
                .Int(t => t.MaxBinaryResourceMegabytes, 1, McpSettingsGroup.MaxBinaryResourceMegabytesLimit, 1))
#endif
            .Build();
    }

#if PIXEVAL_MCP
    private static async Task ApplyMcpSettingsAsync()
    {
        try
        {
            if (App.AppViewModel.AppServiceProvider.GetService<IPixevalMcpService>() is { } service)
                await service.ApplySettingsAsync();
        }
        catch (Exception e)
        {
            App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>()
                .LogError("Failed to apply Pixeval MCP settings", e);
        }
    }
#endif
}
