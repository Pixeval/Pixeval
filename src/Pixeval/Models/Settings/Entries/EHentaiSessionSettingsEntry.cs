// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using AutoSettingsPage.Models;
using Emaki;
using FluentIcons.Common;
using Microsoft.Extensions.DependencyInjection;
using Pixeval.AppManagement;
using Pixeval.I18N;

namespace Pixeval.Models.Settings.Entries;

public sealed class EHentaiSessionSettingsEntry() : ObservableSettingsEntry(
    nameof(LoginContext.EHentaiSessionCookies),
    I18NManager.GetResource(AppSettingsResources.EHentaiSessionEntry.Header),
    I18NManager.GetResource(AppSettingsResources.EHentaiSessionEntry.Description),
    Symbol.Key)
{
    public bool HasSession => !string.IsNullOrEmpty(App.AppViewModel.LoginContext.EHentaiSessionCookies);

    public bool Save(string? header)
    {
        var app = App.AppViewModel;
        var saved = Save(
            app.AppServiceProvider.GetRequiredService<EHentaiClient>(),
            app.LoginContext,
            header,
            AppInfo.SaveLoginContext);
        if (saved)
            OnPropertyChanged(nameof(HasSession));
        return saved;
    }

    internal static bool Save(EHentaiClient client, LoginContext context, string? header, Func<LoginContext, bool> persist)
    {
        lock (context)
        {
            var updated = context with { EHentaiSessionCookies = header };
            if (!string.IsNullOrWhiteSpace(header) && updated.EHentaiSessionCookies is null)
                throw new FormatException("Expected a gallery login cookie.");
            client.SetSessionCookies(updated.EHentaiSessionCookies);
            if (!persist(updated))
            {
                client.SetSessionCookies(context.EHentaiSessionCookies);
                return false;
            }
            context.EHentaiSessionCookies = updated.EHentaiSessionCookies;
            return true;
        }
    }
}
