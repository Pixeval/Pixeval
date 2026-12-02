// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using Misaki;
using SQLite;

namespace Pixeval.Models.Database.Managers;

public class SearchHistoryPersistentManager(SQLiteConnection db)
    : SimplePersistentManager<SearchHistoryEntry>(db, InitializeTable)
{
    public SearchHistoryEntry? GetByValue(string value, string platform = IPlatformInfo.Pixiv) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : AccessDatabase(connection => connection.Table<SearchHistoryEntry>()
                .FirstOrDefault(entry => entry.Platform == platform && entry.Value == value));

    public bool TryDeleteByValue(string value, string platform = IPlatformInfo.Pixiv) =>
        !string.IsNullOrWhiteSpace(value)
        && AccessDatabase(connection => connection.Table<SearchHistoryEntry>()
            .Delete(entry => entry.Platform == platform && entry.Value == value) is not 0);

    public override void AddOrUpdate(SearchHistoryEntry entry) =>
        AccessDatabase(connection => AddOrUpdateCore(connection, entry));

    public override SearchHistoryEntry Upsert(SearchHistoryEntry entry)
    {
        AccessDatabase(connection => AddOrUpdateCore(connection, entry));
        return entry;
    }

    private static void AddOrUpdateCore(SQLiteConnection connection, SearchHistoryEntry entry) =>
        connection.RunInTransaction(() =>
        {
            _ = connection.Table<SearchHistoryEntry>()
                .Delete(item => item.Platform == entry.Platform && item.Value == entry.Value);
            _ = connection.Insert(entry, typeof(SearchHistoryEntry));
        });

    private static void InitializeTable(SQLiteConnection connection) =>
        connection.RunInTransaction(() =>
        {
            // Before multi-platform search, all saved queries belonged to Pixiv.
            var columns = connection.GetTableInfo(nameof(SearchHistoryEntry));
            if (columns.Count > 0 && !columns.Exists(static column => column.Name is nameof(SearchHistoryEntry.Platform)))
            {
                _ = connection.Execute(
                    $"""
                    ALTER TABLE SearchHistoryEntry ADD COLUMN Platform varchar NOT NULL DEFAULT '{IPlatformInfo.Pixiv}'
                    """);
                _ = connection.Execute("DROP INDEX IF EXISTS SearchHistoryEntry_Value");
            }

            _ = connection.CreateTable<SearchHistoryEntry>();
        });
}
