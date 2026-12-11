// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using AutoSettingsPage.Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using CommunityToolkit.Avalonia.Controls;
using Pixeval.I18N;
using Pixeval.Models.Galleries;
using Pixeval.Models.Settings.Entries;
using Pixeval.Utilities;

namespace Pixeval.Views.Settings;

public partial class EHentaiSessionSettingsExpander : SettingsExpander, IEntryControl<EHentaiSessionSettingsEntry>
{
    public EHentaiSessionSettingsEntry Entry
    {
        set
        {
            DataContext = value;
            var context = App.AppViewModel.LoginContext;
            try
            {
                Fill(context.EHentaiSessionCookies is { Length: > 0 } saved ? EHentaiSessionFields.Parse(saved) : new());
            }
            catch (FormatException)
            {
                Fill(new());
            }
        }
    }

    public EHentaiSessionSettingsExpander() => InitializeComponent();

    private async void PasteButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.Clipboard is not { } clipboard)
            return;

        try
        {
            var fields = EHentaiSessionFields.Parse(await clipboard.TryGetTextAsync() ?? "");
            if (fields is { MemberId: null, PassHash: null, Igneous: null })
                throw new FormatException("No gallery login cookies found.");
            Fill(fields);
        }
        catch (Exception)
        {
            topLevel.ViewContainer?.ShowWarning(I18NManager.GetResource(AppSettingsResources.EHentaiSessionEntry.PasteFailed));
        }
    }

    private void Fill(EHentaiSessionFields fields)
    {
        MemberIdBox.Text = fields.MemberId;
        PassHashBox.Text = fields.PassHash;
        IgneousBox.Text = fields.Igneous;
    }

    private void SaveButton_OnClick(object? sender, RoutedEventArgs e) => Save(new()
    {
        MemberId = MemberIdBox.Text,
        PassHash = PassHashBox.Text,
        Igneous = IgneousBox.Text
    });

    private void ClearButton_OnClick(object? sender, RoutedEventArgs e) => Save(new());

    private void Save(EHentaiSessionFields fields)
    {
        if (DataContext is not EHentaiSessionSettingsEntry entry)
            return;

        var container = TopLevel.GetTopLevel(this)?.ViewContainer;
        try
        {
            var header = fields.ToHeader();
            if (!entry.Save(header))
            {
                container?.ShowError(I18NManager.GetResource(AppSettingsResources.EHentaiSessionEntry.SaveFailed));
                return;
            }
            Fill(fields);
            container?.ShowSuccess(I18NManager.GetResource(header is null
                ? AppSettingsResources.EHentaiSessionEntry.Cleared
                : AppSettingsResources.EHentaiSessionEntry.Saved));
        }
        catch (FormatException)
        {
            container?.ShowWarning(I18NManager.GetResource(AppSettingsResources.EHentaiSessionEntry.Invalid));
        }
    }
}
