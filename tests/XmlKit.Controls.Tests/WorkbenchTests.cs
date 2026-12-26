using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Avalonia.Threading;
using XmlKit.Controls;
using XmlKit.Schema;
using XmlKit.Studio;
using XmlKit.Studio.Services;
using XmlKit.Studio.ViewModels;
using XmlKit.Core;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(XmlKit.Controls.Tests.TestAppBuilder))]
namespace XmlKit.Controls.Tests;

public sealed class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed class WorkbenchTests
{
    private static string Demo => Path.Combine(AppContext.BaseDirectory, "samples", "demo.xsd");

    [AvaloniaFact]
    public void TreeExpandsLazilyAndUpdatesInspector()
    {
        var document = new SchemaLoader().Load(Demo);
        Assert.True(document.IsCompiled);
        var view = new SchemaDocumentView(document);
        var window = new Window { Content = view, Width = 1300, Height = 820 };
        window.Show();
        try
        {
            var tree = view.GetVisualDescendants().OfType<TreeView>().Single();
            var root = tree.Items.OfType<TreeViewItem>().First(i => ((SchemaNode)i.Tag!).Label.StartsWith("record "));
            Assert.Single(root.Items);
            root.IsExpanded = true;
            Assert.True(root.Items.Count > 1);
            tree.SelectedItem = root;
            Assert.Equal("/record", view.Model.SelectedNode?.Path);
            var mode = view.GetVisualDescendants().OfType<ComboBox>().Single();
            mode.SelectedIndex = (int)SchemaView.Raw;
            Assert.Equal(SchemaView.Raw, view.Model.View);
            Assert.Equal(3, tree.Items.Count);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SourceEditorAndDiagramAreFunctional()
    {
        var view = new SchemaDocumentView(new SchemaLoader().Load(Demo));
        var window = new Window { Content = view, Width = 1300, Height = 820 };
        window.Show();
        try
        {
            var tree = view.GetVisualDescendants().OfType<TreeView>().Single();
            var root = tree.Items.OfType<TreeViewItem>().First(i => ((SchemaNode)i.Tag!).Label.StartsWith("record "));
            tree.SelectedItem = root;
            var lower = view.GetVisualDescendants().OfType<TabControl>().Single();
            lower.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            var editor = view.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single();
            Assert.Contains("RecordType", editor.Text);
            Assert.NotNull(editor.SyntaxHighlighting);
            Assert.True(editor.ShowLineNumbers);
            lower.SelectedIndex = 3;
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(view.GetVisualDescendants().OfType<Button>(), b =>
                b.Content is TextBlock t && t.Text?.StartsWith("record ") == true);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task StudioOpensMultipleTabsAndRenders()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            await window.OpenSchemaAsync(Demo);
            await window.OpenSchemaAsync(Path.Combine(Path.GetDirectoryName(Demo)!, "external.xsd"));
            var tabs = window.GetVisualDescendants().OfType<TabControl>().First();
            Assert.Equal(2, tabs.Items.Count);
            tabs.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            var tree = window.GetVisualDescendants().OfType<TreeView>().First();
            var root = tree.Items.OfType<TreeViewItem>().First(i => ((SchemaNode)i.Tag!).Label.StartsWith("record "));
            root.IsExpanded = true;
            tree.SelectedItem = root;
            Dispatcher.UIThread.RunJobs();
            var bitmap = window.CaptureRenderedFrame();
            Assert.NotNull(bitmap);
            if (Environment.GetEnvironmentVariable("XMLKIT_SCREENSHOT") is { Length: > 0 } path)
                bitmap!.Save(path);
            bitmap?.Dispose();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task CompiledBindingsUpdateSelectionInspectorAndPath()
    {
        var view = new SchemaDocumentView(new SchemaLoader().Load(Demo));
        var window = new Window { Content = view, Width = 1300, Height = 820 };
        window.Show();
        try
        {
            var vm = view.Model;
            var tree = view.GetVisualDescendants().OfType<TreeView>().Single();
            var inspector = view.GetVisualDescendants().OfType<SchemaPropertyInspector>().Single();
            vm.ModeIndex = (int)SchemaView.Raw;
            vm.PathText = "/record/metadata/author";
            await vm.NavigatePathCommand.ExecuteAsync();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Path found.", vm.PathMessage);
            Assert.Equal("/record/metadata/author", vm.SelectedNode?.Path);
            Assert.Same(vm.SelectedNode, (tree.SelectedItem as TreeViewItem)?.Tag);
            Assert.Same(vm.SelectedNode, inspector.Node);
            Assert.Contains(inspector.Model.Groups.SelectMany(g => g.Properties),
                p => p.Name == "Name" && p.Value == "author");
            Assert.Contains(view.GetVisualDescendants().OfType<SelectableTextBlock>(), t => t.Text == "author");
            Assert.True(vm.SourceLine > 0);
            vm.LowerTabIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, view.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task ViewModelCommandsWorkWithoutAWindowOrSystemDialogs()
    {
        var dialogs = new FakeDialogs([Demo], Path.Combine(Path.GetDirectoryName(Demo)!, "invalid.xml"));
        var model = new MainWindowViewModel(dialogs);
        Assert.True(model.IsWelcomeVisible);
        Assert.False(model.ValidateCommand.CanExecute(null));
        await model.OpenCommand.ExecuteAsync();
        Assert.Single(model.Documents);
        Assert.NotNull(model.SelectedDocument);
        Assert.False(model.IsWelcomeVisible);
        Assert.True(model.ValidateCommand.CanExecute(null));
        await model.ValidateCommand.ExecuteAsync();
        Assert.Contains(model.SelectedDocument!.ValidationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var original = model.SelectedDocument;
        await model.ReloadCommand.ExecuteAsync();
        Assert.Single(model.Documents);
        Assert.NotSame(original, model.SelectedDocument);
        model.CloseTabCommand.Execute(null);
        Assert.Empty(model.Documents);
        Assert.Null(model.SelectedDocument);
        Assert.True(model.IsWelcomeVisible);
        model.ExitCommand.Execute(null);
        Assert.True(dialogs.Closed);
    }

    private sealed class FakeDialogs(IReadOnlyList<string> schemas, string xml) : IStudioDialogs
    {
        public bool Closed { get; private set; }
        public Task<IReadOnlyList<string>> PickSchemasAsync() => Task.FromResult(schemas);
        public Task<string?> PickXmlAsync() => Task.FromResult<string?>(xml);
        public void CloseWindow() => Closed = true;
    }
}
