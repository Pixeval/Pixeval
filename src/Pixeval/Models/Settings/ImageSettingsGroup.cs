// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using AutoSettingsPage.Models;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using FluentIcons.Common;

namespace Pixeval.Models.Settings;

public sealed class ImageSettingsGroup(string header, Func<Control> createIcon)
    : List<ISettingsEntry>, ICustomIconSettingsGroup
{
    /// <inheritdoc />
    public string Token => Header;

    /// <inheritdoc />
    public string Header { get; } = header;

    /// <inheritdoc />
    public string Description => "";

    /// <inheritdoc />
    public Uri? DescriptionUri => null;

    /// <inheritdoc />
    Symbol ISettingsEntry.Icon => Symbol.Globe;

    /// <inheritdoc />
    public Control Icon => createIcon();

    public static ImageSettingsGroup FromBitmap(string header, Uri source) => new(header, () =>
    {
        using var stream = AssetLoader.Open(source);
        return new Image { Source = new Bitmap(stream) };
    });

    public static ImageSettingsGroup FromPath(string header, string path) =>
        new(header, () => new PathIcon { Data = Geometry.Parse(path) });
}
