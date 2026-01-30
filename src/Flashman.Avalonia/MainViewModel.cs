using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia.Threading;
using Flashman.Avalonia.Models;
using Flashman.Avalonia.Services;

namespace Flashman.Avalonia;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly SerialPortWatcher _portWatcher;
    private readonly BootloaderClient _client;

    private string? _selectedPort;
    private string _baudRateText = "115200";
    private string _selectedParity = "None";
    private DeviceDefinition? _selectedDevice;
    private string _addressText = "0x2000";
    private string _sectorSizeText = "";
    private bool _allowBootArea;
    private bool _swapBanks;
    private string _filePath = "";
    private string _devCfgPath = "";
    private double _progressValue;
    private string _statusText = "Ready";
    private bool _isBusy;

    public MainViewModel()
    {
        Ports = new ObservableCollection<string>();
        ParityOptions = new ObservableCollection<string>(new[] { "None", "Even", "Odd" });
        Devices = new ObservableCollection<DeviceDefinition>(DeviceCatalog.All);
        SelectedDevice = Devices.FirstOrDefault();

        LogLines = new ObservableCollection<string>();

        _client = new BootloaderClient(Log);

        _portWatcher = new SerialPortWatcher();
        _portWatcher.PortsChanged += (_, ports) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                Ports.Clear();
                foreach (var port in ports)
                {
                    Ports.Add(port);
                }

                if (!string.IsNullOrWhiteSpace(SelectedPort) && Ports.Contains(SelectedPort))
                {
                    return;
                }

                SelectedPort = Ports.FirstOrDefault();
            });
        };

        _portWatcher.Start();
    }

    public ObservableCollection<string> Ports { get; }
    public ObservableCollection<string> ParityOptions { get; }
    public ObservableCollection<DeviceDefinition> Devices { get; }
    public ObservableCollection<string> LogLines { get; }

    public string? SelectedPort
    {
        get => _selectedPort;
        set => SetField(ref _selectedPort, value);
    }

    public string BaudRateText
    {
        get => _baudRateText;
        set => SetField(ref _baudRateText, value);
    }

    public string SelectedParity
    {
        get => _selectedParity;
        set => SetField(ref _selectedParity, value);
    }

    public DeviceDefinition? SelectedDevice
    {
        get => _selectedDevice;
        set => SetField(ref _selectedDevice, value);
    }

    public string AddressText
    {
        get => _addressText;
        set => SetField(ref _addressText, value);
    }

    public string SectorSizeText
    {
        get => _sectorSizeText;
        set => SetField(ref _sectorSizeText, value);
    }

    public bool AllowBootArea
    {
        get => _allowBootArea;
        set => SetField(ref _allowBootArea, value);
    }

    public bool SwapBanks
    {
        get => _swapBanks;
        set => SetField(ref _swapBanks, value);
    }

    public string FilePath
    {
        get => _filePath;
        set => SetField(ref _filePath, value);
    }

    public string DevCfgPath
    {
        get => _devCfgPath;
        set => SetField(ref _devCfgPath, value);
    }

    public double ProgressValue
    {
        get => _progressValue;
        set => SetField(ref _progressValue, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetField(ref _statusText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetField(ref _isBusy, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void RefreshPorts() => _portWatcher.ForceRefresh();

    public async Task ProgramAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedPort))
        {
            Log("Select a COM port.");
            return;
        }

        if (SelectedDevice is null)
        {
            Log("Select a device.");
            return;
        }

        if (!File.Exists(FilePath))
        {
            Log("Select a valid binary file.");
            return;
        }

        if (!TryParseInt(BaudRateText, out var baudRate))
        {
            Log("Invalid baud rate.");
            return;
        }

        if (!TryParseUInt(AddressText, out var address))
        {
            Log("Invalid address. Use hex like 0x2000.");
            return;
        }

        int? sectorSize = null;
        if (!string.IsNullOrWhiteSpace(SectorSizeText))
        {
            if (!TryParseInt(SectorSizeText, out var sectorValue))
            {
                Log("Invalid sector size.");
                return;
            }

            sectorSize = sectorValue;
        }

        var parity = SelectedParity switch
        {
            "Even" => System.IO.Ports.Parity.Even,
            "Odd" => System.IO.Ports.Parity.Odd,
            _ => System.IO.Ports.Parity.None
        };

        var options = new BootloaderOptions
        {
            PortName = SelectedPort,
            BaudRate = baudRate,
            Parity = parity,
            Device = SelectedDevice.Name,
            Address = address,
            SectorSize = sectorSize,
            AllowBootArea = AllowBootArea,
            SwapBanks = SwapBanks,
            FilePath = FilePath,
            DevCfgPath = string.IsNullOrWhiteSpace(DevCfgPath) ? null : DevCfgPath
        };

        IsBusy = true;
        StatusText = "Programming...";
        ProgressValue = 0;

        try
        {
            var progress = new Progress<double>(value => ProgressValue = value);
            await _client.ProgramAsync(options, progress);
            StatusText = "Done";
        }
        catch (Exception ex)
        {
            Log("Error: " + ex.Message);
            StatusText = "Failed";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Dispose()
    {
        _portWatcher.Dispose();
    }

    private void Log(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            LogLines.Add($"{DateTime.Now:HH:mm:ss} {message}");
        });
    }

    private static bool TryParseInt(string text, out int value)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseUInt(string text, out uint value)
    {
        text = text.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return uint.TryParse(text.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        return uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
