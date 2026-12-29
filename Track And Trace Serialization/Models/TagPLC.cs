using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WPF_VisionControl.Models
{
    public class S7PLCTagIn
    {
        public bool ActiveCamera { get; set; }
        public bool ActivePrint { get; set; }
        public bool Online { get; set; }
        public bool Ux2Ready { get; set; }
        public bool ISConnected { get; set; }
        public bool ReqData { get; set; }
        public bool Finish { get; set; }
        public bool[] Reserved { get; set; } = new bool[9];
        public ushort JobID { get; set; }
        public ushort Result { get; set; }
        public int CameraDelay { get; set; }
        public int RejetDelay { get; set; }
        public int RejectTiming { get; set; }
        public char[] QRCode { get; set; } = new char[64];
        public char[] ReadString { get; set; } = new char[64];
        public int Total { get; set; }
        public int Pass { get; set; }
        public int Fail { get; set; }
        public int NR { get; set; }
        public int WR { get; set; }

    }
    public class S7PLCTagOut
    {
        public bool btnTrigger { get; set; }
        public bool btnReject { get; set; }
        public bool SetTime { get; set; }
        public bool btnPrint { get; set; }
        public bool RstCounter { get; set; }
        public bool SetData { get; set; }
        public bool Finish { get; set; }
        public bool SetJob { get; set; }
        public bool[] Reserved { get; set; } = new bool[8];
        public ushort JobID { get; set; }
        public ushort Result { get; set; }
        public int CameraDelay { get; set; }
        public int RejectDelay { get; set; }
        public int RejectTiming { get; set; }
        public char[] RefString { get; set; } = new char[64];
        public char[] UserData { get; set; } = new char[64];


    }
    internal static class AppPaths
    {
        public static readonly string Data = Directory.CreateDirectory(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "TrackAndTraceSerialization")).FullName;
    }
}
