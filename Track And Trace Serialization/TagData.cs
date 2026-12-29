using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using Newtonsoft.Json;

namespace TrackAndTraceSerialization
{
    /// <summary>
    /// Represents the input assembly from the Cognex camera.
    /// </summary>
    
    public class PLCTagInput
    {
        public bool TriggerReady { get; set; }
        public bool RejectReady { get; set; }
        public bool ConveyorRunning { get; set; }
        public bool Req_Data { get; set; }
        public bool UpdateBit { get; set; }
        public bool Alarm { get; set; }
        public bool[] Reserved_1 { get; set; } = new bool[10];
        public ushort CameraResult { get; set; }
        public ushort ConveyorStatus { get; set; }
        public ushort InputFrequency { get; set; }
        public ushort OutputFrequency { get; set; }
        public ushort DelayCamera { get; set; }
        public ushort DelayIJP { get; set; }
        public ushort DelayReject { get; set; }
        public ushort TimingReject { get; set; }
        public ushort RepeatIJPPrint { get; set; }
        public ushort Ref_Len { get; set; }
        public ushort[] Total { get; set; } = new ushort[2];
        public ushort[] Pass { get; set; } = new ushort[2];
        public ushort[] Fail { get; set; } = new ushort[2];
        public ushort[] WrongCode { get; set; } = new ushort[2];
        public ushort[] NotReady { get; set; } = new ushort[2];
        public ushort[] Ref_Data { get; set; } = new ushort[17];
        public ushort[] InspectionData { get; set; } = new ushort[32];
    }
    public class PLCTagOutput
    {
        public bool TriggerEnable { get; set; }
        public bool RejectEnable { get; set; }
        public bool IJPEnable { get; set; }
        public bool SetTime { get; set; }
        public bool ConveyorON { get; set; }
        public bool Rst_Alarm { get; set; }
        public bool Rst_Counter { get; set; }
        public bool Set_UserData { get; set; }
        public bool WF_Connected { get; set; }
        public bool StartSystem { get; set; }
        public bool[] Reserved { get; set; } = new bool[6];
        public ushort CameraResult { get; set; }
        public ushort InputFrequency { get; set; }
        public ushort DelayCamera { get; set; }
        public ushort DelayIJP { get; set; }
        public ushort DelayReject { get; set; }
        public ushort TimingReject { get; set; }
        public ushort RepeatIJPPrint { get; set; }
        public ushort[] UserData { get; set; } = new ushort[32];
    }
   
    /// <summary>
    /// Provides mapping utilities between byte arrays and tag data objects.
    /// </summary>
    public static class DataMapper
    {
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertyCache = new ConcurrentDictionary<Type, PropertyInfo[]>();

        /// <summary>
        /// Maps a byte array to the target object's properties by bit order.
        /// </summary>
        /// <param name="target">The target object to populate.</param>
        /// <param name="sourceData">The source byte array.</param>
        public static void ArrayByteToTarget(object target, byte[] sourceData)
        {
            if (target == null || sourceData == null)
                throw new ArgumentNullException();

            // Bước 1: Chuyển byte[] thành bool[] (bit array)
            bool[] bitArray = ToBitArray(sourceData);

            // Bước 2: Gán dữ liệu từ bitArray theo thứ tự
            PropertyInfo[] properties = GetCachedProperties(target.GetType());
            int readBitIndex = 0;

            foreach (PropertyInfo property in properties)
            {
                Type type = property.PropertyType;

                if (type == typeof(bool))
                {
                    if (readBitIndex < bitArray.Length)
                        property.SetValue(target, bitArray[readBitIndex++]);
                }
                else if (type == typeof(bool[]))
                {
                    bool[] arr = (bool[])property.GetValue(target);
                    int len = arr.Length;
                    if (readBitIndex + len <= bitArray.Length)
                    {
                        Array.Copy(bitArray, readBitIndex, arr, 0, len);
                        readBitIndex += len;
                    }
                }
                else if (type == typeof(byte))
                {
                    if (readBitIndex + 8 <= bitArray.Length)
                    {
                        byte value = 0;
                        for (int b = 0; b < 8; b++)
                            if (bitArray[readBitIndex + b])
                                value |= (byte)(1 << b);
                        property.SetValue(target, value);
                        readBitIndex += 8;
                    }
                }
                else if (type == typeof(byte[]))
                {
                    byte[] arr = (byte[])property.GetValue(target);
                    int len = arr.Length;

                    for (int i = 0; i < len; i++)
                    {
                        if (readBitIndex + 8 <= bitArray.Length)
                        {
                            byte value = 0;
                            for (int b = 0; b < 8; b++)
                                if (bitArray[readBitIndex + b])
                                    value |= (byte)(1 << b);
                            arr[i] = value;
                            readBitIndex += 8;
                        }
                    }
                }
                else if (type == typeof(ushort))
                {
                    if (readBitIndex + 16 <= bitArray.Length)
                    {
                        ushort value = 0;
                        for (int b = 0; b < 16; b++)
                            if (bitArray[readBitIndex + b])
                                value |= (ushort)(1 << b);
                        property.SetValue(target, value);
                        readBitIndex += 16;
                    }
                }
                else if (type == typeof(ushort[]))
                {
                    ushort[] arr = (ushort[])property.GetValue(target);
                    int len = arr.Length;

                    for (int i = 0; i < len; i++)
                    {
                        if (readBitIndex + 16 <= bitArray.Length)
                        {
                            ushort value = 0;
                            for (int b = 0; b < 16; b++)
                                if (bitArray[readBitIndex + b])
                                    value |= (ushort)(1 << b);
                            arr[i] = value;
                            readBitIndex += 16;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Converts an object's properties to a byte array by bit order.
        /// </summary>
        /// <param name="source">The source object to convert.</param>
        /// <param name="ByteLength">The length of the resulting byte array.</param>
        /// <returns>A byte array representing the object's properties.</returns>
        public static byte[] TargetToArrayByte(object source, int ByteLength)
        {
            if (source == null)
                throw new ArgumentNullException();

            // Tối đa số bit có thể lưu vào mảng byte
            int totalBits = ByteLength * 8;
            bool[] bitArray = new bool[totalBits];
            int writeBitIndex = 0;

            PropertyInfo[] properties = GetCachedProperties(source.GetType());

            foreach (PropertyInfo property in properties)
            {
                Type type = property.PropertyType;

                if (type == typeof(bool))
                {
                    if (writeBitIndex < totalBits)
                    {
                        bool value = (bool)property.GetValue(source);
                        bitArray[writeBitIndex++] = value;
                    }
                }
                else if (type == typeof(bool[]))
                {
                    bool[] arr = (bool[])property.GetValue(source);
                    foreach (bool b in arr)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = b;
                    }
                }
                else if (type == typeof(byte))
                {
                    byte value = (byte)property.GetValue(source);
                    for (int b = 0; b < 8; b++)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = (value & (1 << b)) != 0;
                    }
                }
                else if (type == typeof(byte[]))
                {
                    byte[] arr = (byte[])property.GetValue(source);
                    foreach (byte val in arr)
                    {
                        for (int b = 0; b < 8; b++)
                        {
                            if (writeBitIndex < totalBits)
                                bitArray[writeBitIndex++] = (val & (1 << b)) != 0;
                        }
                    }
                }
                else if (type == typeof(ushort))
                {
                    ushort value = (ushort)property.GetValue(source);
                    for (int b = 0; b < 16; b++)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = (value & (1 << b)) != 0;
                    }
                }
                else if (type == typeof(ushort[]))
                {
                    ushort[] arr = (ushort[])property.GetValue(source);
                    foreach (ushort val in arr)
                    {
                        for (int b = 0; b < 16; b++)
                        {
                            if (writeBitIndex < totalBits)
                                bitArray[writeBitIndex++] = (val & (1 << b)) != 0;
                        }
                    }
                }
            }

            // Chuyển bitArray về mảng byte[]
            byte[] result = new byte[ByteLength];
            for (int i = 0; i < ByteLength; i++)
            {
                byte value = 0;
                for (int b = 0; b < 8; b++)
                {
                    int bitPos = i * 8 + b;
                    if (bitPos < bitArray.Length && bitArray[bitPos])
                    {
                        value |= (byte)(1 << b);
                    }
                }
                result[i] = value;
            }

            return result;
        }
        public static void ArrayUshortToTarget(object target, ushort[] sourceData)
        {
            if (target == null || sourceData == null)
                throw new ArgumentNullException();

            // Bước 1: Chuyển ushort[] thành bool[] (bit array)
            bool[] bitArray = ToBitArray(sourceData);

            // Bước 2: Gán dữ liệu từ bitArray theo thứ tự
            PropertyInfo[] properties = GetCachedProperties(target.GetType());
            int readBitIndex = 0;

            foreach (PropertyInfo property in properties)
            {
                Type type = property.PropertyType;

                if (type == typeof(bool))
                {
                    if (readBitIndex < bitArray.Length)
                        property.SetValue(target, bitArray[readBitIndex++]);
                }
                else if (type == typeof(bool[]))
                {
                    bool[] arr = (bool[])property.GetValue(target);
                    int len = arr.Length;
                    if (readBitIndex + len <= bitArray.Length)
                    {
                        Array.Copy(bitArray, readBitIndex, arr, 0, len);
                        readBitIndex += len;
                    }
                }
                else if (type == typeof(byte))
                {
                    if (readBitIndex + 8 <= bitArray.Length)
                    {
                        byte value = 0;
                        for (int b = 0; b < 8; b++)
                            if (bitArray[readBitIndex + b])
                                value |= (byte)(1 << b);
                        property.SetValue(target, value);
                        readBitIndex += 8;
                    }
                }
                else if (type == typeof(byte[]))
                {
                    byte[] arr = (byte[])property.GetValue(target);
                    int len = arr.Length;

                    for (int i = 0; i < len; i++)
                    {
                        if (readBitIndex + 8 <= bitArray.Length)
                        {
                            byte value = 0;
                            for (int b = 0; b < 8; b++)
                                if (bitArray[readBitIndex + b])
                                    value |= (byte)(1 << b);
                            arr[i] = value;
                            readBitIndex += 8;
                        }
                    }
                }
                else if (type == typeof(ushort))
                {
                    if (readBitIndex + 16 <= bitArray.Length)
                    {
                        ushort value = 0;
                        for (int b = 0; b < 16; b++)
                            if (bitArray[readBitIndex + b])
                                value |= (ushort)(1 << b);
                        property.SetValue(target, value);
                        readBitIndex += 16;
                    }
                }
                else if (type == typeof(ushort[]))
                {
                    ushort[] arr = (ushort[])property.GetValue(target);
                    int len = arr.Length;

                    for (int i = 0; i < len; i++)
                    {
                        if (readBitIndex + 16 <= bitArray.Length)
                        {
                            ushort value = 0;
                            for (int b = 0; b < 16; b++)
                                if (bitArray[readBitIndex + b])
                                    value |= (ushort)(1 << b);
                            arr[i] = value;
                            readBitIndex += 16;
                        }
                    }
                }
            }
        }
        public static ushort[] TargetToArrayUshort(object source, int WordLength)
        {
            if (source == null)
                throw new ArgumentNullException();

            // Tối đa số bit có thể lưu vào mảng byte
            int totalBits = WordLength * 16;
            bool[] bitArray = new bool[totalBits];
            int writeBitIndex = 0;

            PropertyInfo[] properties = GetCachedProperties(source.GetType());

            foreach (PropertyInfo property in properties)
            {
                Type type = property.PropertyType;

                if (type == typeof(bool))
                {
                    if (writeBitIndex < totalBits)
                    {
                        bool value = (bool)property.GetValue(source);
                        bitArray[writeBitIndex++] = value;
                    }
                }
                else if (type == typeof(bool[]))
                {
                    bool[] arr = (bool[])property.GetValue(source);
                    foreach (bool b in arr)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = b;
                    }
                }
                else if (type == typeof(byte))
                {
                    byte value = (byte)property.GetValue(source);
                    for (int b = 0; b < 8; b++)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = (value & (1 << b)) != 0;
                    }
                }
                else if (type == typeof(byte[]))
                {
                    byte[] arr = (byte[])property.GetValue(source);
                    foreach (byte val in arr)
                    {
                        for (int b = 0; b < 8; b++)
                        {
                            if (writeBitIndex < totalBits)
                                bitArray[writeBitIndex++] = (val & (1 << b)) != 0;
                        }
                    }
                }
                else if (type == typeof(ushort))
                {
                    ushort value = (ushort)property.GetValue(source);
                    for (int b = 0; b < 16; b++)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = (value & (1 << b)) != 0;
                    }
                }
                else if (type == typeof(ushort[]))
                {
                    ushort[] arr = (ushort[])property.GetValue(source);
                    foreach (ushort val in arr)
                    {
                        for (int b = 0; b < 16; b++)
                        {
                            if (writeBitIndex < totalBits)
                                bitArray[writeBitIndex++] = (val & (1 << b)) != 0;
                        }
                    }
                }
            }

            // Chuyển bitArray về mảng byte[]
            ushort[] result = new ushort[WordLength];
            for (int i = 0; i < WordLength; i++)
            {
                ushort value = 0;
                for (int b = 0; b < 16; b++)
                {
                    int bitPos = i * 16 + b;
                    if (bitPos < bitArray.Length && bitArray[bitPos])
                    {
                        value |= (ushort)(1 << b);
                    }
                }
                result[i] = value;
            }

            return result;
        }
        public static bool[] TargetToArrayBool(object source, int totalBits)
        {
            if (source == null)
                throw new ArgumentNullException();

            
            bool[] bitArray = new bool[totalBits];
            int writeBitIndex = 0;

            PropertyInfo[] properties = GetCachedProperties(source.GetType());

            foreach (PropertyInfo property in properties)
            {
                Type type = property.PropertyType;

                if (type == typeof(bool))
                {
                    if (writeBitIndex < totalBits)
                    {
                        bool value = (bool)property.GetValue(source);
                        bitArray[writeBitIndex++] = value;
                    }
                }
                else if (type == typeof(bool[]))
                {
                    bool[] arr = (bool[])property.GetValue(source);
                    foreach (bool b in arr)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = b;
                    }
                }
                else if (type == typeof(byte))
                {
                    byte value = (byte)property.GetValue(source);
                    for (int b = 0; b < 8; b++)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = (value & (1 << b)) != 0;
                    }
                }
                else if (type == typeof(byte[]))
                {
                    byte[] arr = (byte[])property.GetValue(source);
                    foreach (byte val in arr)
                    {
                        for (int b = 0; b < 8; b++)
                        {
                            if (writeBitIndex < totalBits)
                                bitArray[writeBitIndex++] = (val & (1 << b)) != 0;
                        }
                    }
                }
                else if (type == typeof(ushort))
                {
                    ushort value = (ushort)property.GetValue(source);
                    for (int b = 0; b < 16; b++)
                    {
                        if (writeBitIndex < totalBits)
                            bitArray[writeBitIndex++] = (value & (1 << b)) != 0;
                    }
                }
                else if (type == typeof(ushort[]))
                {
                    ushort[] arr = (ushort[])property.GetValue(source);
                    foreach (ushort val in arr)
                    {
                        for (int b = 0; b < 16; b++)
                        {
                            if (writeBitIndex < totalBits)
                                bitArray[writeBitIndex++] = (val & (1 << b)) != 0;
                        }
                    }
                }
            }

            // If you want to trim the array to the actual number of bits written:
            // return bitArray.Take(writeBitIndex).ToArray();

            return bitArray;
        }
        public static void ArrayBoolToTarget(object target, bool[] bitArray)
        {
            if (target == null || bitArray == null)
                throw new ArgumentNullException();

            PropertyInfo[] properties = GetCachedProperties(target.GetType());
            int readBitIndex = 0;

            foreach (PropertyInfo property in properties)
            {
                Type type = property.PropertyType;

                if (type == typeof(bool))
                {
                    if (readBitIndex < bitArray.Length)
                        property.SetValue(target, bitArray[readBitIndex++]);
                }
                else if (type == typeof(bool[]))
                {
                    bool[] arr = (bool[])property.GetValue(target);
                    int len = arr.Length;
                    if (readBitIndex + len <= bitArray.Length)
                    {
                        Array.Copy(bitArray, readBitIndex, arr, 0, len);
                        readBitIndex += len;
                    }
                }
                else if (type == typeof(byte))
                {
                    if (readBitIndex + 8 <= bitArray.Length)
                    {
                        byte value = 0;
                        for (int b = 0; b < 8; b++)
                            if (bitArray[readBitIndex + b])
                                value |= (byte)(1 << b);
                        property.SetValue(target, value);
                        readBitIndex += 8;
                    }
                }
                else if (type == typeof(byte[]))
                {
                    byte[] arr = (byte[])property.GetValue(target);
                    int len = arr.Length;

                    for (int i = 0; i < len; i++)
                    {
                        if (readBitIndex + 8 <= bitArray.Length)
                        {
                            byte value = 0;
                            for (int b = 0; b < 8; b++)
                                if (bitArray[readBitIndex + b])
                                    value |= (byte)(1 << b);
                            arr[i] = value;
                            readBitIndex += 8;
                        }
                    }
                }
                else if (type == typeof(ushort))
                {
                    if (readBitIndex + 16 <= bitArray.Length)
                    {
                        ushort value = 0;
                        for (int b = 0; b < 16; b++)
                            if (bitArray[readBitIndex + b])
                                value |= (ushort)(1 << b);
                        property.SetValue(target, value);
                        readBitIndex += 16;
                    }
                }
                else if (type == typeof(ushort[]))
                {
                    ushort[] arr = (ushort[])property.GetValue(target);
                    int len = arr.Length;

                    for (int i = 0; i < len; i++)
                    {
                        if (readBitIndex + 16 <= bitArray.Length)
                        {
                            ushort value = 0;
                            for (int b = 0; b < 16; b++)
                                if (bitArray[readBitIndex + b])
                                    value |= (ushort)(1 << b);
                            arr[i] = value;
                            readBitIndex += 16;
                        }
                    }
                }
            }
        }
        /// <summary>
        /// Caches the properties of a type for performance.
        /// </summary>
        /// <param name="type">The type to cache properties for.</param>
        /// <returns>An array of PropertyInfo objects.</returns>
        private static PropertyInfo[] GetCachedProperties(Type type)
        {
            return PropertyCache.GetOrAdd(type, t => t.GetProperties());
        }

        private static bool[] ToBitArray(byte[] data)
        {
            var bitArray = new bool[data.Length * 8];
            int bitIndex = 0;
            for (int i = 0; i < data.Length; i++)
                for (int b = 0; b < 8; b++)
                    bitArray[bitIndex++] = (data[i] & (1 << b)) != 0;
            return bitArray;
        }

        private static bool[] ToBitArray(ushort[] data)
        {
            var bitArray = new bool[data.Length * 16];
            int bitIndex = 0;
            for (int i = 0; i < data.Length; i++)
                for (int b = 0; b < 16; b++)
                    bitArray[bitIndex++] = (data[i] & (1 << b)) != 0;
            return bitArray;
        }
    }
    internal static class AppPaths
    {
        public static readonly string Data = Directory.CreateDirectory(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "TrackAndTraceSerialization")).FullName;
    }
    public static class ConfigLoader
    {
        private static readonly string ConfigPath = Path.Combine(AppPaths.Data, "SystemSetting.json");
        public static void CreateDefault()
        {
            if (File.Exists(ConfigPath)) return;   // không ghi đè cấu hình đã có

            Save(new Config
            {
                ConnectionString = @"Data Source=(local)\SQLEXPRESS;Initial Catalog=TEN_DATABASE;Integrated Security=True",
                SyncPushPath = "",
                IP_PLC = "192.168.0.10",
                Port_PLC = 502,
                IP_Camera = "192.168.0.5",
                Port_Camera = 23,
                PlantCode = "",
                LineCode = ""
            });
        }
        public static Config Load()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    throw new FileNotFoundException($"File {ConfigPath} doesn't exist.");
                }

                string jsonContent = File.ReadAllText(ConfigPath);
                Config config = JsonConvert.DeserializeObject<Config>(jsonContent);

                if (config == null)
                {
                    throw new InvalidOperationException("Failed to deserialize the config file.");
                }

                return config;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading config: {ex.Message}");
                throw;
            }
        }
        public static void Save(Config config)
        {
            try
            {
                string jsonContent = JsonConvert.SerializeObject(config, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(ConfigPath, jsonContent);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving config: {ex.Message}");
                throw;
            }
        }
    }
    public static class RunningLoader
    {
        private static readonly string ConfigPath = Path.Combine(AppPaths.Data, "RunningInfor.json");
        public static RunningInfor Load()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    throw new FileNotFoundException($"File {ConfigPath} doesn't exist.");
                }

                string jsonContent = File.ReadAllText(ConfigPath);
                RunningInfor runninginfor = JsonConvert.DeserializeObject<RunningInfor>(jsonContent);

                if (runninginfor == null)
                {
                    throw new InvalidOperationException("Failed to deserialize the running file.");
                }

                return runninginfor;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading config: {ex.Message}");
                throw;
            }
        }
        public static void Save(RunningInfor runninginfor)
        {
            try
            {
                string jsonContent = JsonConvert.SerializeObject(runninginfor, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(ConfigPath, jsonContent);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving config: {ex.Message}");
                throw;
            }
        }
        public static void CreateDefault()
        {
            if (File.Exists(ConfigPath)) return;

            var defaults = new RunningInfor
            {
                IsRunning = false,
                reportID = 0,
                processID = 0,
                productCode ="",
                productName = "",
                digitCode = "",
                dimension = "",
                category = "",
                lotNo = "",
                Site = "",
                Line = "",
                Version = "",
                delay_time = 0
                
            };

            Save(defaults);
            Console.WriteLine($"Default config created at: {ConfigPath}");
        }
    }
    public class Config
    {
        public string ConnectionString { get; set; }
        public string SyncPushPath { get; set; }
        public string IP_PLC { get; set; }
        public int Port_PLC { get; set; }
        public string IP_Camera { get; set; }
        public int Port_Camera { get; set; }
        public string PlantCode { get; set; }
        public string LineCode { get; set; }
    }
    public static class userinfor
    {   public static string Username { get; set; } = "Operator";
        public static int UserID { get; set; } = 0;
        public static string Fullname { get; set; } = "System";
        public static string Role { get; set; } = "Operator";
    }
    public class RunningInfor
    {
        public bool IsRunning { get; set; } = false;
        public int reportID { get; set; } = 0;
        public int processID { get; set; } = 0;
        public string productCode { get; set; } = "";
        public string productName { get; set; } = "";
        public string digitCode { get; set; } = "";
        public string dimension { get; set; } = "";
        public string category { get; set; } = "";
        public string lotNo { get; set; } = "";
        public string Site { get; set; } = "";
        public string Line { get; set; } = "";
        public string Version { get; set; } = "";
        public int delay_time { get; set; } = 0;
    }
}
