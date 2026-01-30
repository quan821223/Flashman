using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Threading.Tasks;
using Flashman.Avalonia.Models;
using Flashman.Avalonia.Utilities;

namespace Flashman.Avalonia.Services;

public sealed class BootloaderClient
{
    private const byte BlCmdUnlock = 0xA0;
    private const byte BlCmdData = 0xA1;
    private const byte BlCmdVerify = 0xA2;
    private const byte BlCmdReset = 0xA3;
    private const byte BlCmdBkSwapReset = 0xA4;
    private const byte BlCmdDevCfgData = 0xA5;
    private const byte BlCmdReadVersion = 0xA6;

    private const byte BlRespOk = 0x50;
    private const byte BlRespError = 0x51;
    private const byte BlRespInvalid = 0x52;
    private const byte BlRespCrcOk = 0x53;
    private const byte BlRespCrcFail = 0x54;

    private const uint BlGuard = 0x5048434D;

    private readonly Action<string> _log;

    public BootloaderClient(Action<string> log)
    {
        _log = log;
    }

    public async Task ProgramAsync(BootloaderOptions options, IProgress<double> progress)
    {
        var device = DeviceCatalog.All.FirstOrDefault(d => d.Name.Equals(options.Device, StringComparison.OrdinalIgnoreCase));
        if (device is null)
        {
            throw new InvalidOperationException("Unknown device.");
        }

        var eraseSize = device.EraseSize;
        var bootloaderSize = device.BootloaderSize;

        if (device.Name.Equals("PIC32MX", StringComparison.OrdinalIgnoreCase))
        {
            if (options.SectorSize is null)
            {
                throw new InvalidOperationException("PIC32MX requires sector size.");
            }

            eraseSize = options.SectorSize.Value;
        }
        else if (options.SectorSize is not null)
        {
            _log("Sector size ignored for non-PIC32MX devices.");
        }

        var address = options.Address;
        if ((device.Name.StartsWith("SAM", StringComparison.OrdinalIgnoreCase) || device.Name.StartsWith("PIC32C", StringComparison.OrdinalIgnoreCase))
            && address < bootloaderSize && !options.AllowBootArea)
        {
            throw new InvalidOperationException("Address is inside bootloader area. Enable boot area writes to continue.");
        }

        if (!device.Name.StartsWith("SAM", StringComparison.OrdinalIgnoreCase) && !device.Name.StartsWith("PIC32C", StringComparison.OrdinalIgnoreCase) && options.AllowBootArea)
        {
            throw new InvalidOperationException("Boot area option is not supported on this device.");
        }

        if (options.SwapBanks && !(device.Name is "SAME5X" or "SAMD5X" or "PIC32MZ" or "PIC32MK"))
        {
            throw new InvalidOperationException("Bank swap is not supported on this device.");
        }

        if (device.Name is "PIC32MK" or "PIC32MZ")
        {
            address = address & ~(uint)(eraseSize - 1);
        }

        var data = await File.ReadAllBytesAsync(options.FilePath);
        var padded = PadToEraseSize(data, eraseSize);
        var crc = Crc32.Compute(padded);

        using var port = new SerialPort(options.PortName, options.BaudRate, options.Parity);
        port.ReadTimeout = 1000;
        port.WriteTimeout = 1000;
        port.Open();

        _log("Reading bootloader version...");
        var resp = SendRequest(port, BlCmdReadVersion, 0, Array.Empty<byte>());
        if (resp != BlRespOk)
        {
            throw new InvalidOperationException($"Read version failed (0x{resp:X2}).");
        }

        var versionMajor = ReadByte(port);
        var versionMinor = ReadByte(port);
        _log($"Bootloader version v{versionMajor}.{versionMinor}.");

        _log("Unlocking...");
        var unlockPayload = new byte[8];
        WriteUInt32(unlockPayload, 0, address);
        WriteUInt32(unlockPayload, 4, (uint)padded.Length);
        resp = SendRequest(port, BlCmdUnlock, 8, unlockPayload);
        if (resp != BlRespOk)
        {
            throw new InvalidOperationException($"Unlock failed (0x{resp:X2}).");
        }

        _log("Programming...");
        var blocks = Chunk(padded, eraseSize).ToList();
        var currentAddress = address;

        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var payload = new byte[4 + block.Length];
            WriteUInt32(payload, 0, currentAddress);
            Buffer.BlockCopy(block, 0, payload, 4, block.Length);

            resp = SendRequest(port, BlCmdData, (uint)(eraseSize + 4), payload);
            if (resp != BlRespOk)
            {
                throw new InvalidOperationException($"Program failed (0x{resp:X2}).");
            }

            currentAddress += (uint)eraseSize;
            progress.Report((i + 1) * 100.0 / blocks.Count);
        }

        _log("Verifying...");
        var crcPayload = new byte[4];
        WriteUInt32(crcPayload, 0, crc);
        resp = SendRequest(port, BlCmdVerify, 4, crcPayload);
        if (resp != BlRespCrcOk)
        {
            throw new InvalidOperationException($"CRC verify failed (0x{resp:X2}).");
        }

        if (!string.IsNullOrWhiteSpace(options.DevCfgPath))
        {
            if (!device.DevCfgSupported)
            {
                _log("Device configuration programming is not supported for this device.");
            }
            else
            {
                _log("Sending device configuration bits...");
                SendDeviceConfigurations(options.DevCfgPath!, port, eraseSize);
            }
        }

        _log("Resetting...");
        resp = options.SwapBanks
            ? SendRequest(port, BlCmdBkSwapReset, 16, new byte[4])
            : SendRequest(port, BlCmdReset, 16, new byte[4]);

        if (resp != BlRespOk)
        {
            throw new InvalidOperationException($"Reset failed (0x{resp:X2}).");
        }

        _log("Done.");
    }

    private static byte SendRequest(SerialPort port, byte cmd, uint size, byte[] data)
    {
        var req = new byte[4 + 4 + 1 + data.Length];
        WriteUInt32(req, 0, BlGuard);
        WriteUInt32(req, 4, size);
        req[8] = cmd;
        Buffer.BlockCopy(data, 0, req, 9, data.Length);

        port.Write(req, 0, req.Length);

        for (var i = 0; i < 3; i++)
        {
            var resp = TryReadByte(port);
            if (resp.HasValue)
            {
                return resp.Value;
            }

            System.Threading.Thread.Sleep(200);
        }

        throw new InvalidOperationException("No response from device.");
    }

    private static byte ReadByte(SerialPort port)
    {
        var value = port.ReadByte();
        if (value < 0)
        {
            throw new InvalidOperationException("No response from device.");
        }

        return (byte)value;
    }

    private static byte? TryReadByte(SerialPort port)
    {
        try
        {
            var value = port.ReadByte();
            return value < 0 ? null : (byte)value;
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    private static void WriteUInt32(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value & 0xFF);
        buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
        buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
    }

    private static byte[] PadToEraseSize(byte[] data, int eraseSize)
    {
        if (data.Length % eraseSize == 0)
        {
            return data;
        }

        var padded = new byte[(data.Length / eraseSize + 1) * eraseSize];
        Buffer.BlockCopy(data, 0, padded, 0, data.Length);
        for (var i = data.Length; i < padded.Length; i++)
        {
            padded[i] = 0xFF;
        }

        return padded;
    }

    private static IEnumerable<byte[]> Chunk(byte[] data, int size)
    {
        for (var i = 0; i < data.Length; i += size)
        {
            var chunk = new byte[size];
            Buffer.BlockCopy(data, i, chunk, 0, size);
            yield return chunk;
        }
    }

    private static void SendDeviceConfigurations(string path, SerialPort port, int eraseSize)
    {
        using var reader = new StreamReader(path);
        var data = new List<byte>();
        uint rowStart = 0;

        while (!reader.EndOfStream)
        {
            var line = reader.ReadLine();
            if (line is null)
            {
                break;
            }

            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("ROW_START", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2 || !uint.TryParse(parts[1].Replace("0x", ""), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address))
                {
                    throw new InvalidOperationException("Invalid ROW_START address in devcfg file.");
                }

                rowStart = address & ~(uint)(eraseSize - 1);
                var prefixBytes = (int)(address - rowStart);
                for (var i = 0; i < prefixBytes; i++)
                {
                    data.Add(0xFF);
                }
            }
            else if (line.Equals("ROW_END", StringComparison.OrdinalIgnoreCase))
            {
                while (data.Count % eraseSize != 0)
                {
                    data.Add(0xFF);
                }

                var blocks = data.Chunk(eraseSize).ToList();
                foreach (var block in blocks)
                {
                    var payload = new byte[4 + block.Length];
                    WriteUInt32(payload, 0, rowStart);
                    Buffer.BlockCopy(block, 0, payload, 4, block.Length);

                    var resp = SendRequest(port, BlCmdDevCfgData, (uint)(eraseSize + 4), payload);
                    if (resp == BlRespInvalid)
                    {
                        throw new InvalidOperationException("Device configuration programming is not supported on this target.");
                    }

                    if (resp != BlRespOk)
                    {
                        throw new InvalidOperationException($"DevCfg programming failed (0x{resp:X2}).");
                    }

                    rowStart += (uint)eraseSize;
                }

                data.Clear();
            }
            else
            {
                if (!uint.TryParse(line.Replace("0x", ""), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
                {
                    throw new InvalidOperationException("Invalid device configuration value.");
                }

                data.Add((byte)(value & 0xFF));
                data.Add((byte)((value >> 8) & 0xFF));
                data.Add((byte)((value >> 16) & 0xFF));
                data.Add((byte)((value >> 24) & 0xFF));
            }
        }
    }
}
