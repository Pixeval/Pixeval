// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Pixeval.Controls;
using Pixeval.I18N;
using Pixeval.Models.Blocking;
using Pixeval.Models.Download;
using Pixeval.Utilities;
using Pixeval.Utilities.IO.Caching;

namespace Pixeval.ViewModels;

public partial class IllustrationItemViewModel
{
    [RelayCommand]
    private static async Task CopyAsync(Image? parameter)
    {
        if (parameter is not { Source: Bitmap })
            return;
        if (TopLevel.GetTopLevel(parameter) is not
            { ViewContainer: { } viewContainer, Clipboard: { } clipboard })
            return;
        if (Source.GetCache(parameter) is not { } key)
            return;
        using var bitmap = await CacheHelper.GetBitmapAsync(Source.GetPlatform(parameter), key);
        await clipboard.SetBitmapAsync(bitmap);
        await clipboard.FlushAsync();
        viewContainer?.ShowSuccess(I18NManager.GetResource(MiscResources.Copied));
    }

    /// <inheritdoc />
    protected override Task SaveAsync(Control? parameter) => SaveImageAsync(parameter, -1);

    internal Task SaveImageAsync(Control? parameter, int setIndex)
    {
        if (BlockedContentHelper.IsBlockedPlaceholder(Entry))
            return Task.CompletedTask;

        var path = App.AppViewModel.AppSettings.DownloadSettings.DownloadPathMacro;
        var factory = App.AppViewModel.AppServiceProvider.GetRequiredService<IllustrationDownloadTaskFactory>();
        var task = factory.Create(Entry, path, setIndex);
        App.AppViewModel.HistoryPersistHelper.DownloadManager.QueueTask(task);
        TopLevel.GetTopLevel(parameter)?.ViewContainer?.ShowSuccess(I18NManager.GetResource(EntryItemResources.DownloadTaskCreated));
        return Task.CompletedTask;
    }
}
