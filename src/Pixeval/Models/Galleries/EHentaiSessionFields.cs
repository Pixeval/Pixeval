// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System;
using System.Collections.Generic;
using Emaki;

namespace Pixeval.Models.Galleries;

internal sealed class EHentaiSessionFields
{
    public string? MemberId { get; set; }

    public string? PassHash { get; set; }

    public string? Igneous { get; set; }

    public static EHentaiSessionFields Parse(string text)
    {
        var cookies = EHentaiClient.ParseSessionCookies(text.ReplaceLineEndings("; "));
        return new()
        {
            MemberId = cookies.GetValueOrDefault("ipb_member_id"),
            PassHash = cookies.GetValueOrDefault("ipb_pass_hash"),
            Igneous = cookies.GetValueOrDefault("igneous")
        };
    }

    public string? ToHeader()
    {
        var cookies = new List<string>(3);
        AddValue("ipb_member_id", MemberId);
        AddValue("ipb_pass_hash", PassHash);
        AddValue("igneous", Igneous);
        return cookies.Count is 0 ? null : string.Join("; ", cookies);

        void AddValue(string name, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;
            if (value.AsSpan().ContainsAny(';', '\r', '\n'))
                throw new FormatException("Expected one cookie value.");
            cookies.Add($"{name}={value.Trim()}");
        }
    }
}
