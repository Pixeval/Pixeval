using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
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
        var settings = new SearchSettingsGroup { EnableEHentaiTagTranslation = true };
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
        Assert.AreEqual(expected, (await service.SuggestAsync("日语")).Single());
        Assert.AreEqual(expected, (await service.SuggestAsync("japan")).Single());
        Assert.IsEmpty(await service.SuggestAsync("no match"));
        Assert.AreEqual(1, source.RequestCount);
        Assert.AreEqual(0, site.RequestCount);

        settings.EnableEHentaiTagTranslation = false;
        var disabledTags = await service.GetTagsAsync(gallery);
        Assert.AreSame(gallery.Tags, disabledTags);
    }

    [TestMethod]
    [DataRow(false, 0)]
    [DataRow(true, 1)]
    public async Task UsesOfficialSuggestionsWhenDisabledOrFirstDownloadFails(bool enabled, int releaseRequests)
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

        var result = await service.SuggestAsync("sam");

        Assert.AreEqual(new TranslatedTag("artist", "sample", "sample"), result.Single());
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

    private EHentaiTagService CreateService(HttpClient releaseHttp, EHentaiClient client, SearchSettingsGroup settings)
    {
        var logger = new FileLogger(_cache.FullName);
        logger.Logging += (_, _) => true;
        return new EHentaiTagService(new TagDatabaseStore(releaseHttp, _cache.FullName), client, settings, logger);
    }

    private static byte[] CreateRelease()
    {
        using var bytes = new MemoryStream();
        using (var gzip = new GZipStream(bytes, CompressionLevel.Fastest, true))
        {
            gzip.Write(
                """
                {
                  "version":7,
                  "head":{"sha":"0123456789abcdef0123456789abcdef01234567"},
                  "data":[{"namespace":"language","data":{"japanese":{"name":"日语"}}}]
                }
                """u8);
        }
        return bytes.ToArray();
    }

    private sealed class TagHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            RequestCount++;
            return Task.FromResult(respond());
        }
    }
}
