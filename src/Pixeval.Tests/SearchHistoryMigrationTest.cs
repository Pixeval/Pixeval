using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;
using Pixeval.Models.Database.Managers;
using SQLite;

namespace Pixeval.Tests;

[TestClass]
public sealed class SearchHistoryMigrationTest
{
    [TestMethod]
    public void UpgradePreservesPixivHistoryAndAllowsTheSameQueryOnEHentai()
    {
        using var db = new SQLiteConnection(":memory:");
        _ = db.Execute(
            """
            CREATE TABLE SearchHistoryEntry (
                HistoryEntryId integer PRIMARY KEY AUTOINCREMENT,
                Value varchar,
                TranslatedName varchar,
                Time bigint
            )
            """);
        _ = db.Execute("CREATE UNIQUE INDEX SearchHistoryEntry_Value ON SearchHistoryEntry(Value)");
        var time = new DateTime(2026, 11, 30, 12, 34, 56, DateTimeKind.Utc);
        _ = db.Execute(
            "INSERT INTO SearchHistoryEntry (HistoryEntryId, Value, TranslatedName, Time) VALUES (?, ?, ?, ?)",
            42, "cat", "猫", time);

        var manager = new SearchHistoryPersistentManager(db);
        manager.AddOrUpdate(new()
        {
            Platform = IPlatformInfo.EHentai,
            Value = "cat",
            TranslatedName = "old"
        });

        var reopened = new SearchHistoryPersistentManager(db);
        var ehEntry = reopened.Upsert(new()
        {
            Platform = IPlatformInfo.EHentai,
            Value = "cat",
            TranslatedName = "new"
        });

        Assert.AreEqual(2, reopened.Count);
        _ = Assert.ThrowsExactly<SQLiteException>(() => reopened.Insert(new()
        {
            Platform = IPlatformInfo.EHentai,
            Value = "cat"
        }));
        Assert.AreEqual(ehEntry.HistoryEntryId, reopened.GetByValue("cat", IPlatformInfo.EHentai)?.HistoryEntryId);
        Assert.AreEqual("new", reopened.GetByValue("cat", IPlatformInfo.EHentai)?.TranslatedName);
        Assert.IsTrue(reopened.TryDeleteByValue("cat", IPlatformInfo.EHentai));
        Assert.IsFalse(reopened.TryDeleteByValue("cat", IPlatformInfo.EHentai));
        var pixivEntry = reopened.GetByValue("cat");
        Assert.IsNotNull(pixivEntry);
        Assert.AreEqual(IPlatformInfo.Pixiv, pixivEntry.Platform);
        Assert.AreEqual(42, pixivEntry.HistoryEntryId);
        Assert.AreEqual(time, pixivEntry.Time);
        Assert.AreEqual("猫", pixivEntry.TranslatedName);
    }
}
