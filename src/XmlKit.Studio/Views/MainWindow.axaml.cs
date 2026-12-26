using Avalonia.Controls;
using XmlKit.Studio.Services;
using XmlKit.Studio.ViewModels;

namespace XmlKit.Studio;

public sealed partial class MainWindow : Window
{
    public MainWindowViewModel Model { get; }

    public MainWindow()
    {
        InitializeComponent();
        Model = new MainWindowViewModel(new WindowStudioDialogs(this));
        DataContext = Model;
        Closing += (_, _) => Model.Cancel();
    }

    public Task OpenSchemaAsync(string path) => Model.OpenSchemaAsync(path);
}
