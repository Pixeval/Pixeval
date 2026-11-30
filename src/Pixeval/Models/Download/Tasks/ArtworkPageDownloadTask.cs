// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Misaki;
using Pixeval.Download;
using Pixeval.Extensions.Common.FormatProviders;
using Pixeval.Models.Extensions;
using Pixeval.Utilities;
using Pixeval.Utilities.IO;
using SkiaSharp;

namespace Pixeval.Models.Download.Tasks;

internal sealed class ArtworkPageDownloadTask(ArtworkDownloadTaskGroup group, int index, string? savedExtension)
    : ImageDownloadTask(group.GetPagePath(index, savedExtension), group.DatabaseEntry.State, group.Entry.Platform)
{
    private string? _extension = savedExtension;

    protected override async Task<bool> DownloadAsync(HttpClient client, bool overwrite, CancellationToken token)
    {
        if (!overwrite)
        {
            if (_extension?.StartsWith(ArtworkDownloadTaskGroup.FramesPrefix, StringComparison.Ordinal) is true)
            {
                if (DownloadTaskFileHelper.GetExistingFrameExtensions(Destination, _extension) is { } existing)
                {
                    _extension = existing;
                    group.SaveExtension(index, existing);
                    return false;
                }
            }
            else if (File.Exists(Destination))
                return false;
        }

        var service = App.AppViewModel.GetRequiredPlatformService<IGetArtworkService>(group.Entry.Platform);
        var page = await service.GetPageAsync(group.Entry, index, token);
        var parent = Path.GetDirectoryName(Path.GetFullPath(group.GetPagePath(index, null)))!;
        var staging = Directory.CreateDirectory(Path.Combine(parent, Guid.NewGuid() + IoHelper.PixevalTempExtension));
        try
        {
            var (path, extension) = (page.Original ?? page.Display) switch
            {
                FileSource file => await DownloadFileAsync(client, staging.FullName, file, overwrite, token),
                ZipFrameSource zip => await DownloadZipAsync(client, staging.FullName, zip, token),
                FrameSequenceSource frames => await DownloadFramesAsync(client, staging.FullName, frames, token),
                _ => throw new NotSupportedException("Unsupported artwork page source.")
            };
            token.ThrowIfCancellationRequested();
            var destination = group.GetPagePath(index, extension);
            bool committed;
            if (path is null)
                committed = false;
            else if (Directory.Exists(path))
                (committed, extension) = DownloadTaskFileHelper.CommitFrameDirectory(path, destination, overwrite, _extension);
            else
                committed = DownloadTaskFileHelper.CommitDownloadedFile(path, destination, overwrite);
            Destination = destination;
            _extension = extension;
            group.SaveExtension(index, extension);
            return committed;
        }
        finally
        {
            staging.Delete(true);
        }
    }

    private async Task<(string? Path, string Extension)> DownloadFileAsync(
        HttpClient client,
        string folder,
        FileSource file,
        bool overwrite,
        CancellationToken token)
    {
        var input = Path.Combine(folder, "source");
        var headers = await DownloadToFileAsync(client, file.Uri, input, token);
        var (extension, animated) = InspectFile(input, file.Uri, file.FileName, headers);
        var format = animated is false
            ? group.ImageFormat.ExtensionFormatExtension
            : group.AnimationFormat.ExtensionFormatExtension;
        if (format is null)
            return (input, extension);
        var outputExtension = "." + format.TrimStart('.');
        if (DownloadTaskFileHelper.ShouldSkipExistingFile(group.GetPagePath(index, outputExtension), overwrite))
            return (null, outputExtension);
        if (animated is null)
            throw new NotSupportedException($"Cannot decode {extension} for conversion to {format}.");

        CurrentState = DownloadState.Pending;
        var output = Path.Combine(folder, "output" + outputExtension);
        await using var stream = File.OpenAsyncRead(input);
        if (animated is true)
        {
            var frames = await IoHelper.SplitAnimatedImageStreamAsync(stream, token);
            try
            {
                await FormatAnimationAsync(frames, output, format, token);
            }
            finally
            {
                foreach (var frame in frames.Keys)
                    await frame.DisposeAsync();
            }
        }
        else
        {
            var provider = Extensions.GetStaticImageFormatProvider(format) ?? throw new NotSupportedException(format);
            await provider.FormatImageAsync(stream, output);
        }

        return (output, Path.GetExtension(output));
    }

    private async Task<(string Path, string Extension)> DownloadZipAsync(
        HttpClient client,
        string folder,
        ZipFrameSource zip,
        CancellationToken token)
    {
        var input = Path.Combine(folder, "source.zip");
        await DownloadToFileAsync(client, zip.Uri, input, token);
        CurrentState = DownloadState.Pending;
        await using var source = File.OpenAsyncRead(input);
        using var archive = new ZipArchive(source, ZipArchiveMode.Read);
        var entries = archive.Entries.Where(entry => entry.Name.Length > 0).ToArray();
        if (entries.Length is 0 || entries.Length != zip.Delays.Count)
            throw new InvalidDataException("The archive's frame count does not match its playback intervals.");
        if (group.AnimationFormat.ExtensionFormatExtension is not { } format)
            return (input, ".zip");

        var frames = new string[entries.Length];
        for (var i = 0; i < entries.Length; ++i)
        {
            token.ThrowIfCancellationRequested();
            frames[i] = Path.Combine(folder, i.ToString());
            await using var entry = await entries[i].OpenAsync(token);
            await using var output = FileHelper.OpenAsyncWriteCreateParent(frames[i]);
            await entry.CopyToAsync(output, token);
        }
        return await FormatFrameFilesAsync(folder, frames, zip.Delays, format, token);
    }

    private async Task<(string Path, string Extension)> DownloadFramesAsync(
        HttpClient client,
        string folder,
        FrameSequenceSource sequence,
        CancellationToken token)
    {
        if (sequence.Frames.Count is 0)
            throw new InvalidDataException("The animation has no frames.");

        var directory = Directory.CreateDirectory(Path.Combine(folder, "frames"));
        var frames = new string[sequence.Frames.Count];
        var extensions = new string[frames.Length];
        var delays = new int[frames.Length];
        for (var i = 0; i < frames.Length; ++i)
        {
            token.ThrowIfCancellationRequested();
            var (uri, delay) = sequence.Frames[i];
            var input = Path.Combine(directory.FullName, i.ToString());
            var headers = await DownloadToFileAsync(client, uri, input, token);
            (extensions[i], _) = InspectFile(input, uri, null, headers);
            frames[i] = input + extensions[i];
            File.Move(input, frames[i]);
            delays[i] = delay;
            ProgressPercentage = (i + 1d) * 100 / frames.Length;
        }
        CurrentState = DownloadState.Pending;
        if (group.AnimationFormat.ExtensionFormatExtension is { } format)
            return await FormatFrameFilesAsync(folder, frames, delays, format, token);

        var intervals = Path.Combine(directory.FullName, ArtworkDownloadTaskGroup.IntervalsFile);
        await File.WriteAllTextAsync(intervals, string.Join(',', delays), token);
        return (directory.FullName, ArtworkDownloadTaskGroup.FramesPrefix + string.Join('|', extensions));
    }

    private static async Task<(string Path, string Extension)> FormatFrameFilesAsync(
        string folder,
        IReadOnlyList<string> files,
        IReadOnlyList<int> delays,
        string format,
        CancellationToken token)
    {
        var streams = new Dictionary<Stream, int>(files.Count);
        try
        {
            for (var i = 0; i < files.Count; ++i)
                streams.Add(File.OpenAsyncRead(files[i]), delays[i]);
            var output = Path.Combine(folder, "output." + format.TrimStart('.'));
            await FormatAnimationAsync(streams, output, format, token);
            return (output, Path.GetExtension(output));
        }
        finally
        {
            foreach (var stream in streams.Keys)
                await stream.DisposeAsync();
        }
    }

    private static Task FormatAnimationAsync(
        IReadOnlyDictionary<Stream, int> frames,
        string path,
        string format,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var provider = Extensions.GetAnimatedImageFormatProvider(format) ?? throw new NotSupportedException(format);
        return provider.FormatImageAsync(frames, path);
    }

    private static ExtensionService Extensions => App.AppViewModel.AppServiceProvider.GetRequiredService<ExtensionService>();

    private static (string Extension, bool? Animated) InspectFile(
        string path,
        Uri uri,
        string? fileName,
        HttpContentHeaders? headers)
    {
        using var stream = File.OpenRead(path);
        var suggested = Path.GetExtension(fileName)?.ToLowerInvariant();
        if (string.IsNullOrEmpty(suggested))
        {
            var disposition = headers?.ContentDisposition;
            var name = disposition?.FileNameStar ?? disposition?.FileName ?? uri.AbsolutePath;
            suggested = Path.GetExtension(name.Trim('"')).ToLowerInvariant();
        }
        using var codec = SKCodec.Create(new SKManagedStream(stream, false));
        if (codec is not null)
        {
            var extension = IoHelper.GetEncodedImageExtension(codec.EncodedFormat);
            var animated = codec.FrameCount > 1;
            var unsupportedAnimation = !animated && extension is ".png" && IoHelper.HasPngAnimation(stream);
            if ((extension is ".jpg" && suggested is ".jpeg")
                || (extension is ".png" && (animated || unsupportedAnimation) && suggested is ".apng"))
                extension = suggested;
            return (extension, unsupportedAnimation ? null : animated);
        }

        // Preserve originals for formats the installed Skia codec cannot open.
        var fallback = headers?.ContentType?.MediaType?.ToLowerInvariant() switch
        {
            "video/mp4" => ".mp4",
            "video/webm" => ".webm",
            "image/jxl" => ".jxl",
            "image/tiff" => ".tiff",
            "image/svg+xml" => ".svg",
            _ when suggested is ".mp4" or ".webm" or ".jxl" or ".tif" or ".tiff" or ".svg" or ".heic" or ".avif" => suggested,
            _ => throw new InvalidDataException("The downloaded file has no recognized media format.")
        };
        return (fallback, null);
    }

    private IEnumerable<string> GetFrameFiles()
    {
        var extensions = _extension![ArtworkDownloadTaskGroup.FramesPrefix.Length..].Split('|');
        for (var i = 0; i < extensions.Length; ++i)
        {
            var extension = extensions[i];
            if (extension.Length > 1 && extension[0] == '.' && extension[1..].All(char.IsAsciiLetterOrDigit))
                yield return Path.Combine(Destination, $"{i}{extension}");
        }
        yield return Path.Combine(Destination, ArtworkDownloadTaskGroup.IntervalsFile);
    }

    public override void Delete()
    {
        if (_extension?.StartsWith(ArtworkDownloadTaskGroup.FramesPrefix, StringComparison.Ordinal) is true)
        {
            if (Directory.Exists(Destination))
            {
                foreach (var file in GetFrameFiles())
                    File.Delete(file);
                FileHelper.DeleteEmptyFolder(Destination);
            }
        }
        else
            base.Delete();
    }
}
