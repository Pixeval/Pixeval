// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using AutoSettingsPage.Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CommunityToolkit.Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Pixeval.I18N;
using Pixeval.Models.Galleries;
using Pixeval.Models.Settings.Entries;
using Pixeval.Utilities;

namespace Pixeval.Views.Settings;

public partial class EHentaiTagTranslationSettingsCard : SettingsCard, IEntryControl<EHentaiTagTranslationSettingsEntry>
{
    public EHentaiTagTranslationSettingsEntry Entry
    {
        set => DataContext = value;
    }

    public EHentaiTagTranslationSettingsCard() => InitializeComponent();

    private async void UpdateButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || TopLevel.GetTopLevel(this)?.ViewContainer is not { } viewContainer)
            return;

        button.IsEnabled = false;
        try
        {
            await App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>().UpdateAsync();
            viewContainer.ShowSuccess(I18NManager.GetResource(AppSettingsResources.EHentaiTagTranslationEntry.Updated));
        }
        catch (Exception ex)
        {
            App.AppViewModel.AppServiceProvider.GetRequiredService<FileLogger>().LogError("Could not update the E-Hentai tag database.", ex);
            viewContainer.ShowError(I18NManager.GetResource(AppSettingsResources.EHentaiTagTranslationEntry.UpdateFailed), ex.GetBaseException().Message);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }
}
