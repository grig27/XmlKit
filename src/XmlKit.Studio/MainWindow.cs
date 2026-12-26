using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using XmlKit.Controls;
using XmlKit.Schema;

namespace XmlKit.Studio;

public sealed class MainWindow : Window
{
    private readonly TabControl _tabs = new();
    private readonly TextBlock _status = new() { Text = "Ready", FontSize = 12 };
    private readonly SchemaLoader _loader = new();
    private readonly Button _open = new() { Content = "Open XSD…" };
    private readonly Button _reload = new() { Content = "Reload" };
    private readonly Button _validate = new() { Content = "Validate XML…" };
    private readonly Button _close = new() { Content = "Close tab" };
    private readonly Button _cancel = new() { Content = "Cancel", IsEnabled = false };
    private readonly Button _sample = new() { Content = "Open sample" };
    private readonly Border _welcome;
    private CancellationTokenSource? _work;
    private SchemaDocumentView? Active => (_tabs.SelectedItem as TabItem)?.Content as SchemaDocumentView;

    public MainWindow()
    {
        Title = "XmlKit Studio";
        Width = 1360; Height = 880; MinWidth = 850; MinHeight = 570;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var file = new MenuItem { Header = "_File" };
        AddMenu(file, "_Open XSD…", async () => await PickSchema());
        AddMenu(file, "_Reload", async () => await ReloadAsync());
        AddMenu(file, "_Close tab", () => { CloseTab(); return Task.CompletedTask; });
        AddMenu(file, "E_xit", () => { Close(); return Task.CompletedTask; });
        var tools = new MenuItem { Header = "_Tools" };
        AddMenu(tools, "_Validate XML…", ValidateAsync);
        AddMenu(tools, "Open _sample", OpenSample);
        var menu = new Menu(); menu.Items.Add(file); menu.Items.Add(tools);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Margin = new Thickness(12, 8) };
        foreach (var b in new[] { _open, _reload, _validate, _close, _cancel }) toolbar.Children.Add(b);
        var top = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(menu, Dock.Top); top.Children.Add(menu); top.Children.Add(toolbar);

        var welcomePanel = new StackPanel { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        welcomePanel.Children.Add(new TextBlock { Text = "XmlKit Studio", FontWeight = FontWeight.SemiBold, FontSize = 36 });
        welcomePanel.Children.Add(new TextBlock { Text = "Explore XML Schema using the .NET Schema Object Model.", FontSize = 16, Opacity = .65, TextWrapping = TextWrapping.Wrap });
        var welcomeOpen = new Button { Content = "Open an XSD file…", HorizontalAlignment = HorizontalAlignment.Left };
        welcomeOpen.Click += async (_, _) => await PickSchema();
        _sample.Click += async (_, _) => await OpenSample();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        actions.Children.Add(welcomeOpen); actions.Children.Add(_sample); welcomePanel.Children.Add(actions);
        _welcome = new Border { Child = welcomePanel, Padding = new Thickness(40) };
        var content = new Grid();
        content.Children.Add(_tabs); content.Children.Add(_welcome);

        var footer = new Border
        {
            Child = _status, Padding = new Thickness(12, 7),
            Background = new SolidColorBrush(Color.FromArgb(25, 100, 116, 139))
        };
        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        root.Children.Add(content);
        Content = root;

        _open.Click += async (_, _) => await PickSchema();
        _reload.Click += async (_, _) => await ReloadAsync();
        _validate.Click += async (_, _) => await ValidateAsync();
        _close.Click += (_, _) => CloseTab();
        _cancel.Click += (_, _) => _work?.Cancel();
        _tabs.SelectionChanged += (_, _) => UpdateButtons();
        Closing += (_, _) => _work?.Cancel();
        KeyDown += async (_, e) =>
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.O) { e.Handled = true; await PickSchema(); }
            else if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.W) { e.Handled = true; CloseTab(); }
        };
        UpdateButtons();
    }

    private static void AddMenu(MenuItem parent, string title, Func<Task> command)
    {
        var item = new MenuItem { Header = title };
        item.Click += async (_, _) => await command();
        parent.Items.Add(item);
    }

    private async Task PickSchema()
    {
        if (_work is not null) return;
        try
        {
            var selected = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open XML Schema", AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType("XML Schema") { Patterns = ["*.xsd"] }, FilePickerFileTypes.All]
            });
            foreach (var file in selected)
                if (file.TryGetLocalPath() is { } path) await OpenSchemaAsync(path);
        }
        catch (Exception ex) { _status.Text = ex.Message; }
    }

    private async Task OpenSample()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "demo.xsd");
        await OpenSchemaAsync(path);
    }

    public async Task OpenSchemaAsync(string path)
    {
        if (_work is not null) return;
        await RunWork(async ct =>
        {
            var document = await _loader.LoadAsync(path, cancellationToken: ct);
            ct.ThrowIfCancellationRequested();
            var view = new SchemaDocumentView(document);
            var item = new TabItem { Header = Path.GetFileName(path), Content = view };
            ToolTip.SetTip(item, document.EntryPath);
            _tabs.Items.Add(item); _tabs.SelectedItem = item;
            _status.Text = document.IsCompiled ? "Loaded: " + path : "Open with errors: " + path;
        }, "Loading and compiling XSD…");
    }

    private async Task ReloadAsync()
    {
        if (_work is not null || Active is not { } active || _tabs.SelectedItem is not TabItem tab) return;
        var path = active.Model.Document.EntryPath;
        await RunWork(async ct =>
        {
            var document = await _loader.LoadAsync(path, cancellationToken: ct);
            ct.ThrowIfCancellationRequested();
            tab.Content = new SchemaDocumentView(document);
            _status.Text = document.IsCompiled ? "Reloaded: " + path : "Reloaded with errors: " + path;
        }, "Reloading…");
    }

    private async Task ValidateAsync()
    {
        if (_work is not null || Active is not { } active || !active.Model.Document.IsCompiled) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Validate XML with active schema",
                FileTypeFilter = [new FilePickerFileType("XML documents") { Patterns = ["*.xml"] }, FilePickerFileTypes.All]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
            await RunWork(async ct =>
            {
                var diagnostics = await SchemaValidator.ValidateAsync(active.Model.Document, path, ct);
                ct.ThrowIfCancellationRequested();
                active.ShowValidation(diagnostics);
                _status.Text = $"Validation finished: {Path.GetFileName(path)}";
            }, "Validating XML…");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
    }

    private async Task RunWork(Func<CancellationToken, Task> action, string message)
    {
        if (_work is not null) return;
        using var cts = new CancellationTokenSource();
        _work = cts; _status.Text = message; UpdateButtons();
        try { await action(cts.Token); }
        catch (OperationCanceledException) { _status.Text = "Cancelled"; }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { _work = null; UpdateButtons(); }
    }

    private void CloseTab()
    {
        if (_work is not null || _tabs.SelectedItem is not TabItem item) return;
        _tabs.Items.Remove(item);
        if (_tabs.Items.Count > 0 && _tabs.SelectedIndex < 0) _tabs.SelectedIndex = 0;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var idle = _work is null;
        _open.IsEnabled = idle; _sample.IsEnabled = idle;
        _reload.IsEnabled = _close.IsEnabled = idle && Active is not null;
        _validate.IsEnabled = idle && Active?.Model.Document.IsCompiled == true;
        _cancel.IsEnabled = !idle;
        _welcome.IsVisible = _tabs.Items.Count == 0;
    }
}
