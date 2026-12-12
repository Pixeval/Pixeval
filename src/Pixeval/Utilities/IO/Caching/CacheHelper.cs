// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AnimatedControls.Avalonia;
using Avalonia;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using Misaki;
using Pixeval.AppManagement;
using Pixeval.AppManagement.Settings;

namespace Pixeval.Utilities.IO.Caching;

public static class CacheHelper
{
    public static string CachePath { get; } = Path.Combine(AppInfo.CacheFolder, "FileCache");

    private static readonly FileCache _FileCache = new(CachePath);

    /// <summary>
    /// Dispose无效果，可以反复用
    /// </summary>
    public static readonly Lazy<Bitmap> WrappedImageNotAvailable =
        new(() => new UndisposableBitmap(AppInfo.GetImageNotAvailableStream()));

    /// <summary>
    /// Dispose无效果，可以反复用
    /// </summary>
    public static readonly Lazy<IAnimatedBitmap> AnimatedImageNotAvailable =
        new(() => IAnimatedBitmap.Load([WrappedImageNotAvailable.Value], [100]));

    public static Task PurgeCacheAsync(CancellationToken token = default) => _FileCache.PurgeAsync(token);

    public static Task EnforceCacheSizeLimitAsync(CancellationToken token = default)
    {
        var settings = App.AppViewModel.AppSettings.ApplicationSettings;
        if (!settings.FileCache.LimitFileCacheSize)
            return Task.CompletedTask;

        return _FileCache.EnforceSizeLimitAsync(GetCacheSizeLimitInBytes(), token);
    }

    private static long GetCacheSizeLimitInBytes()
    {
        var sizeInMegabytes =
            Math.Max(1, App.AppViewModel.AppSettings.ApplicationSettings.FileCache.FileCacheSizeLimitInMegabytes);
        return sizeInMegabytes * 1024L * 1024L;
    }

    /// <summary>
    /// 从缓存或平台下载客户端读取 ZIP，按归档内的顺序和逐帧间隔构造动画。
    /// </summary>
    public static async ValueTask<IAnimatedBitmap> GetZipAnimationAsync(
        string platform,
        ZipFrameSource archive,
        IProgress<double>? progress = null,
        Func<Stream, CancellationToken, Task>? onDataAvailable = null,
        CancellationToken token = default)
    {
        var sourceStream = await GetStreamAsync(
            platform,
            archive.Uri.OriginalString,
            progress,
            onDataAvailable,
            token).ConfigureAwait(false);
        if (sourceStream is null)
            return AnimatedImageNotAvailable.Value;

        IReadOnlyList<MemoryStream>? frames = null;
        try
        {
            frames = await Streams.ReadZipAsync(sourceStream, true).ConfigureAwait(false);
            sourceStream = null;
            token.ThrowIfCancellationRequested();
            var bitmap = IAnimatedBitmap.Load(frames, archive.Delays, true);
            frames = null;
            return bitmap;
        }
        finally
        {
            if (sourceStream is not null)
                await sourceStream.DisposeAsync().ConfigureAwait(false);
            if (frames is not null)
                foreach (var frame in frames)
                    await frame.DisposeAsync().ConfigureAwait(false);
        }
    }

    public static ValueTask<IAnimatedBitmap> GetSingleImageAsync(
        string platform,
        Uri uri,
        IProgress<double>? progress = null,
        Func<Stream, CancellationToken, Task>? onDataAvailable = null,
        CancellationToken token = default) =>
        LoadImageAsync(platform, uri.OriginalString, progress, onDataAvailable, token);

    public static Task<IAnimatedBitmap> GetAnimatedBitmapAsync(
        string platform,
        string key,
        IProgress<double>? progress = null,
        CancellationToken token = default) =>
        LoadImageAsync(platform, key, progress, null, token).AsTask();

    private static async ValueTask<IAnimatedBitmap> LoadImageAsync(
        string platform,
        string key,
        IProgress<double>? progress,
        Func<Stream, CancellationToken, Task>? onDataAvailable,
        CancellationToken token)
    {
        try
        {
            var stream = await GetStreamAsync(platform, key, progress, onDataAvailable, token).ConfigureAwait(false);
            return stream is null ? AnimatedImageNotAvailable.Value : IAnimatedBitmap.Load(stream, true);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>()
                .LogError(nameof(LoadImageAsync), e);
        }

        return AnimatedImageNotAvailable.Value;
    }

    public static async Task<IAnimatedBitmap> GetFrameSequenceAsync(
        string platform,
        FrameSequenceSource sequence,
        IProgress<double>? progress = null,
        Func<Stream, CancellationToken, Task>? onDataAvailable = null,
        CancellationToken token = default)
    {
        var client = App.AppViewModel.GetRequiredPlatformService<IDownloadHttpClientService>(platform)
            .GetImageDownloadClient();
        var count = sequence.Frames.Count;
        var imageList = new List<BitmapOrStream>(count);
        var delayList = new List<int>(count);
        IAnimatedBitmap? bitmap = null;
        try
        {
            foreach (var (uri, msDelay) in sequence.Frames)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var stream = TryGetStream(uri.OriginalString) ?? await DownloadAndCacheAsync(
                        client,
                        uri,
                        progress is null ? null : new FrameProgress(progress, imageList.Count, count),
                        onDataAvailable,
                        token).ConfigureAwait(false);
                    imageList.Add(stream is null ? WrappedImageNotAvailable.Value : stream);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>()
                        .LogError(nameof(GetFrameSequenceAsync), e);
                    imageList.Add(WrappedImageNotAvailable.Value);
                }

                delayList.Add(msDelay);
            }

            token.ThrowIfCancellationRequested();
            bitmap = IAnimatedBitmap.Load(imageList, delayList, true);
            return bitmap;
        }
        finally
        {
            if (bitmap is null)
                foreach (var image in imageList)
                    image.Dispose();
        }
    }

    /// <summary>
    /// 保证<see cref="Stream.Position"/>为0
    /// </summary>
    public static async ValueTask<Stream?> GetImageStreamAsync(
        string platform,
        string key,
        IProgress<double>? progress = null,
        CancellationToken token = default)
    {
        try
        {
            return await GetStreamAsync(platform, key, progress, token: token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>()
                .LogError(nameof(GetImageStreamAsync), e);
        }

        return null;
    }

    public static async ValueTask<Bitmap> GetBitmapAsync(
        string platform,
        string key,
        IProgress<double>? progress = null,
        int? desiredWidth = null,
        PixelSize? desiredSize = null,
        CancellationToken decodeToken = default,
        CancellationToken token = default)
    {
        try
        {
            return await GetStreamAsync(platform, key, progress, token: token).ConfigureAwait(false) is { } stream
                ? await stream.DecodeBitmapImageAsync(true, desiredWidth, desiredSize, decodeToken).ConfigureAwait(false)
                : WrappedImageNotAvailable.Value;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || decodeToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>()
                .LogError(nameof(GetBitmapAsync), e);
        }

        return WrappedImageNotAvailable.Value;
    }

    /// <summary>
    /// 本方法会根据<see cref="ApplicationSettingsGroup.UseFileCache"/>判断是否使用文件缓存
    /// </summary>
    /// <returns><see langword="null"/>表示下载失败</returns>
    private static ValueTask<Stream?> GetStreamAsync(
        string platform,
        string key,
        IProgress<double>? progress = null,
        Func<Stream, CancellationToken, Task>? onDataAvailable = null,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (TryGetStream(key) is { } stream)
            return new(stream);

        var client = App.AppViewModel.GetRequiredPlatformService<IDownloadHttpClientService>(platform)
            .GetImageDownloadClient();
        return DownloadAndCacheAsync(client, new Uri(key), progress, onDataAvailable, token);
    }

    private static async ValueTask<Stream?> DownloadAndCacheAsync(
        HttpClient client,
        Uri uri,
        IProgress<double>? progress,
        Func<Stream, CancellationToken, Task>? onDataAvailable,
        CancellationToken token)
    {
        var result = await client.DownloadMemoryStreamAsync(
            uri,
            progress,
            onDataAvailable: onDataAvailable,
            token: token).ConfigureAwait(false);
        if (result is not Result<Stream>.Success(var stream))
        {
            token.ThrowIfCancellationRequested();
            return null;
        }

        var settings = App.AppViewModel.AppSettings.ApplicationSettings;
        if (settings.UseFileCache)
        {
            var sizeLimit = settings.FileCache.LimitFileCacheSize ? GetCacheSizeLimitInBytes() : (long?) null;
            _ = _FileCache.TryCache(uri.OriginalString, stream, sizeLimit);
            stream.Position = 0;
        }

        return stream;
    }

    /// <summary>
    /// 保证<see cref="Stream.Position"/>为0
    /// </summary>
    public static Stream? TryGetStream(string key)
    {
        try
        {
            return App.AppViewModel.AppSettings.ApplicationSettings.UseFileCache
                ? _FileCache.TryOpen(key)
                : null;
        }
        catch (Exception e)
        {
            App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>()
                .LogError(nameof(TryGetStream), e);
        }

        return null;
    }

    private sealed class FrameProgress(IProgress<double> progress, int completed, int count) : IProgress<double>
    {
        public void Report(double value) => progress.Report((completed * 100d + value) / count);
    }
}

file class UndisposableBitmap(Stream stream) : Bitmap(stream)
{
    /// <inheritdoc />
    public override void Dispose()
    {
    }

    public void DisposeForce()
    {
        base.Dispose();
    }
}
