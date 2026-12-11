using System.Linq;
using Emaki;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.Models.Galleries;

namespace Pixeval.Tests;

[TestClass]
public sealed class GalleryTagInputTests
{
    [TestMethod]
    [DataRow("日语", "", null, "日语")]
    [DataRow("artbook language:日", "artbook ", "language", "日")]
    [DataRow("group:\"studio name$\"  -language:jap", "group:\"studio name$\"  -", "language", "jap")]
    [DataRow("~artist:\"first last", "~", "artist", "first last")]
    [DataRow("color  -Lang:\"first last\"", "color  -", "language", "first last")]
    [DataRow("name ~char:mi", "name ~", "character", "mi")]
    [DataRow("circle:stu", "", "group", "stu")]
    [DataRow("art \"part: one\"", "art ", null, "part: one")]
    public void CompletionPreservesPreviousTermsAndModifiers(
        string query,
        string prefix,
        string? ns,
        string keyword)
    {
        var input = GalleryTagInput.ParseTerms(query).Single();
        Assert.AreEqual(prefix, input.Prefix);
        Assert.AreEqual(ns, input.Namespace);
        Assert.AreEqual(keyword, input.Keyword);

        var tag = new GallerySearchTag("language", "japanese");
        Assert.AreEqual(prefix + "l:\"japanese$\" ", input.Complete(tag));
    }

    [TestMethod]
    public void SuggestionWithoutNamespaceSearchesAcrossTags()
    {
        var input = GalleryTagInput.ParseTerms("prefix exam")[^1];
        Assert.AreEqual("prefix tag:\"example$\" ", input.Complete(new GallerySearchTag("", "example")));
    }

    [TestMethod]
    [DataRow("female", "f")]
    [DataRow("f", "f")]
    [DataRow("cosplayer", "cos")]
    [DataRow("location", "loc")]
    [DataRow("mixed", "x")]
    [DataRow("series", "p")]
    [DataRow("temp", "temp")]
    public void GeneratedSearchUsesTheShortestNamespaceAndAnExactTag(string category, string expected)
    {
        Assert.AreEqual($"{expected}:\"two words$\"", GalleryTagInput.ToSearchTerm(new(category, "two words")));
    }

    [TestMethod]
    [DataRow("language:\"japanese$\"")]
    [DataRow("language:\"japanese$\" ")]
    [DataRow("l:japanese$")]
    [DataRow("   ")]
    [DataRow("")]
    [DataRow("one two ")]
    [DataRow("l:")]
    [DataRow("-")]
    public void CompletedTermsDoNotGenerateAnotherSuggestion(string query)
    {
        Assert.IsEmpty(GalleryTagInput.ParseTerms(query));
    }

    [TestMethod]
    [DataRow("artist:\"first last$\" ")]
    [DataRow("\"previous phrase\" ")]
    [DataRow("")]
    public void PlainWordsFormSuccessivelyShorterSuffixesAfterTheLastExplicitTerm(string prefix)
    {
        var inputs = GalleryTagInput.ParseTerms(prefix + "big  red hat");

        Assert.AreSequenceEqual(["big red hat", "red hat", "hat"], inputs.Select(input => input.Keyword));
        Assert.AreSequenceEqual([prefix, prefix + "big  ", prefix + "big  red "], inputs.Select(input => input.Prefix));
    }

    [TestMethod]
    public void LongQueriesStillCompleteTheTrailingPhrase()
    {
        var prefix = new string('a', 200) + " ";
        var inputs = GalleryTagInput.ParseTerms(prefix + "big hat");

        Assert.AreSequenceEqual(["big hat", "hat"], inputs.Select(input => input.Keyword));
        Assert.AreEqual(prefix, inputs[0].Prefix);
    }

    [TestMethod]
    public void UnquotedMultiwordTagKeepsItsNamespaceAndOperator()
    {
        var inputs = GalleryTagInput.ParseTerms("artbook -a:van go");
        Assert.AreSequenceEqual(["van go", "go"], inputs.Select(input => input.Keyword));
        Assert.AreEqual("artist", inputs[0].Namespace);
        Assert.AreEqual("artbook -a:\"van gogh$\" ", inputs[0].Complete(new("artist", "van gogh")));
    }
}
