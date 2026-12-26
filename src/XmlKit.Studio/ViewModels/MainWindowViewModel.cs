using System.Collections.ObjectModel;
using XmlKit.Controls;
using XmlKit.Controls.Presentation;
using XmlKit.Schema;
using XmlKit.Studio.Services;

namespace XmlKit.Studio.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private readonly SchemaLoader _loader = new();
    private readonly IStudioDialogs _dialogs;
    private CancellationTokenSource? _work;
    private SchemaDocumentViewModel? _selectedDocument;
    private string _status = "Ready";
    public ObservableCollection<SchemaDocumentViewModel> Documents { get; } = [];

    public SchemaDocumentViewModel? SelectedDocument
    {
        get => _selectedDocument;
        set { if (Set(ref _selectedDocument, value)) RefreshCommands(); }
    }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool IsBusy => _work is not null;
    public bool HasDocuments => Documents.Count != 0;
    public bool IsWelcomeVisible => !HasDocuments;
    public AsyncUiCommand OpenCommand { get; }
    public AsyncUiCommand ReloadCommand { get; }
    public AsyncUiCommand ValidateCommand { get; }
    public AsyncUiCommand OpenSampleCommand { get; }
    public UiCommand CloseTabCommand { get; }
    public UiCommand CancelCommand { get; }
    public UiCommand ExitCommand { get; }

    public MainWindowViewModel(IStudioDialogs dialogs)
    {
        _dialogs = dialogs;
        OpenCommand = new(PickSchemasAsync, () => !IsBusy);
        ReloadCommand = new(ReloadAsync, () => !IsBusy && SelectedDocument is not null);
        ValidateCommand = new(PickAndValidateAsync, () => !IsBusy && SelectedDocument?.Document.IsCompiled == true);
        OpenSampleCommand = new(() => OpenSchemaAsync(Path.Combine(AppContext.BaseDirectory, "samples", "demo.xsd")), () => !IsBusy);
        CloseTabCommand = new(CloseTab, () => !IsBusy && SelectedDocument is not null);
        CancelCommand = new(Cancel, () => IsBusy);
        ExitCommand = new(_dialogs.CloseWindow);
        Documents.CollectionChanged += (_, _) => { Notify(nameof(HasDocuments)); Notify(nameof(IsWelcomeVisible)); RefreshCommands(); };
    }

    public Task OpenSchemaAsync(string path) => RunWorkAsync(ct => LoadTabAsync(path, ct), "Loading and compiling XSD…");

    private Task PickSchemasAsync() => RunWorkAsync(async ct =>
    {
        var files = await _dialogs.PickSchemasAsync();
        ct.ThrowIfCancellationRequested();
        foreach (var path in files) { ct.ThrowIfCancellationRequested(); await LoadTabAsync(path, ct); }
        if (files.Count == 0) Status = "Ready";
    }, "Choose XSD files…");

    private async Task LoadTabAsync(string path, CancellationToken ct)
    {
        var document = await _loader.LoadAsync(path, cancellationToken: ct);
        ct.ThrowIfCancellationRequested();
        var tab = new SchemaDocumentViewModel(document);
        Documents.Add(tab);
        SelectedDocument = tab;
        Status = document.IsCompiled ? "Loaded: " + path : "Open with errors: " + path;
    }

    public Task ReloadAsync()
    {
        if (SelectedDocument is not { } current) return Task.CompletedTask;
        var path = current.Document.EntryPath;
        return RunWorkAsync(async ct =>
        {
            var document = await _loader.LoadAsync(path, cancellationToken: ct);
            ct.ThrowIfCancellationRequested();
            var index = Documents.IndexOf(current);
            if (index < 0) return;
            var replacement = new SchemaDocumentViewModel(document);
            var active = SelectedDocument;
            Documents[index] = replacement;
            SelectedDocument = ReferenceEquals(active, current) ? replacement : active;
            Status = document.IsCompiled ? "Reloaded: " + path : "Reloaded with errors: " + path;
        }, "Reloading…");
    }

    private Task PickAndValidateAsync()
    {
        if (SelectedDocument is not { Document.IsCompiled: true } current) return Task.CompletedTask;
        return RunWorkAsync(async ct =>
        {
            var path = await _dialogs.PickXmlAsync();
            ct.ThrowIfCancellationRequested();
            if (path is null) { Status = "Ready"; return; }
            await ValidateDocumentAsync(current, path, ct);
        }, "Choose XML to validate…");
    }

    public Task ValidateAsync(string path)
    {
        if (SelectedDocument is not { Document.IsCompiled: true } current) return Task.CompletedTask;
        return RunWorkAsync(ct => ValidateDocumentAsync(current, path, ct), "Validating XML…");
    }

    private async Task ValidateDocumentAsync(SchemaDocumentViewModel current, string path, CancellationToken ct)
    {
        Status = "Validating XML…";
        var diagnostics = await SchemaValidator.ValidateAsync(current.Document, path, ct);
        ct.ThrowIfCancellationRequested();
        current.SetValidation(diagnostics);
        Status = $"Validation finished: {Path.GetFileName(path)}";
    }

    public void CloseTab()
    {
        if (IsBusy || SelectedDocument is not { } current) return;
        var index = Documents.IndexOf(current);
        if (index < 0) return;
        Documents.RemoveAt(index);
        SelectedDocument = Documents.Count > 0 ? Documents[Math.Min(index, Documents.Count - 1)] : null;
        Status = Documents.Count == 0 ? "Ready" : "Tab closed";
    }

    public void Cancel() => _work?.Cancel();

    private async Task RunWorkAsync(Func<CancellationToken, Task> action, string message)
    {
        if (IsBusy) return;
        using var cts = new CancellationTokenSource();
        _work = cts; Status = message; Notify(nameof(IsBusy)); RefreshCommands();
        try { await action(cts.Token); }
        catch (OperationCanceledException) { Status = "Cancelled"; }
        catch (Exception ex) { Status = ex.Message; }
        finally { _work = null; Notify(nameof(IsBusy)); RefreshCommands(); }
    }

    private void RefreshCommands()
    {
        OpenCommand.Refresh(); OpenSampleCommand.Refresh(); ReloadCommand.Refresh();
        ValidateCommand.Refresh(); CloseTabCommand.Refresh(); CancelCommand.Refresh();
    }
}
