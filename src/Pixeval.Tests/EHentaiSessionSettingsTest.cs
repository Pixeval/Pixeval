using System;
using System.Net;
using Emaki;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.AppManagement;
using Pixeval.Models.Galleries;
using Pixeval.Models.Settings.Entries;
using SharpYaml;

namespace Pixeval.Tests;

[TestClass]
public sealed class EHentaiSessionSettingsTest
{
    [TestMethod]
    [DataRow("ipb_member_id=1", "ipb_member_id=1")]
    [DataRow("ipb_pass_hash=fixture=one", "ipb_pass_hash=fixture=one")]
    [DataRow("igneous=sample", "igneous=sample")]
    [DataRow("uconfig=fixture; cf_clearance=sample", null)]
    public void PasteKeepsOnlyLoginFields(string pasted, string? expected)
    {
        Assert.AreEqual(expected, EHentaiSessionFields.Parse(pasted).ToHeader());
    }

    [TestMethod]
    public void EditingOneFieldPreservesTheOtherLoginFields()
    {
        var fields = EHentaiSessionFields.Parse("Cookie: ipb_pass_hash=fixture=one;\r\ncf_clearance=first\r\nigneous=sample");
        Assert.IsNull(fields.MemberId);
        Assert.AreEqual("fixture=one", fields.PassHash);
        Assert.AreEqual("sample", fields.Igneous);
        fields.MemberId = "2";
        fields.Igneous = null;
        Assert.AreEqual("ipb_member_id=2; ipb_pass_hash=fixture=one", fields.ToHeader());
        Assert.ThrowsExactly<FormatException>(() => EHentaiSessionFields.Parse("valid=x\r\ninvalid field"));
        Assert.ThrowsExactly<FormatException>(() => new EHentaiSessionFields { PassHash = "broken;cookie=field" }.ToHeader());
    }

    [TestMethod]
    [DataRow("ipb_member_id=1; uconfig=test; cf_clearance=old; igneous=sample", "ipb_member_id=1; igneous=sample")]
    [DataRow("uconfig=test; cf_clearance=old", null)]
    [DataRow("malformed", null)]
    public void OlderLoginFilesKeepOnlySupportedCookiesAndTheActivePixivAccount(string previous, string? expected)
    {
        var yaml = $"""
            CurrentKey: 7
            EHentaiSessionCookies: {previous}
            EHentaiCookieSite: ExHentai
            """;
        var context = YamlSerializer.Deserialize(yaml, SettingsSerializerContext.Default.LoginContext);
        Assert.IsNotNull(context);
        Assert.AreEqual(7, context.CurrentKey);
        Assert.AreEqual(expected, context.EHentaiSessionCookies);

        var saved = YamlSerializer.Serialize(context, SettingsSerializerContext.Default.LoginContext);
        Assert.DoesNotContain("EHentaiCookieSite", saved);
        Assert.DoesNotContain("cf_clearance", saved);
        Assert.DoesNotContain("uconfig", saved);
    }

    [TestMethod]
    public void SavedSessionIsFilteredOnDiskAndInTheClientIncludingAfterRollback()
    {
        const string imported = "ipb_member_id=1; ipb_pass_hash=fixture-one; igneous=sample; cf_clearance=site-one";
        const string expected = "ipb_member_id=1; ipb_pass_hash=fixture-one; igneous=sample";
        var jar = new CookieContainer();
        using var client = new EHentaiClient(jar);
        var context = new LoginContext { CurrentKey = 7 };
        var gallery = new Uri("https://e-hentai.org/");
        var ex = new Uri("https://exhentai.org/");
        Assert.IsTrue(EHentaiSessionSettingsEntry.Save(client, context, imported, saved =>
        {
            var yaml = YamlSerializer.Serialize(saved, SettingsSerializerContext.Default.LoginContext);
            var restored = YamlSerializer.Deserialize(yaml, SettingsSerializerContext.Default.LoginContext);
            return restored?.EHentaiSessionCookies == expected && restored.CurrentKey == 7;
        }));
        Assert.DoesNotContain("fixture-one", context.ToString());
        Assert.IsNull(jar.GetCookies(gallery)["cf_clearance"]);
        Assert.IsNull(jar.GetCookies(ex)["cf_clearance"]);

        client.Configuration.Site = GallerySite.ExHentai;
        Assert.IsFalse(EHentaiSessionSettingsEntry.Save(client, context, "ipb_member_id=2; uconfig=changed", _ => false));
        Assert.ThrowsExactly<FormatException>(() => EHentaiSessionSettingsEntry.Save(client, context, "invalid", _ => true));
        Assert.AreEqual(expected, context.EHentaiSessionCookies);
        Assert.AreEqual("1", jar.GetCookies(gallery)["ipb_member_id"]?.Value);
        Assert.AreEqual("sample", jar.GetCookies(ex)["igneous"]?.Value);
        Assert.IsNull(jar.GetCookies(ex)["uconfig"]);
        Assert.IsNull(jar.GetCookies(ex)["cf_clearance"]);

        Assert.IsTrue(EHentaiSessionSettingsEntry.Save(client, context, null, saved => saved.EHentaiSessionCookies is null));
        Assert.IsNull(context.EHentaiSessionCookies);
        Assert.IsEmpty(jar.GetCookieHeader(gallery));
        Assert.IsEmpty(jar.GetCookieHeader(ex));
        Assert.AreEqual(7, context.CurrentKey);
    }
}
