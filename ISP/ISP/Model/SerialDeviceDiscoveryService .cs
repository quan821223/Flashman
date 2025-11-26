using NLog;
using NLogLibrary1;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Wpf.Ui.Appearance;
namespace ISP.Model
{
	
    public class SerialDeviceDiscoveryService : IDisposable
	{
		private readonly SerialPortWatcher watcher;
		public event EventHandler<SerialDeviceInfo> SerialAdded;
		public event EventHandler<SerialDeviceInfo> SerialRemoved;
		public event EventHandler<SerialDeviceInfo> SerialUpdate;
		#region constructor
		public SerialDeviceDiscoveryService()
        {
			NLogLibrary1.LogHelper.Info("DeviceService Constructor");
			watcher = new SerialPortWatcher();
		}
		#endregion
		#region		events
		public void OnDeviceAdded(object sender, SerialDeviceInfo device) {
						 
		}
		public void OnDeviceRemoved(object sender, SerialDeviceInfo device)
		{

		}
		#endregion	events

		public void Dispose()
		{
			watcher?.Dispose();
		}
	}
}
