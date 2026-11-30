// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pixeval.Utilities;

namespace Pixeval.Models.Download.Tasks;

internal static class DownloadTaskFileHelper
{
    private static readonly object _FrameCommitLock = new();

    public static bool ShouldSkipExistingFile(string destination, bool overwrite) =>
        !overwrite && File.Exists(destination);

    /// <returns>
    /// <see langword="true" /> if the temporary file became the destination.
    /// </returns>
    public static bool CommitDownloadedFile(string temporaryFile, string destination, bool overwrite)
    {
        if (overwrite)
        {
            FileHelper.Move(temporaryFile, destination, true);
            return true;
        }

        try
        {
            FileHelper.Move(temporaryFile, destination);
            return true;
        }
        catch (IOException) when (File.Exists(temporaryFile) && File.Exists(destination))
        {
            File.Delete(temporaryFile);
            return false;
        }
    }

    public static (bool Committed, string Extension) CommitFrameDirectory(
        string staged,
        string destination,
        bool overwrite,
        string? previousExtensions)
    {
        var frames = GetFrameNames(staged, null);
        var extension = FrameExtensions(frames);
        lock (_FrameCommitLock)
        {
            if (!Directory.Exists(destination))
            {
                Directory.Move(staged, destination);
                return (true, extension);
            }

            var previous = GetFrameNames(destination, previousExtensions, allowMissing: overwrite);
            if (!overwrite && previous.Length > 0)
                return (false, FrameExtensions(previous));

            var names = frames.Append(ArtworkDownloadTaskGroup.IntervalsFile).ToArray();
            var backups = Directory.CreateDirectory(Path.Combine(staged, "previous"));
            var modified = new List<(string File, string? Backup)>();
            try
            {
                // Back up obsolete frames too, so replacing a shorter animation removes its tail.
                foreach (var name in previous.Except(frames))
                {
                    var old = Path.Combine(destination, name);
                    var backup = Path.Combine(backups.FullName, name);
                    File.Move(old, backup);
                    modified.Add((old, backup));
                }

                foreach (var name in names)
                {
                    var file = Path.Combine(staged, name);
                    var target = Path.Combine(destination, name);
                    if (overwrite && File.Exists(target))
                    {
                        var backup = Path.Combine(backups.FullName, name);
                        File.Replace(file, target, backup);
                        modified.Add((target, backup));
                    }
                    else
                    {
                        File.Move(file, target);
                        modified.Add((target, null));
                    }
                }
                return (true, extension);
            }
            catch
            {
                foreach (var (file, backup) in modified.AsEnumerable().Reverse())
                    if (backup is null)
                        File.Delete(file);
                    else
                        File.Move(backup, file, true);
                throw;
            }
        }
    }

    private static string FrameExtensions(string[] frames) =>
        ArtworkDownloadTaskGroup.FramesPrefix + string.Join('|', frames.Select(Path.GetExtension));

    internal static string? GetExistingFrameExtensions(string directory, string? previousExtensions)
    {
        lock (_FrameCommitLock)
        {
            var frames = GetFrameNames(directory, previousExtensions);
            return frames.Length > 0 ? FrameExtensions(frames) : null;
        }
    }

    private static string[] GetFrameNames(string directory, string? previousExtensions, bool allowMissing = false)
    {
        var intervals = Path.Combine(directory, ArtworkDownloadTaskGroup.IntervalsFile);
        if (!File.Exists(intervals))
            return [];

        var delays = File.ReadAllText(intervals).Split(',');
        if (!delays.All(delay => int.TryParse(delay, out _)))
            throw new InvalidDataException($"Cannot read the existing animation intervals in {directory}.");

        var known = previousExtensions?.StartsWith(ArtworkDownloadTaskGroup.FramesPrefix, StringComparison.Ordinal) is true
            ? previousExtensions[ArtworkDownloadTaskGroup.FramesPrefix.Length..].Split('|')
            : [];
        var candidates = Directory.EnumerateFiles(directory)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => Path.GetExtension(name).ToLowerInvariant() is
                ".jpg" or ".jpeg" or ".png" or ".apng" or ".gif" or ".webp" or ".bmp" or ".ico" or ".wbmp"
                or ".pkm" or ".ktx" or ".astc" or ".dng" or ".heif" or ".avif" or ".jxl" or ".heic"
                or ".tif" or ".tiff" or ".svg" or ".mp4" or ".webm")
            .ToLookup(Path.GetFileNameWithoutExtension);
        var frames = new List<string>(delays.Length);
        for (var i = 0; i < delays.Length; ++i)
        {
            var matching = candidates[i.ToString()].ToArray();
            var saved = i < known.Length ? i + known[i] : null;
            if (saved is not null && matching.Contains(saved, StringComparer.Ordinal))
                frames.Add(saved);
            else if (matching.Length is 1)
                frames.Add(matching[0]);
            else if (matching.Length > 0 || !allowMissing)
                throw new InvalidDataException($"Cannot identify frame {i} in {directory}.");
        }
        return [.. frames];
    }
}
