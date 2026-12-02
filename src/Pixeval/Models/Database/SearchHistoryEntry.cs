// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using Misaki;
using SQLite;

namespace Pixeval.Models.Database;

public class SearchHistoryEntry : HistoryEntry
{
    private const string PlatformValueIndex = "SearchHistoryEntry_Platform_Value";

    [NotNull]
    [Indexed(PlatformValueIndex, 0, Unique = true)]
    public string Platform { get; init; } = IPlatformInfo.Pixiv;

    /// <summary>
    /// Search value
    /// </summary>
    [Indexed(PlatformValueIndex, 1, Unique = true)]
    public string Value { get; init; } = "";

    public string? TranslatedName { get; init; }

    public DateTime Time { get; init; }

    internal (string Platform, string Value) Key => (Platform, Value);
}
