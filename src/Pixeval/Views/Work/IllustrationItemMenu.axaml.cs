// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using Avalonia.Controls;

namespace Pixeval.Views.Work;

internal partial class IllustrationItemMenu : ContextMenu
{
    public IllustrationItemMenu() => InitializeComponent();

    protected override Type StyleKeyOverride => typeof(ContextMenu);
}
