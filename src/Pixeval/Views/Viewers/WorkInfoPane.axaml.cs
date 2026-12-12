// Copyright (c) Pixeval.
// Licensed under the GPL-3.0 License.

using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Emaki;
using Microsoft.Extensions.DependencyInjection;
using Misaki;
using Pixeval.AppManagement;
using Pixeval.Models.Blocking;
using Pixeval.Models.Galleries;
using Pixeval.Utilities;
using Pixeval.Views.ViewContainers;

namespace Pixeval.Views.Viewers;

public class WorkInfoPane : TemplatedControl
{
    private EHentaiTagService? _tagService;
    private int _tagVersion;

    public static readonly DirectProperty<WorkInfoPane, ILookup<ITagCategory, ITag>?> TagGroupsProperty =
        AvaloniaProperty.RegisterDirect<WorkInfoPane, ILookup<ITagCategory, ITag>?>(nameof(TagGroups), pane => pane.TagGroups);

    public ILookup<ITagCategory, ITag>? TagGroups
    {
        get;
        private set => SetAndRaise(TagGroupsProperty, ref field, value);
    }

    public static readonly StyledProperty<IArtworkInfo?> ArtworkInfoProperty =
        AvaloniaProperty.Register<WorkInfoPane, IArtworkInfo?>(nameof(ArtworkInfo));

    public static readonly StyledProperty<object?> ActionZoneProperty = AvaloniaProperty.Register<WorkInfoPane, object?>(
        nameof(ActionZone));

    public static readonly StyledProperty<IDataTemplate> ActionZoneTemplateProperty = AvaloniaProperty.Register<WorkInfoPane, IDataTemplate>(
        nameof(ActionZoneTemplate));

    public IDataTemplate ActionZoneTemplate
    {
        get => GetValue(ActionZoneTemplateProperty);
        set => SetValue(ActionZoneTemplateProperty, value);
    }

    public object? ActionZone
    {
        get => GetValue(ActionZoneProperty);
        set => SetValue(ActionZoneProperty, value);
    }

    public IArtworkInfo? ArtworkInfo
    {
        get => GetValue(ArtworkInfoProperty);
        set => SetValue(ArtworkInfoProperty, value);
    }

    public IRelayCommand<IUser?> OpenAuthorCommand { get; }

    public IRelayCommand<ITag?> OpenTagCommand { get; }

    public IRelayCommand<ITag?> BlockTagCommand { get; }

    public IRelayCommand<IUser?> BlockUserCommand { get; }

    public WorkInfoPane()
    {
        OpenAuthorCommand = new RelayCommand<IUser?>(OpenAuthor);
        OpenTagCommand = new RelayCommand<ITag?>(OpenTag);
        BlockTagCommand = new RelayCommand<ITag?>(BlockTag);
        BlockUserCommand = new RelayCommand<IUser?>(BlockUser);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ArtworkInfoProperty)
            SetTagSource(IsLoaded);
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        SetTagSource(true);
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        SetTagSource(false);
        base.OnUnloaded(e);
    }

    private void SetTagSource(bool loaded)
    {
        ++_tagVersion;
        if (_tagService is { } previous)
        {
            previous.TranslationChanged -= OnTranslationChanged;
            _tagService = null;
        }

        if (!loaded || ArtworkInfo is not Gallery { TagNames.Count: > 0 })
        {
            TagGroups = ArtworkInfo?.Tags;
            return;
        }

        _tagService = App.AppViewModel.AppServiceProvider.GetRequiredService<EHentaiTagService>();
        _tagService.TranslationChanged += OnTranslationChanged;
        _ = RefreshTagsAsync();
    }

    private void OnTranslationChanged() => Dispatcher.UIThread.Post(() => _ = RefreshTagsAsync());

    private async Task RefreshTagsAsync()
    {
        if (ArtworkInfo is not Gallery gallery || _tagService is null)
            return;

        var version = ++_tagVersion;
        var loading = _tagService.GetTagsAsync(gallery);
        if (!loading.IsCompletedSuccessfully)
            TagGroups = gallery.Tags;

        var tags = await loading;
        if (version == _tagVersion)
            TagGroups = tags;
    }

    private void OpenAuthor(IUser? user)
    {
        if (ArtworkInfo is { } entry && user is not null)
            TopLevel.GetTopLevel(this)?.ViewContainer?.SearchWorkAuthor(entry, user);
    }

    private void OpenTag(ITag? tag)
    {
        if (ArtworkInfo is { } entry && tag is not null)
            TopLevel.GetTopLevel(this)?.ViewContainer?.SearchWorkTag(entry, tag);
    }

    private void BlockTag(ITag? tag)
    {
        if (tag is null)
            return;

        var blockedTags = App.AppViewModel.AppSettings.BrowsingExperienceSettings.BlockedTags;
        if (!blockedTags.Contains(tag.Name))
        {
            blockedTags.Add(tag.Name);
            AppInfo.SaveAppSettings(App.AppViewModel.AppSettings);
        }
    }

    private static void BlockUser(IUser? user)
    {
        if (user is not null)
            _ = BlockedContentHelper.TryAddOrUpdateBlockedUser(user);
    }

    public static IValueConverter HalfVerticalSpaceConverter { get; } = new FuncValueConverter<Rect, double>(x => x.Height / 2);
}
