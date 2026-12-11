// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using AutoSettingsPage.Models;
using Avalonia.Controls;

namespace Pixeval.Models.Settings;

public interface ICustomIconSettingsGroup : ISettingsGroup
{
    /// <summary>
    /// Creates an icon for each view that presents the group.
    /// </summary>
    new Control Icon { get; }
}
