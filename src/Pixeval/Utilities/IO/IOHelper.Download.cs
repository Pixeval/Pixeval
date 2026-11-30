// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Buffers;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Platform;
using Avalonia.Threading;
using Pixeval.AppManagement;

namespace Pixeval.Utilities.IO;

public static partial class IoHelper
{
    private static readonly TimeSpan _DownloadReadTimeout = TimeSpan.FromSeconds(30);

    private static Uri ResolveAssetUri(Uri uri) =>
        uri.Scheme is "pixivassets"
            ? new Uri(uri.OriginalString.Replace("pixivassets://", AppInfo.AssetsPathPrefix))
            : uri;

    private static async Task<Exception?> DownloadStreamCoreAsync(
        HttpClient httpClient,
        Stream destination,
        Uri uri,
        IProgress<double>? progress = null,
        long startPosition = 0,
        int bufferSize = 1 << 15,
        Func<Stream, CancellationToken, Task>? onDataAvailable = null,
        TimeSpan? readTimeout = null,
        Action<HttpContentHeaders>? onHeaders = null,
        CancellationToken token = default)
    {
        try
        {
            if (0 > startPosition)
                return new ArgumentOutOfRangeException(nameof(startPosition), "Too small");

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);

            if (startPosition is not 0)
                request.Headers.Range = new(startPosition, null);

            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);

            var responseLength = null as long?;
            switch (response.StatusCode)
            {
                case HttpStatusCode.OK:
                    destination.Position = 0;
                    responseLength = response.Content.Headers.ContentLength;
                    break;
                case HttpStatusCode.PartialContent:
                    destination.Position = response.Content.Headers.ContentRange?.From ?? startPosition;
                    responseLength = response.Content.Headers.ContentRange?.Length ?? response.Content.Headers.ContentLength + destination.Position;
                    break;
                case HttpStatusCode.RequestedRangeNotSatisfiable:
                    if (response.Content.Headers.ContentRange?.Length is { } length && length != startPosition)
                        return new ArgumentOutOfRangeException(nameof(startPosition), $"416: {nameof(HttpStatusCode.RequestedRangeNotSatisfiable)}");
                    if (progress is not null)
                        Dispatcher.UIThread.Post(() => progress.Report(100));
                    return null;
            }

            _ = response.EnsureSuccessStatusCode();
            onHeaders?.Invoke(response.Content.Headers);

            await using var contentStream = await response.Content.ReadAsStreamAsync(token);
            using var readCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);

            var buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                var totalRead = destination.Position;
                var lastReported = Stopwatch.GetTimestamp();
                while (true)
                {
                    // Limit each network read, rather than the total duration of a slow download.
                    readCancellation.CancelAfter(readTimeout ?? _DownloadReadTimeout);
                    int bytesRead;
                    try
                    {
                        bytesRead = await contentStream.ReadAsync(new(buffer), readCancellation.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException ex) when (!token.IsCancellationRequested && readCancellation.IsCancellationRequested)
                    {
                        return new TimeoutException(null, ex);
                    }
                    finally
                    {
                        readCancellation.CancelAfter(Timeout.InfiniteTimeSpan);
                    }

                    if (bytesRead is 0)
                        break;

                    await destination.WriteAsync(new(buffer, 0, bytesRead), token).ConfigureAwait(false);
                    totalRead += bytesRead;
                    if (onDataAvailable is not null)
                    {
                        // The reader borrows the buffer exclusively; never copy the growing download.
                        var position = destination.Position;
                        try
                        {
                            await onDataAvailable(destination, token).ConfigureAwait(false);
                        }
                        finally
                        {
                            destination.Position = position;
                        }
                    }
                    // reduce the frequency of the invocation of the callback, otherwise it will draw a severe performance impact

                    var now = Stopwatch.GetTimestamp();
                    if (Stopwatch.GetElapsedTime(lastReported, now) >= TimeSpan.FromMilliseconds(500) && progress is not null && responseLength is > 0)
                    {
                        lastReported = now;
                        var percentage = totalRead / (double) responseLength * 100;
                        Dispatcher.UIThread.Post(() => progress.Report(percentage)); // percentage, 100 as base
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            if (progress is not null)
                Dispatcher.UIThread.Post(() => progress.Report(100));
            return null;
        }
        catch (Exception e)
        {
            return e;
        }
    }

    private static async Task<Result<Stream>> DownloadMemoryStreamCoreAsync(
        HttpClient httpClient,
        Uri uri,
        IProgress<double>? progress = null,
        long startPosition = 0,
        int bufferSize = 4096,
        Func<Stream, CancellationToken, Task>? onDataAvailable = null,
        CancellationToken token = default)
    {
        Stream? streamToDispose = null;
        try
        {
            if (uri.IsFile)
            {
                progress?.Report(100);
                return Result<Stream>.AsSuccess(File.OpenAsyncRead(uri.LocalPath));
            }

            uri = ResolveAssetUri(uri);
            if (uri.Scheme is "avares")
            {
                progress?.Report(100);
                return Result<Stream>.AsSuccess(AssetLoader.Open(uri));
            }

            var stream = Streams.RentStream();
            streamToDispose = stream;
            var result = await DownloadStreamCoreAsync(
                httpClient,
                stream,
                uri,
                progress,
                startPosition,
                bufferSize,
                onDataAvailable,
                token: token);
            if (result is not null)
                return Result<Stream>.AsFailure(result);

            stream.Position = 0;
            streamToDispose = null;
            return Result<Stream>.AsSuccess(stream);
        }
        catch (Exception e)
        {
            return Result<Stream>.AsFailure(e);
        }
        finally
        {
            if (streamToDispose is not null)
                try
                {
                    await streamToDispose.DisposeAsync();
                }
                catch
                {
                    // Disposal must not replace the original download failure.
                }
        }
    }

    extension(HttpClient httpClient)
    {
        /// <summary>
        /// Attempts to download the content that are located by the <paramref name="url" /> argument
        /// to a <see cref="Memory{T}" /> asynchronously
        /// </summary>
        public async Task<Result<Memory<byte>>> DownloadByteArrayAsync(string url)
        {
            try
            {
                return Result<Memory<byte>>.AsSuccess(await httpClient.GetByteArrayAsync(url));
            }
            catch (Exception e)
            {
                return Result<Memory<byte>>.AsFailure(e);
            }
        }

        /// <inheritdoc cref="DownloadStreamAsync"/>
        public async Task<Result<Stream>> DownloadMemoryStreamAsync(string url,
            IProgress<double>? progress = null,
            long startPosition = 0,
            int bufferSize = 4096,
            CancellationToken token = default)
        {
            try
            {
                return await httpClient.DownloadMemoryStreamAsync(
                    new Uri(url), progress, startPosition, bufferSize, token: token);
            }
            catch (Exception e)
            {
                return Result<Stream>.AsFailure(e);
            }
        }

        /// <inheritdoc cref="DownloadStreamAsync"/>
        public Task<Result<Stream>> DownloadMemoryStreamAsync(
            Uri uri,
            IProgress<double>? progress = null,
            long startPosition = 0,
            int bufferSize = 4096,
            Func<Stream, CancellationToken, Task>? onDataAvailable = null,
            CancellationToken token = default)
            => DownloadMemoryStreamCoreAsync(httpClient, uri, progress, startPosition, bufferSize, onDataAvailable, token);

        /// <summary>
        /// Downloads or copies the content located by <paramref name="uri" /> to a
        /// <see cref="Stream" /> with progress support.
        /// </summary>
        internal async Task<Exception?> DownloadStreamAsync(
            Stream destination,
            Uri uri,
            IProgress<double>? progress = null,
            long startPosition = 0,
            int bufferSize = 1 << 15,
            TimeSpan? readTimeout = null,
            Action<HttpContentHeaders>? onHeaders = null,
            CancellationToken token = default)
        {
            try
            {
                uri = ResolveAssetUri(uri);
                if (!uri.IsFile && uri.Scheme is not "avares")
                    return await DownloadStreamCoreAsync(httpClient, destination, uri, progress, startPosition,
                        bufferSize, readTimeout: readTimeout, onHeaders: onHeaders, token: token).ConfigureAwait(false);

                await using var source = (await DownloadMemoryStreamCoreAsync(
                    httpClient,
                    uri,
                    progress,
                    startPosition,
                    bufferSize,
                    token: token)).UnwrapOrThrow();
                await source.CopyToAsync(destination, token);
                progress?.Report(100);
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
        }
    }
}
