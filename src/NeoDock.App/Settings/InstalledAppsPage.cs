using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.App.Settings;

/// <summary>Searchable list of the installed packaged apps: adds them to a dock, or picks one for an existing item.</summary>
internal static class InstalledAppsPage
{
    private const int ListIconSize = 32;
    private const int IconBatch = 8;

    /// <summary>Lives as long as the page, so a rebuild neither reloads the list nor loses the search.</summary>
    private sealed class State
    {
        public IReadOnlyList<InstalledApp>? Apps; // null while loading
        public readonly Dictionary<string, IImage?> Icons = [];
        public string Search = "";
        public CancellationTokenSource? Loading;

        // Set by the latest build of the page.
        public Action ShowList = () => { };
        public readonly Dictionary<string, Image> Images = [];
    }

    /// <param name="target">The item to pick an app for; null adds apps to the dock as new items.</param>
    public static SettingsWindow.Page Create(SettingsWindow w, DockConfig dock, DockItem? target = null)
    {
        var state = new State();
        w.Closed += (_, _) => state.Loading?.Cancel();
        return new(() => Loc.S.InstalledApps,
            () => Build(w, dock, target, state),
            () => w.Manager.Config.Docks.Contains(dock) && (target == null || dock.Items.Contains(target)), dock);
    }

    private static Control Build(SettingsWindow w, DockConfig dock, DockItem? target, State state)
    {
        var manager = w.Manager;
        var s = Loc.S;
        var list = new StackPanel { Spacing = 2 };

        Button ActionButton(InstalledApp app)
        {
            if (target != null)
            {
                return SettingsControls.TextButton(s.Choose, () =>
                {
                    target.Path = app.Path;
                    if (string.IsNullOrWhiteSpace(target.Label)) target.Label = app.Name;
                    target.Arguments = null;
                    target.RunAsAdmin = false;
                    target.RunAsDifferentUser = false;
                    manager.DockChanged(dock);
                    w.Pop();
                });
            }

            var id = AppNames.PackagedId(app.Path);
            var added = dock.Items.Any(i => string.Equals(AppNames.PackagedId(i.Path), id, StringComparison.OrdinalIgnoreCase));
            var button = new Button { Content = added ? s.Added : s.Add, IsEnabled = !added };
            button.Click += (_, _) =>
            {
                dock.Items.Add(manager.CreateItem(app));
                manager.DockChanged(dock);
                w.RefreshHeader();
                button.Content = s.Added;
                button.IsEnabled = false;
            };
            return button;
        }

        Control Row(InstalledApp app)
        {
            var image = new Image { Width = ListIconSize, Height = ListIconSize, Source = state.Icons.GetValueOrDefault(app.Path) };
            state.Images[app.Path] = image;
            return SettingsControls.WithIcon(new SettingsCard(null, app.Name, null, ActionButton(app)), image);
        }

        state.ShowList = () =>
        {
            list.Children.Clear();
            state.Images.Clear();
            if (state.Apps == null)
            {
                list.Children.Add(SettingsControls.EmptyState(Glyphs.Apps, s.LoadingApps, null));
                return;
            }

            var shown = state.Apps.Where(a => a.Name.Contains(state.Search, StringComparison.OrdinalIgnoreCase)).ToList();
            if (shown.Count == 0)
                list.Children.Add(SettingsControls.EmptyState(Glyphs.Apps, state.Apps.Count == 0 ? s.NoApps : s.NoAppMatches, null));
            else
                list.Children.Add(SettingsControls.Group([.. shown.Select(Row)]));
        };

        var search = new TextBox { Text = state.Search, PlaceholderText = s.SearchApps };
        search.TextChanged += (_, _) =>
        {
            var text = search.Text ?? "";
            if (text == state.Search) return;
            state.Search = text;
            state.ShowList();
        };

        var p = new StackPanel { Spacing = 12, Children = { search, list } };
        p.AttachedToVisualTree += (_, _) => StartLoading(manager, state);
        p.DetachedFromVisualTree += (_, _) => state.Loading?.Cancel();
        state.ShowList();
        return p;
    }

    /// <summary>
    /// Lists the apps and then their icons on a background thread: an icon takes long enough that loading them
    /// all on the UI thread would freeze the window. Only what is still missing is loaded.
    /// </summary>
    private static void StartLoading(DockManager manager, State state)
    {
        state.Loading?.Cancel();
        var known = state.Apps;
        var missing = known?.Where(a => !state.Icons.ContainsKey(a.Path)).ToList();
        if (missing is { Count: 0 }) return;

        var cancel = new CancellationTokenSource();
        state.Loading = cancel;
        var token = cancel.Token;
        var thread = new Thread(() => Load(manager, state, missing, token)) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private static void Load(DockManager manager, State state, IReadOnlyList<InstalledApp>? missing, CancellationToken token)
    {
        try
        {
            if (missing == null)
            {
                var apps = manager.Apps.List();
                missing = apps;
                Dispatcher.UIThread.Post(() =>
                {
                    state.Apps = apps;
                    state.ShowList();
                });
            }

            var batch = new List<(string Path, IconBitmap? Icon)>(IconBatch);
            for (var i = 0; i < missing.Count && !token.IsCancellationRequested; i++)
            {
                batch.Add((missing[i].Path, manager.Icons.GetIcon(manager.CreateItem(missing[i]), ListIconSize)));
                if (batch.Count < IconBatch && i < missing.Count - 1) continue;

                var ready = batch.ToArray();
                batch.Clear();
                Dispatcher.UIThread.Post(() => ShowIcons(state, ready), DispatcherPriority.Background);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"Listing apps failed: {ex.Message}");
            Dispatcher.UIThread.Post(() =>
            {
                state.Apps ??= [];
                state.ShowList();
            });
        }
    }

    private static void ShowIcons(State state, IReadOnlyList<(string Path, IconBitmap? Icon)> icons)
    {
        foreach (var (path, icon) in icons)
        {
            var image = icon == null ? null : IconImages.ToAvalonia(icon);
            state.Icons[path] = image;
            if (state.Images.TryGetValue(path, out var row)) row.Source = image;
        }
    }
}
