// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using AutoSettingsPage.Models;
using Avalonia.Controls;
using FluentIcons.Avalonia;
using FluentIcons.Common;
using Pixeval.Models.Settings;

namespace Pixeval.Views.Settings;

public partial class SettingsSubView : ContentPage
{
    public SettingsSubView() => InitializeComponent();

    public SettingsSubView(ISettingsGroup group) : this()
    {
        var icon = group is ICustomIconSettingsGroup customGroup ? customGroup.Icon : new SymbolIcon
        {
            Symbol = group.Icon,
            FontSize = 16,
            IconVariant = IconVariant.Color
        };
        icon.Width = 16;
        icon.Height = 16;
        Icon = icon;
        Header = group.Header;
        ItemsControl.ItemsSource = group;
    }
}
