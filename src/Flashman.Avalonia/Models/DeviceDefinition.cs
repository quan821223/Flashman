namespace Flashman.Avalonia.Models;

public sealed record DeviceDefinition(string Name, int EraseSize, int BootloaderSize, bool DevCfgSupported);
