// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using Avalonia.Controls;
using Avalonia.Input;
using Pixeval.ViewModels.Search;

namespace Pixeval.Views.Search;

public partial class EHentaiSearchOptionsPage : ContentPage
{
    public EHentaiSearchOptionsPage() => InitializeComponent();

    private void Category_OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: GalleryCategoryOption selected }
            || DataContext is not EHentaiSearchFormViewModel form)
            return;

        foreach (var category in form.Categories)
            category.IsSelected = category == selected;
        e.Handled = true;
    }
}
