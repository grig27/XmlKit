using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace XmlKit.Studio;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;
            window.Opened += async (_, _) =>
            {
                foreach (var path in desktop.Args ?? [])
                    if (File.Exists(path) && Path.GetExtension(path).Equals(".xsd", StringComparison.OrdinalIgnoreCase))
                        await window.OpenSchemaAsync(path);
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
