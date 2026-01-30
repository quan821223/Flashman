using System.Collections.Generic;

namespace Flashman.Avalonia.Models;

public static class DeviceCatalog
{
    public static IReadOnlyList<DeviceDefinition> All { get; } = new List<DeviceDefinition>
    {
        new("SAMC2X", 256, 2048, true),
        new("SAME7X", 8192, 8192, false),
        new("SAME5X", 8192, 8192, true),
        new("SAMD5X", 8192, 8192, true),
        new("SAMG5X", 8192, 8192, false),
        new("SAMD1X", 256, 2048, true),
        new("SAMD2X", 256, 2048, true),
        new("SAMDA1", 256, 2048, true),
        new("SAML1X", 256, 2048, true),
        new("SAML2X", 256, 2048, true),
        new("SAMHA1", 256, 2048, true),
        new("SAMRH71", 256, 8192, false),
        new("SAMRH71EK_PROM", 4096, 8192, false),
        new("PIC32MK", 4096, 8192, false),
        new("PIC32MZ", 16384, 16384, false),
        new("PIC32MZW", 4096, 8192, false),
        new("PIC32MX", 1024, 4096, false),
        new("PIC32MM", 2048, 4096, false),
        new("PIC32CM", 256, 2048, true),
    };
}
