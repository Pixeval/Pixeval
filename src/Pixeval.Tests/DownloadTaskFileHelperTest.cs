using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pixeval.Models.Download.Tasks;

namespace Pixeval.Tests;

[TestClass]
public sealed class DownloadTaskFileHelperTest
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();
    private string Destination => Path.Combine(_root.FullName, "animation");
    private string Staged => Path.Combine(_root.FullName, "staging", "frames");

    [TestInitialize]
    public void Initialize()
    {
        Directory.CreateDirectory(Destination);
        Directory.CreateDirectory(Staged);
    }

    [TestCleanup]
    public void Cleanup() => _root.Delete(true);

    [TestMethod]
    public void ExistingAnimationSkipsTheEntireStagedSequenceWhenOverwriteIsDisabled()
    {
        File.WriteAllText(Path.Combine(Destination, "0.jpg"), "original frame");
        File.WriteAllText(Path.Combine(Destination, ArtworkDownloadTaskGroup.IntervalsFile), "40");
        File.WriteAllText(Path.Combine(Staged, "0.jpg"), "replacement frame");
        File.WriteAllText(Path.Combine(Staged, "1.png"), "additional frame");
        File.WriteAllText(Path.Combine(Staged, ArtworkDownloadTaskGroup.IntervalsFile), "80,90");

        var (committed, extensions) = DownloadTaskFileHelper.CommitFrameDirectory(Staged, Destination, false, null);

        Assert.IsFalse(committed);
        Assert.AreEqual("frames:.jpg", extensions);
        Assert.AreEqual("original frame", File.ReadAllText(Path.Combine(Destination, "0.jpg")));
        Assert.AreEqual("40", File.ReadAllText(Path.Combine(Destination, ArtworkDownloadTaskGroup.IntervalsFile)));
        Assert.IsFalse(File.Exists(Path.Combine(Destination, "1.png")));
    }

    [TestMethod]
    public void OverwriteRemovesObsoleteFramesAndPreservesOtherUserFiles()
    {
        File.WriteAllText(Path.Combine(Destination, "0.jpg"), "obsolete first frame");
        File.WriteAllText(Path.Combine(Destination, "1.png"), "obsolete second frame");
        File.WriteAllText(Path.Combine(Destination, ArtworkDownloadTaskGroup.IntervalsFile), "40,60");
        File.WriteAllText(Path.Combine(Destination, "1.webp"), "user image");
        var notes = Directory.CreateDirectory(Path.Combine(Destination, "notes"));
        File.WriteAllText(Path.Combine(notes.FullName, "info.txt"), "user note");
        File.WriteAllText(Path.Combine(Staged, "0.webp"), "replacement first frame");
        File.WriteAllText(Path.Combine(Staged, ArtworkDownloadTaskGroup.IntervalsFile), "90");

        var (committed, extensions) = DownloadTaskFileHelper.CommitFrameDirectory(Staged, Destination, true, "frames:.jpg|.png");

        Assert.IsTrue(committed);
        Assert.AreEqual("frames:.webp", extensions);
        Assert.AreEqual("replacement first frame", File.ReadAllText(Path.Combine(Destination, "0.webp")));
        Assert.AreEqual("90", File.ReadAllText(Path.Combine(Destination, ArtworkDownloadTaskGroup.IntervalsFile)));
        Assert.IsFalse(File.Exists(Path.Combine(Destination, "0.jpg")));
        Assert.IsFalse(File.Exists(Path.Combine(Destination, "1.png")));
        Assert.AreEqual("user image", File.ReadAllText(Path.Combine(Destination, "1.webp")));
        Assert.AreEqual("user note", File.ReadAllText(Path.Combine(notes.FullName, "info.txt")));
    }
}
