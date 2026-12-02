// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using AutoSettingsPage.Models;
using Pixeval.AppManagement.Settings;

namespace Pixeval.Models.Settings.Entries;

public sealed class EHentaiTagTranslationSettingsEntry(SearchSettingsGroup settings)
    : SingleValueSettingsEntry<SearchSettingsGroup, bool>(settings, t => t.EnableEHentaiTagTranslation);
