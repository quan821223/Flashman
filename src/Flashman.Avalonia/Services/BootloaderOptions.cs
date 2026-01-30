namespace Flashman.Avalonia.Services;

public sealed class BootloaderOptions
{
    public string PortName { get; set; } = "";
    public int BaudRate { get; set; } = 115200;
    public System.IO.Ports.Parity Parity { get; set; } = System.IO.Ports.Parity.None;
    public string Device { get; set; } = "";
    public uint Address { get; set; }
    public int? SectorSize { get; set; }
    public bool AllowBootArea { get; set; }
    public bool SwapBanks { get; set; }
    public string FilePath { get; set; } = "";
    public string? DevCfgPath { get; set; }
}
