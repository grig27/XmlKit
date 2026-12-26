namespace XmlKit.Studio.Services;

/// <summary>Platform file dialogs are supplied by the host; the view model knows no Window.</summary>
public interface IStudioDialogs
{
    Task<IReadOnlyList<string>> PickSchemasAsync();
    Task<string?> PickXmlAsync();
    void CloseWindow();
}
