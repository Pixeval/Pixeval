// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using AutoSettingsPage.Avalonia;
using AutoSettingsPage.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using FluentIcons.Avalonia;
using FluentIcons.Common;
using Mako.Model;
using Misaki;
using Pixeval.Controls;
using Pixeval.Utilities;

namespace Pixeval.Views.Converters;

public static partial class PixevalConverters
{
    public static readonly NumberEllipsisConverter NumberEllipsis = NumberEllipsisConverter.Instance;

    public static readonly DateTimeShortDateConverter DateTimeShortDate = DateTimeShortDateConverter.Instance;

    public static readonly FuncValueConverter<object, object> DebugHelper = new(i =>
    {
        Debugger.Break();
        return i!;
    });

    public static readonly FuncValueConverter<int, int> PlusOne = new(i => i + 1);

    public static readonly FuncValueConverter<int, string> IntToString = new(value => value.ToString());

    public static readonly FuncValueConverter<string?, double> CommandBarButtonWidth = new(static label =>
        string.IsNullOrWhiteSpace(label) ? 42 : double.NaN);

    public static readonly FuncValueConverter<Rect, Geometry> TopLeftCornerClip = new(static bounds =>
    {
        var radius = double.Min(8, double.Min(bounds.Width, bounds.Height));
        // ClipToBounds trims the other rounded corners off the extended rectangle.
        return new RectangleGeometry(new Rect(0, 0, bounds.Width + radius, bounds.Height + radius), radius, radius);
    });

    public static readonly FuncValueConverter<bool, IconVariant> BoolToIconVariant = new(value => value ? IconVariant.Color : IconVariant.Regular);

    public static readonly FuncValueConverter<HeartButtonState, IconVariant> StateToIconVariant = new(value => value switch
    {
        _ when (value & HeartButtonState.Pending) is not 0 => IconVariant.Filled,
        HeartButtonState.Checked => IconVariant.Color,
        _ => IconVariant.Regular
    });

    public static readonly FuncValueConverter<double, AspectRatio> ToAspectRatio = new(value => value);

    public static readonly EitherConverter EitherConverter = EitherConverter.Instance;

    public static readonly FuncMultiValueConverter<object, string?> SearchTagName = new(
        (IReadOnlyList<object?> values) => values is [string query, Func<string, string> resolve] ? resolve(query) : null);

    public static readonly FuncValueConverter<ISettingsEntry, Control?> SettingsEntryConverter = new(value => value is null ? null : SettingsEntryHelper.GetControl(value));

    public static readonly FuncValueConverter<SafeRating, BadgeMode> SafeBadgeModeConverter = new(value =>
        value switch
        {
            { IsR18G: true } => BadgeMode.R18G,
            { IsR18: true } => BadgeMode.R18,
            _ => BadgeMode.None
        });

    public static readonly FuncValueConverter<XRestrict, BadgeMode> RestrictBadgeModeConverter = new(value =>
        value switch
        {
            XRestrict.R18G => BadgeMode.R18G,
            XRestrict.R18 => BadgeMode.R18,
            _ => BadgeMode.None
        });

    public static readonly StringFormatConverter StringFormatConverter = StringFormatConverter.Instance;

    public static readonly FuncValueConverter<IReadOnlyCollection<FileSource>, string?> ImagePickClosestConverter =
        new(value => value?.PickClosest(50, 50)?.Uri.OriginalString);

    public static readonly FuncValueConverter<string?, string?> HtmlToPlainText = new(value =>
        value is null
            ? null
            : WebUtility.HtmlDecode(HtmlTagRegex.Replace(LineBreakRegex.Replace(value, "\n"), "")));

    public static readonly FuncValueConverter<Symbol, SymbolIcon> SymbolIconConverter =
        new(value => new SymbolIcon { Symbol = value });

    public static readonly FuncValueConverter<Symbol, SymbolIcon> ColorSymbolIconConverter =
        new(value => new SymbolIcon
        {
            Symbol = value,
            IconVariant = IconVariant.Color
        });

    public static readonly FuncValueConverter<string, FontFamily?> FontFamilyConverter = new(static font => FontFamilyHelper.Create(font));

    public static readonly FuncValueConverter<uint, IBrush?> OptionalColorToBrush = new(static value =>
    {
        var color = Color.FromUInt32(value);
        return color.A is 0 ? null : new SolidColorBrush(color);
    });

    [GeneratedRegex("<br\\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakRegex { get; }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex HtmlTagRegex { get; }
}
