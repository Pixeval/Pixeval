// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

namespace Pixeval.Views.Work;

public partial class IllustrationItem : WorkItem
{
    public IllustrationItem()
    {
        InitializeComponent();
        AttachIllustrationMenu(MenuTarget, ThumbnailImage);
    }
}
