using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace XmlKit.Studio.Services;

internal sealed class WindowStudioDialogs(Window window) : IStudioDialogs
{
    public async Task<IReadOnlyList<string>> PickSchemasAsync()
    {
        var selected = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open XML Schema", AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("XML Schema") { Patterns = ["*.xsd"] }, FilePickerFileTypes.All]
        });
        return selected.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
    }

    public async Task<string?> PickXmlAsync()
    {
        var selected = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Validate XML with active schema",
            FileTypeFilter = [new FilePickerFileType("XML documents") { Patterns = ["*.xml"] }, FilePickerFileTypes.All]
        });
        return selected.FirstOrDefault()?.TryGetLocalPath();
    }

    public void CloseWindow() => window.Close();
}
