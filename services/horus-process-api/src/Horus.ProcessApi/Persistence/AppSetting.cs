namespace Horus.ProcessApi.Persistence;

/// <summary>Operator-changeable setting, e.g. the active model. Keys are constants next to their readers.</summary>
public sealed class AppSetting
{
    public required string Key { get; init; }
    public required string Value { get; set; }
}
