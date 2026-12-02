using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;
using Pixeval.Models.SauceNao;

namespace Pixeval.Tests;

[TestClass]
public sealed class SauceNaoGalleryTest
{
    [TestMethod]
    public void ReadsGalleryLinkFromExternalUrlsAndPreservesItsSite()
    {
        var data = JsonSerializer.Deserialize(
            """
            {
                "ext_urls": [
                    "https://example.org/g/123/0123456789/",
                    "https://exhentai.org/g/123/0123456789/?p=2"
                ]
            }
            """,
            SauceNaoResponseSerializerContext.Default.SauceNaoData)!;
        var entry = data.ToIdentityInfo();
        Assert.IsNotNull(entry);
        Assert.AreEqual(IPlatformInfo.EHentai, entry.Platform);
        Assert.AreEqual("https://exhentai.org/g/123/0123456789/", entry.Id);
    }

    [TestMethod]
    public void KeepsExistingSiteIdentityWhenAnotherGalleryIsLinked()
    {
        var data = new SauceNaoData
        {
            DanbooruId = 123,
            ExternalUrls = ["https://e-hentai.org/g/123/0123456789/"]
        };
        Assert.AreEqual(IPlatformInfo.Danbooru, data.ToIdentityInfo()?.Platform);
    }
}
