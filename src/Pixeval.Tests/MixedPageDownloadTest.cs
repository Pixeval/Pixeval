using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using Mako.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;
using Pixeval.AppManagement;
using Pixeval.AppManagement.Settings;
using Pixeval.Download;
using Pixeval.Extensions.Common;
using Pixeval.Extensions.Common.FormatProviders;
using Pixeval.Models.Database;
using Pixeval.Models.Database.Managers;
using Pixeval.Models.Download;
using Pixeval.Models.Download.Tasks;
using Pixeval.Models.Extensions;
using Pixeval.Utilities;
using SkiaSharp;
using SQLite;

namespace Pixeval.Tests;

[TestClass]
[DoNotParallelize]
public sealed class MixedPageDownloadTest
{
    private static HeadlessUnitTestSession _session = null!;

    [ClassInitialize]
    public static void InitializeSession(TestContext context) =>
        _session = HeadlessUnitTestSession.StartNew(typeof(ImageViewerRenderingTest.ViewerTestApplication));

    [ClassCleanup]
    public static async Task DisposeSession() => await _session.DisposeAsync();

    [TestMethod]
    public async Task WholeGalleryResolvesEachPageOnStartAndWritesItsOriginalFiles()
    {
        await WithFixtureAsync(async (gallery, service, directory) =>
        {
            var path = Path.Combine(directory, "p@{is_pic_set?@{pic_set_index}:}.@{ext}");
            using var group = new IllustrationDownloadTaskFactory().Create(gallery, path);
            await group.InitializeTaskGroupAsync();
            Assert.IsEmpty(service.Requests);
            using var unexpectedClient = new HttpClient(new RejectRequests());
            var index = 0;
            foreach (var task in group)
            {
                await task.StartAsync(unexpectedClient);
                Assert.AreEqual(DownloadState.Completed, task.CurrentState, task.ErrorMessage);
                Assert.AreSequenceEqual(Enumerable.Range(0, ++index), service.Requests);
                Assert.AreEqual(index, group.CompletedCount);
                Assert.AreEqual(group.Count - index, group.ActiveCount);
                Assert.AreEqual(0, group.ErrorCount);
                Assert.AreEqual(index * 100d / group.Count, group.ProgressPercentage, 0.001);
                if (index is 1)
                    Assert.AreEqual(".jpg\n\n\n", group.DatabaseEntry.PageExtensions);
            }
            Assert.AreEqual(4, index);
            Assert.AreEqual(".jpg\n.gif\n.zip\nframes:.jpg|.webp", group.DatabaseEntry.PageExtensions);
            using var restored = new ArtworkDownloadTaskGroup(group.DatabaseEntry);
            Assert.AreSequenceEqual(group.Select(task => task.Destination), restored.Destinations);
            await AssertFixtureFileAsync(directory, "p0.jpg", "progressive.jpg");
            await AssertFixtureFileAsync(directory, "p1.gif", "frames.gif");
            await AssertFixtureFileAsync(directory, Path.Combine("p3", "0.jpg"), "progressive.jpg");
            await AssertFixtureFileAsync(directory, Path.Combine("p3", "1.webp"), "frames.webp");
            using var archive = ZipFile.OpenRead(Path.Combine(directory, "p2.zip"));
            CollectionAssert.AreEqual(new[] { "0.jpg", "1.jpg" }, archive.Entries.Select(item => item.FullName).ToArray());
            using var frame = archive.Entries[0].Open();
            using var decoded = new MemoryStream();
            await frame.CopyToAsync(decoded);
            Assert.AreSequenceEqual(GalleryFiles.FixtureBytes("progressive.jpg"), decoded.ToArray());
            Assert.AreEqual("40,90", await File.ReadAllTextAsync(Path.Combine(directory, "p3", "intervals in milliseconds.csv")));
        });
    }

    private static async Task AssertFixtureFileAsync(string directory, string output, string fixture)
    {
        var actual = await File.ReadAllBytesAsync(Path.Combine(directory, output));
        Assert.AreSequenceEqual(GalleryFiles.FixtureBytes(fixture), actual, output);
    }

    [TestMethod]
    [DataRow("still.gif", false)]
    [DataRow("gif.jpg", true)]
    [DataRow("webp.jpg", true)]
    public async Task SingleFileSelectsFormatterByFrameContent(string fileName, bool animated)
    {
        await WithFixtureAsync(async (gallery, service, directory) =>
        {
            service.SingleFileName = fileName;
            var formats = App.AppViewModel.AppSettings.DownloadSettings.DownloadFormats;
            formats.IllustrationDownloadFormat = IllustrationDownloadFormatToken.Extension(service.Formatter);
            formats.UgoiraDownloadFormat = UgoiraDownloadFormatToken.Extension(service.AnimationFormatter);
            var path = Path.Combine(directory, "page.@{ext}");
            using var group = new IllustrationDownloadTaskFactory().Create(gallery, path, 0);
            await group.InitializeTaskGroupAsync();
            using var unexpectedClient = new HttpClient(new RejectRequests());
            var task = group.Single();
            await task.StartAsync(unexpectedClient);

            Assert.AreEqual(DownloadState.Completed, task.CurrentState, task.ErrorMessage);
            Assert.AreEqual(animated ? 0 : 1, service.Formatter.Calls);
            Assert.AreEqual(animated ? 1 : 0, service.AnimationFormatter.Calls);
            if (animated)
            {
                var frames = await File.ReadAllLinesAsync(Path.Combine(directory, "page.animation"));
                Assert.AreSequenceEqual(new[] { $"100 {SKColors.Red}", $"100 {SKColors.Green}", $"100 {SKColors.Blue}" }, frames);
            }
            else
                await AssertFixtureFileAsync(directory, "page.copy", "progressive.jpg");
        });
    }

    [TestMethod]
    public async Task SelectedPageRestoresAndResolvesOnlyWhenStarted()
    {
        await WithFixtureAsync(async (gallery, service, directory) =>
        {
            var path = Path.Combine(directory, "p@{is_pic_set?@{pic_set_index}:}.@{ext}");
            var factory = new IllustrationDownloadTaskFactory();
            using var group = factory.Create(gallery, path, 1);
            var entry = Assert.IsInstanceOfType<DownloadHistoryEntry>(group.DatabaseEntry);
            var manager = App.AppViewModel.AppServiceProvider.GetRequiredService<DownloadHistoryPersistentManager>();
            manager.AddOrReplace(entry);
            using var restored = await manager.StreamTaskGroupsAsync().SingleAsync();
            await restored.InitializeTaskGroupAsync();
            Assert.AreEqual(1, restored.DatabaseEntry.PageIndex);
            Assert.IsEmpty(service.Requests);
            var task = restored.Single();
            using var unexpectedClient = new HttpClient(new RejectRequests());
            await task.StartAsync(unexpectedClient);
            Assert.AreEqual(DownloadState.Completed, task.CurrentState, task.ErrorMessage);
            Assert.AreSequenceEqual(new[] { 1 }, service.Requests);
            Assert.AreEqual(".gif", restored.DatabaseEntry.PageExtensions);
            await AssertFixtureFileAsync(directory, "p1.gif", "frames.gif");
        });
    }

    [TestMethod]
    [DataRow("resolve")]
    [DataRow("download")]
    [DataRow("convert")]
    [DataRow("cancel")]
    public async Task FailedOverwritePreservesExistingFileAndRetryResolvesFreshSource(string failure)
    {
        await WithFixtureAsync(async (gallery, service, directory) =>
        {
            var settings = App.AppViewModel.AppSettings.DownloadSettings;
            settings.OverwriteDownloadedFile = true;
            if (failure is "convert")
                settings.DownloadFormats.IllustrationDownloadFormat = IllustrationDownloadFormatToken.Extension(service.Formatter);
            var destination = Path.Combine(directory, failure is "convert" ? "p0.copy" : "p0.jpg");
            var previous = GalleryFiles.FixtureBytes("frames.webp");
            await File.WriteAllBytesAsync(destination, previous);
            service.Failure = failure;
            var path = Path.Combine(directory, "p@{is_pic_set?@{pic_set_index}:}.@{ext}");
            using var group = new IllustrationDownloadTaskFactory().Create(gallery, path, 0);
            await group.InitializeTaskGroupAsync();
            using var unexpectedClient = new HttpClient(new RejectRequests());
            var task = group.Single();
            var downloading = task.StartAsync(unexpectedClient);
            if (failure is "cancel")
            {
                await service.Files.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
                task.Cancel();
            }
            await downloading;
            Assert.AreEqual(failure is "cancel" ? DownloadState.Cancelled : DownloadState.Error, task.CurrentState, task.ErrorMessage);
            Assert.AreEqual(task.CurrentState, group.CurrentState);
            Assert.AreEqual(failure is "cancel" ? 0 : 1, group.ErrorCount);
            Assert.AreSequenceEqual(previous, await File.ReadAllBytesAsync(destination));
            if (failure is "convert")
                Assert.AreEqual(1, service.Formatter.Calls);
            task.Reset();
            Assert.AreEqual(DownloadState.Queued, group.CurrentState);
            Assert.AreEqual(0, group.ErrorCount);
            Assert.AreEqual(0d, group.ProgressPercentage, 0.001);
            Assert.AreSequenceEqual(previous, await File.ReadAllBytesAsync(destination));
            service.Failure = null;
            await task.StartAsync(unexpectedClient);
            Assert.AreEqual(DownloadState.Completed, task.CurrentState, task.ErrorMessage);
            Assert.AreEqual(1, group.CompletedCount);
            Assert.AreEqual(100d, group.ProgressPercentage, 0.001);
            Assert.AreSequenceEqual(new[] { 0, 0 }, service.Requests);
            await AssertFixtureFileAsync(directory, Path.GetFileName(destination), "progressive.jpg");
            Assert.AreEqual("?token=2", service.Files.Downloads.Last().Query);
        });
    }

    private static async Task WithFixtureAsync(Func<Illustration, GalleryService, string, Task> run)
    {
        await _session.Dispatch<bool>(async () =>
        {
            var directory = Directory.CreateTempSubdirectory();
            try
            {
                using var db = new SQLiteConnection(":memory:");
                var files = new GalleryFiles();
                using var http = new HttpClient(files);
                var formatter = new CopyFormatter();
                var animationFormatter = new AnimationFormatter();
                var service = new GalleryService(http, files, formatter, animationFormatter);
                using var extensions = new ExtensionService(null!, [], new HashSet<string>(), false);
                var host = (ExtensionsHostModel) RuntimeHelpers.GetUninitializedObject(typeof(ExtensionsHostModel));
                const BindingFlags instanceFields = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(ExtensionsHostModel).GetField("<Values>k__BackingField", instanceFields)!.SetValue(host, new Dictionary<string, object?>());
                typeof(ExtensionsHostModel).GetField("<Extensions>k__BackingField", instanceFields)!.SetValue(host, new IExtension[] { formatter, animationFormatter });
                extensions.HostModels.Add(host);
                using var services = new ServiceCollection().AddSingleton(db).AddSingleton(extensions)
                    .AddSingleton(new FileLogger(directory.FullName))
                    .AddKeyedSingleton<IGetArtworkService>(service.Platform, service)
                    .AddKeyedSingleton<IDownloadHttpClientService>(service.Platform, service)
                    .AddSingleton<DownloadHistoryPersistentManager>().AddSingleton<SubscriptionDownloadHistoryPersistentManager>()
                    .AddSingleton<WorkSubscriptionPersistentManager>().AddSingleton<SearchHistoryPersistentManager>()
                    .AddSingleton<BrowseHistoryPersistentManager>().AddSingleton<WatchLaterPersistentManager>()
                    .AddSingleton<HistoryPersistHelper>().BuildServiceProvider();
                var appModel = (AppViewModel) RuntimeHelpers.GetUninitializedObject(typeof(AppViewModel));
                typeof(AppViewModel).GetProperty(nameof(AppViewModel.AppServiceProvider))!.SetValue(appModel, services);
                typeof(AppViewModel).GetField("<AppSettings>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(appModel, new AppSettings { ApplicationSettings = new() { UseFileCache = false } });
                var property = typeof(App).GetProperty(nameof(App.AppViewModel))!;
                var previous = property.GetValue(null);
                property.SetValue(null, appModel);
                try
                {
                    await appModel.HistoryPersistHelper.RestoreTask;
                    await run(Illustration.CreateDefault() with { Id = 1, PageCount = 4 }, service, directory.FullName);
                }
                finally
                {
                    property.SetValue(null, previous);
                    extensions.HostModels.Clear();
                }
            }
            finally
            {
                directory.Delete(true);
            }
            return true;
        }, CancellationToken.None);
    }

    private sealed class GalleryService(HttpClient client, GalleryFiles files, CopyFormatter formatter, AnimationFormatter animationFormatter)
        : IGetArtworkService, IDownloadHttpClientService
    {
        public string Platform => IPlatformInfo.Pixiv;
        public List<int> Requests { get; } = [];
        public GalleryFiles Files => files;
        public CopyFormatter Formatter => formatter;
        public AnimationFormatter AnimationFormatter => animationFormatter;
        public string? SingleFileName { get; set; }
        public string? Failure
        {
            get;
            set
            {
                field = value;
                files.Failure = value;
                formatter.ShouldFail = value is "convert";
            }
        }
        public HttpClient GetApiClient() => client;
        public HttpClient GetImageDownloadClient() => client;
        public Task<IArtworkInfo> GetArtworkAsync(string id, CancellationToken token = default) => throw new NotSupportedException();

        public ValueTask<ArtworkPage> GetPageAsync(IPagedArtwork artwork, int pageIndex, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            Requests.Add(pageIndex);
            if (Failure is "resolve")
                throw new InvalidDataException("The gallery index was unavailable.");
            var size = new ImageSize(2, 2);
            if (SingleFileName is { } fileName)
                return ValueTask.FromResult(new ArtworkPage(new FileSource(size, UriFor(fileName))));
            return ValueTask.FromResult(pageIndex switch
            {
                0 => new ArtworkPage(new FileSource(size, UriFor("preview.webp")), new FileSource(size, UriFor("fullimg.php"))),
                1 => new ArtworkPage(new FileSource(size, UriFor("animated.gif"))),
                2 => new ArtworkPage(new ZipFrameSource(size, UriFor("frames.zip"), [20, 30])),
                3 => new ArtworkPage(new FrameSequenceSource(size, [(UriFor("first.jpg"), 40), (UriFor("second.webp"), 90)])),
                _ => throw new ArgumentOutOfRangeException(nameof(pageIndex))
            });
        }

        private Uri UriFor(string file) => new($"https://mixed-page.test/{file}?token={Requests.Count}");
    }

    private sealed class GalleryFiles : HttpMessageHandler
    {
        public List<Uri> Downloads { get; } = [];
        public string? Failure { get; set; }
        public TaskCompletionSource DownloadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public static byte[] FixtureBytes(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ProgressiveImages", name));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            Downloads.Add(uri);
            if (Failure is "download")
                return new HttpResponseMessage(HttpStatusCode.Gone);
            if (Failure is "cancel")
            {
                DownloadStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            var bytes = uri.AbsolutePath switch
            {
                "/fullimg.php" or "/first.jpg" or "/still.gif" => FixtureBytes("progressive.jpg"),
                "/animated.gif" or "/gif.jpg" => FixtureBytes("frames.gif"),
                "/second.webp" or "/webp.jpg" => FixtureBytes("frames.webp"),
                "/frames.zip" => CreateArchive(),
                _ => throw new AssertFailedException($"Unexpected download: {uri}")
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        }

        private static byte[] CreateArchive()
        {
            using var memory = new MemoryStream();
            using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
                for (var i = 0; i < 2; ++i)
                {
                    using var entry = archive.CreateEntry($"{i}.jpg").Open();
                    entry.Write(FixtureBytes("progressive.jpg"));
                }
            return memory.ToArray();
        }
    }

    private sealed class CopyFormatter : IStaticImageFormatProviderExtension
    {
        public string GetFormatExtension() => ".copy";
        public string GetFormatDescription() => "Test copy";
        public bool ShouldFail { get; set; }
        public int Calls { get; private set; }

        public void FormatImage(ITaskCompletionSource task, IStream imageStream, string destinationPath)
        {
            ++Calls;
            if (ShouldFail)
            {
                File.WriteAllText(destinationPath, "partial output");
                throw new InvalidDataException("Formatter failed after writing a partial file.");
            }
            using var output = File.Create(destinationPath);
            imageStream.ToStream().CopyTo(output);
            task.SetCompleted();
        }

        public void OnExtensionLoaded() { }
        public void OnExtensionUnloaded() { }
    }

    private sealed class AnimationFormatter : IAnimatedImageFormatProviderExtension
    {
        public int Calls { get; private set; }

        public string GetFormatExtension() => ".animation";
        public string GetFormatDescription() => "Test animation";

        public void FormatImage(ITaskCompletionSource task, IStream[] images, int[] delays, string destinationPath, int repeatCount)
        {
            ++Calls;
            Assert.HasCount(images.Length, delays);
            var lines = new string[images.Length];
            for (var i = 0; i < images.Length; i++)
            {
                using var bitmap = SKBitmap.Decode(images[i].ToStream());
                lines[i] = $"{delays[i]} {bitmap.GetPixel(0, 0)}";
            }
            File.WriteAllLines(destinationPath, lines);
            task.SetCompleted();
        }

        public void OnExtensionLoaded() { }
        public void OnExtensionUnloaded() { }
    }

    private sealed class RejectRequests : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The download must use the gallery's platform client.");
    }
}
