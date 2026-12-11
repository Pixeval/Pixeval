// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using Pixeval.Models.Galleries;

namespace Pixeval.AppManagement;

public record LoginContext
{
    public int CurrentKey { get; set; }

    public string? EHentaiSessionCookies
    {
        get;
        set
        {
            try
            {
                field = string.IsNullOrWhiteSpace(value) ? null : EHentaiSessionFields.Parse(value).ToHeader();
            }
            catch (FormatException)
            {
                // A malformed saved E-Hentai header must not discard the active Pixiv account.
                field = null;
            }
        }
    }

    public override string ToString() => $"{nameof(LoginContext)} {{ {nameof(CurrentKey)} = {CurrentKey} }}";
}
