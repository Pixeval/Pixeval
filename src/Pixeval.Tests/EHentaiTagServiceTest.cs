using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Emaki;
using Emaki.TagTranslation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.AppManagement.Settings;
using Pixeval.Models.Galleries;
using Pixeval.Utilities;

namespace Pixeval.Tests;

[TestClass]
public sealed class EHentaiTagServiceTest
{
    private readonly DirectoryInfo _cache = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _cache.Delete(true);

    [TestMethod]
    public async Task AvailableDatabaseServesBothLanguagesAndPreservesCanonicalGalleryTags()
    {
        var source = new TagHandler(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(CreateRelease())
        });
        var site = new TagHandler(() => throw new AssertFailedException("Unexpected official tag suggestion request."));
        using var releaseHttp = new HttpClient(source);
        using var siteHttp = new HttpClient(site);
        using var client = new EHentaiClient(siteHttp, siteHttp);
        var settings = new SearchSettingsGroup();
        var service = CreateService(releaseHttp, client, settings);
        var gallery = new Gallery
        {
            Gid = 1,
            GalleryToken = "0123456789",
            Title = "Gallery",
            PageCount = 1,
            TagNames = ["language:japanese", "artist:unknown"]
        };

        var tags = (await service.GetTagsAsync(gallery)).SelectMany(group => group).ToArray();
        var known = tags.Single(tag => tag.Name is "japanese");
        Assert.AreEqual("日语", known.TranslatedName);
        var originalArtist = gallery.Tags.SelectMany(group => group).Single(tag => tag.Name is "unknown");
        Assert.AreSame(originalArtist, tags.Single(tag => tag.Name is "unknown"));

        var expected = new TranslatedTag("language", "japanese", "日语");
        Assert.AreEqual(expected, (await service.SuggestAsync("日语")).Single().Tag);
        Assert.AreEqual(expected, (await service.SuggestAsync("japan")).Single().Tag);
        Assert.AreEqual(expected, (await service.SuggestAsync("l:日")).Single().Tag);
        Assert.AreEqual(expected, (await service.SuggestAsync("tag:日")).Single().Tag);
        Assert.IsEmpty(await service.SuggestAsync("a:日"));
        Assert.IsEmpty(await service.SuggestAsync("j"));
        Assert.IsEmpty(await service.SuggestAsync("no match"));
        Assert.AreEqual(1, source.RequestCount);
        Assert.AreEqual(0, site.RequestCount);

        settings.EnableEHentaiTagTranslation = false;
        var disabledTags = await service.GetTagsAsync(gallery);
        Assert.AreSame(gallery.Tags, disabledTags);
    }

    [TestMethod]
    public async Task MultiwordMatchesKeepTheLongestReplacementAndLimitTheCombinedResults()
    {
        var tags = Enumerable.Range(1, 105).ToDictionary(index => $"studio star {index}", index => new { name = $"星{index}" });
        tags.Add("bright star", new { name = "亮星" });
        var data = JsonSerializer.Serialize(new[] { new { @namespace = "other", data = tags } });
        var source = new TagHandler(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(CreateRelease(data))
        });
        var site = new TagHandler(() => throw new AssertFailedException("Unexpected official tag suggestion request."));
        using var releaseHttp = new HttpClient(source);
        using var siteHttp = new HttpClient(site);
        using var client = new EHentaiClient(siteHttp, siteHttp);
        var settings = new SearchSettingsGroup { EnableEHentaiTagTranslation = true };
        var service = CreateService(releaseHttp, client, settings);

        var suggestions = await service.SuggestAsync("""language:"japanese$" bright star""");

        Assert.HasCount(100, suggestions);
        Assert.HasCount(100, suggestions.Select(candidate => candidate.Tag).Distinct().ToArray());
        var first = suggestions[0];
        Assert.AreEqual("bright star", first.Tag.Name);
        Assert.AreEqual("""language:"japanese$" """, first.Input.Prefix);
        Assert.AreEqual("""language:"japanese$" bright """, suggestions[1].Input.Prefix);
    }

    [TestMethod]
    [DataRow(false, "sample -a:sam", "artist:sam", "sample -", 0)]
    [DataRow(false, "sample names", "names", "sample ", 0)]
    [DataRow(true, "sample tag:sam", "sam", "sample ", 1)]
    public async Task UsesOfficialSuggestionsWhenDisabledOrFirstDownloadFails(
        bool enabled,
        string query,
        string expectedText,
        string expectedPrefix,
        int releaseRequests)
    {
        var source = new TagHandler(() => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var site = new TagHandler(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"tags":{"1":{"ns":"artist","tn":"sample"}}}""")
        });
        using var releaseHttp = new HttpClient(source);
        using var siteHttp = new HttpClient(site);
        using var client = new EHentaiClient(siteHttp, siteHttp);
        var settings = new SearchSettingsGroup { EnableEHentaiTagTranslation = enabled };
        var service = CreateService(releaseHttp, client, settings);

        var result = await service.SuggestAsync(query);

        var candidate = result.Single();
        Assert.AreEqual(new TranslatedTag("artist", "sample", "sample"), candidate.Tag);
        Assert.AreEqual(expectedPrefix, candidate.Input.Prefix);
        using var request = JsonDocument.Parse(site.RequestBody!);
        Assert.AreEqual("tagsuggest", request.RootElement.GetProperty("method").GetString());
        Assert.AreEqual(expectedText, request.RootElement.GetProperty("text").GetString());
        var gallery = new Gallery
        {
            Gid = 1,
            GalleryToken = "0123456789",
            Title = "Gallery",
            PageCount = 1,
            TagNames = ["artist:sample"]
        };
        Assert.AreSame(gallery.Tags, await service.GetTagsAsync(gallery));
        Assert.AreEqual(releaseRequests, source.RequestCount);
        Assert.AreEqual(1, site.RequestCount);
    }

    [TestMethod]
    public async Task ReplacingAQueryDoesNotRestartTheDictionaryDownload()
    {
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var downloads = 0;
        using var releaseHttp = new HttpClient(new PendingReleaseHandler(_ =>
        {
            Interlocked.Increment(ref downloads);
            return release.Task;
        }));
        using var siteHttp = new HttpClient(new TagHandler(() => throw new AssertFailedException("Expected a local match.")));
        using var client = new EHentaiClient(siteHttp, siteHttp);
        var service = CreateService(releaseHttp, client, new SearchSettingsGroup());
        var loading = service.PrepareDatabaseAsync();
        using var firstQuery = new CancellationTokenSource();
        var canceled = service.SuggestAsync("日", firstQuery.Token);
        await firstQuery.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => canceled);
        var next = service.SuggestAsync("日语");
        release.SetResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(CreateRelease()) });
        Assert.IsNotNull(await loading);
        Assert.AreEqual("japanese", (await next).Single().Tag.Name);
        Assert.AreEqual(1, downloads);
    }

    private sealed class PendingReleaseHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => send(request);
    }

    private EHentaiTagService CreateService(HttpClient releaseHttp, EHentaiClient client, SearchSettingsGroup settings)
    {
        var logger = new FileLogger(_cache.FullName);
        logger.Logging += (_, _) => true;
        return new EHentaiTagService(new TagDatabaseStore(releaseHttp, _cache.FullName), client, settings, logger);
    }

    internal static byte[] CreateRelease(string data = """[{"namespace":"language","data":{"japanese":{"name":"日语"}}}]""")
    {
        using var bytes = new MemoryStream();
        using (var gzip = new GZipStream(bytes, CompressionLevel.Fastest, true))
        {
            gzip.Write(Encoding.UTF8.GetBytes(
                $$"""
                {
                  "version":7,
                  "head":{"sha":"0123456789abcdef0123456789abcdef01234567"},
                  "data":{{data}}
                }
                """));
        }
        return bytes.ToArray();
    }

    private sealed class TagHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            RequestCount++;
            if (request.Content is { } content)
                RequestBody = await content.ReadAsStringAsync(token);
            return respond();
        }
    }
}
