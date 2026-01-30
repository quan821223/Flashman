using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace Flashman.Avalonia.Services;

public sealed class SerialPortWatcher : IDisposable
{
    private readonly object _gate = new();
    private readonly HashSet<string> _ports = new(StringComparer.OrdinalIgnoreCase);
    private Timer? _pollTimer;
    private ManagementEventWatcher? _wmiWatcher;
    private FileSystemWatcher? _fsWatcher;

    public event EventHandler<IReadOnlyList<string>>? PortsChanged;

    public void Start()
    {
        lock (_gate)
        {
            RefreshPorts();
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            TryStartWmiWatcher();
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            TryStartLinuxWatcher();
        }

        _pollTimer = new Timer(_ => RefreshPorts(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2));
    }

    public void ForceRefresh() => RefreshPorts();

    private void TryStartWmiWatcher()
    {
        try
        {
            var query = new WqlEventQuery("SELECT * FROM __InstanceOperationEvent WITHIN 1 WHERE TargetInstance ISA 'Win32_SerialPort'");
            _wmiWatcher = new ManagementEventWatcher(query);
            _wmiWatcher.EventArrived += (_, _) => RefreshPorts();
            _wmiWatcher.Start();
        }
        catch
        {
        }
    }

    private void TryStartLinuxWatcher()
    {
        try
        {
            _fsWatcher = new FileSystemWatcher("/dev")
            {
                IncludeSubdirectories = false,
                EnableRaisingEvents = true
            };

            _fsWatcher.Created += (_, _) => RefreshPorts();
            _fsWatcher.Deleted += (_, _) => RefreshPorts();
            _fsWatcher.Renamed += (_, _) => RefreshPorts();
        }
        catch
        {
        }
    }

    private void RefreshPorts()
    {
        IReadOnlyList<string> ports;
        lock (_gate)
        {
            ports = GetPortNames().ToList();
            if (_ports.SetEquals(ports))
            {
                return;
            }

            _ports.Clear();
            foreach (var port in ports)
            {
                _ports.Add(port);
            }
        }

        PortsChanged?.Invoke(this, ports);
    }

    private static IEnumerable<string> GetPortNames()
    {
        var ports = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var port in SerialPort.GetPortNames())
        {
            ports.Add(port);
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            foreach (var pattern in new[] { "ttyUSB*", "ttyACM*", "ttyS*", "ttyAMA*" })
            {
                try
                {
                    foreach (var path in System.IO.Directory.EnumerateFiles("/dev", pattern))
                    {
                        ports.Add(path);
                    }
                }
                catch
                {
                }
            }
        }

        return ports.OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        _pollTimer?.Dispose();
        _pollTimer = null;

        if (_wmiWatcher is not null)
        {
            _wmiWatcher.Stop();
            _wmiWatcher.Dispose();
            _wmiWatcher = null;
        }

        if (_fsWatcher is not null)
        {
            _fsWatcher.Dispose();
            _fsWatcher = null;
        }
    }
}
