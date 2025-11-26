using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ISP.Model
{
    internal class SerialPortWatcher : IDisposable
	{

		private readonly Timer timer;
		public SerialPortWatcher() { 
			
		}
		public void Dispose()
		{

		}

	}
}
