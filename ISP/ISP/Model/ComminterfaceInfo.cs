using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ISP.Model
{
    public class ComminterfaceInfo
    {
        public virtual string Name { get; set; }
    }

    public class SerialDeviceInfo : ComminterfaceInfo
    {
        public override string Name { get; set; }
        public string FullName { get; set; }
        public int BaudRate { get; set; }
        public int DataBits { get; set; }
        public int StopBits { get; set; }
        public string Parity { get; set; }
	}

}
