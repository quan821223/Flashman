using Microsoft.Win32;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading.Tasks;

namespace ISP.Model
{
    public class SerialPortScanner
    {
		#region		properties
		private const string PNP_ENTITY_CLASS = "Win32_PnPEntity";
		private const string PORTS_CLASS_GUID = "{4D36E978-E325-11CE-BFC1-08002BE10318}";
		private const string REGISTRY_BASE_PATH = "HKEY_LOCAL_MACHINE\\System\\CurrentControlSet\\Enum\\";
		private const string DEVICE_PARAMETERS = "\\Device Parameters";
		private const string PSWPNPDEVICEID = "USB\\VID_2184&PID_000A\\";
		private const string SUPERSERIESPNPDEVICEID = "FTDIBUS\\VID_0403+PID_6001";
		private const string PICODEVICE = "USB\\VID_2E8A&PID_000A&MI_00";
		private const string PORT_NAME_KEY = "PortName";
		#endregion	properties

		public SerialPortScanner()
        {
		}
		/// <summary>
		/// 獲取所有 FTDI 設備的 COM 端口資訊
		/// </summary>
		/// <returns>PortDeviceinfo 列表，包含所有找到的 COM 端口資訊</returns>
		public List<SerialDeviceInfo> EnumerateSerialDevices( )
		{
			var devices = new List<SerialDeviceInfo>();

			try
			{
				using var managementClass = new ManagementClass(PNP_ENTITY_CLASS);
				var ports = EnumeratePortsInternal(managementClass, testSystemGroup);
				devices.AddRange(ports);
				foreach (var item in IdentifiedDevice)
				{
					var matchedDevice = devices.FirstOrDefault(p => p.PortName == item.Key);
					if (matchedDevice == null)
						continue; // 安全跳過
								  // 如果是 SuperSerialDeviceInfo，可以繼續補充其他屬性
					if (matchedDevice.superDeviceType !=
						item.Value.superDeviceType)
					{
						matchedDevice.superDeviceType = item.Value.superDeviceType;

					}
				}
			}
			catch (ManagementException ex)
			{
				string errorMessage = $"獲取 COM 端口時發生管理異常: {ex.Message}";
				NLogLibrary1.LogHelper.Error(errorMessage);


				throw;
			}
			catch (Exception ex)
			{
				string errorMessage = $"獲取 COM 端口時發生未知錯誤: {ex.Message}";
				NLogLibrary1.LogHelper.Error(errorMessage);
				throw;
			}

			return devices;
		}
		/// <summary>
		/// 獲取所有符合條件的端口設備資訊
		/// </summary>
		private IEnumerable<SerialDeviceInfo> EnumeratePortsInternal(ManagementClass managementClass, TestSystemGroup testSystemGroup = TestSystemGroup.ALL)
		{
			var qery = managementClass.GetInstances()
				.Cast<ManagementObject>()
				.Where(IsPortsDevice)
				.Where(device => IsSupportedDevice(device, testSystemGroup)) // 傳入 testSystemGroup
				.Select(CreateSerialDeviceInfo)
				.Where(port => port != null);
			return qery;
		}
		/// <summary>
		/// 檢查設備是否為 FTDI 設備
		/// </summary>
		private bool IsSupportedDevice(ManagementObject device, TestSystemGroup testSystemGroup)
		{
			// 如果是 ALL，直接返回 true
			if (testSystemGroup == TestSystemGroup.ALL)
				return true;

			var deviceId = device.GetPropertyValue("PnPDeviceID")?.ToString();
			if (string.IsNullOrEmpty(deviceId))
				return false;

			if (DICFilterConfig.TryGetValue(testSystemGroup, out PortFilterConfig config))
			{
				if (config.ShowAll)
					return true;

				// 根據配置決定使用完全匹配還是部分匹配
				return config.PNPDevices.Any(pnpId =>
				{
					if (config.UsePartialMatch)
						return deviceId.Contains(pnpId, StringComparison.OrdinalIgnoreCase);
					else
						return deviceId.Equals(pnpId, StringComparison.OrdinalIgnoreCase);
				});
			}

			// 如果找不到對應的製造商設定，返回 false
			return false;
		}
		/// <summary>
		/// 檢查設備是否為端口設備
		/// </summary>
		private bool IsPortsDevice(ManagementObject device)
		{
			var guid = device.GetPropertyValue("ClassGuid")?.ToString();
			return !string.IsNullOrEmpty(guid) &&
				   guid.ToUpper() == PORTS_CLASS_GUID;
		}
		/// <summary>
		/// 從設備資訊中提取端口資訊
		/// </summary>
		private SerialDeviceInfo CreateSerialDeviceInfo(ManagementObject device)
		{
			try
			{
				var caption = device.GetPropertyValue("Caption")?.ToString();
				if (string.IsNullOrEmpty(caption))
					return null;

				var deviceId = device.GetPropertyValue("PnpDeviceID")?.ToString();
				if (string.IsNullOrEmpty(deviceId))
					return null;

				var registryPath = $"{REGISTRY_BASE_PATH}{deviceId}{DEVICE_PARAMETERS}";
				var portName = Registry.GetValue(registryPath, PORT_NAME_KEY, "")?.ToString();
				var brand = device.GetPropertyValue("Manufacturer")?.ToString()
				;
				if (string.IsNullOrEmpty(portName) || !portName.ToLower().Contains("com"))
					return null;
				SerialDeviceInfo qeut =
				 new SuperSerialDeviceInfo
				 {
					 FullPortName = caption,
					 PortName = ExtractPortNumber(caption),
					 PortBrand = brand,
					 CompatibleID = deviceId,
				 };

				return qeut;
			}
			catch (Exception ex)
			{
				string errorMessage = $"創建 SerialDeviceInfo 時發生錯誤: {ex.Message}";
				NLogLibrary1.LogHelper.Error(errorMessage);
				return null;
			}
		}

	}
}
