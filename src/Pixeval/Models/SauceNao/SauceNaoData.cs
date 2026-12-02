using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Emaki;
using Misaki;
using Pixeval.Views.Viewers;

namespace Pixeval.Models.SauceNao;

public record SauceNaoData
{
    [JsonPropertyName("ext_urls")]
    public IReadOnlyList<string>? ExternalUrls { get; set; }

    [JsonPropertyName("pixiv_id")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? PixivId { get; set; }

    [JsonPropertyName("danbooru_id")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? DanbooruId { get; set; }

    [JsonPropertyName("yandere_id")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? YandereId { get; set; }

    [JsonPropertyName("gelbooru_id")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? GelbooruId { get; set; }

    [JsonPropertyName("sankaku_id")]
    // 仅作兜底
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? SankakuId { get; set; }

    public IIdentityInfo? ToIdentityInfo()
    {
        if (PixivId is { } pId)
            return new SimpleIdentityInfo(pId.ToString(), IPlatformInfo.Pixiv);
        if (DanbooruId is { } dId)
            return new SimpleIdentityInfo(dId.ToString(), IPlatformInfo.Danbooru);
        if (YandereId is { } yId)
            return new SimpleIdentityInfo(yId.ToString(), IPlatformInfo.Yandere);
        if (GelbooruId is { } gId)
            return new SimpleIdentityInfo(gId.ToString(), IPlatformInfo.Gelbooru);
        if (SankakuId is { } sId)
            return new SimpleIdentityInfo(sId.ToString(), IPlatformInfo.Sankaku);
        foreach (var url in ExternalUrls ?? [])
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && GalleryId.TryParse(uri.AbsoluteUri, out var gallery))
                return new SimpleIdentityInfo(gallery.WebsiteUri.AbsoluteUri, IPlatformInfo.EHentai);
        }
        return null;
    }
}
