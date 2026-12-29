using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Xml;
using Newtonsoft.Json;

namespace CLF_Report
{
    public static class ConfigLoader
    {
        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SystemSetting.json");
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
    public class Config
    {
        public string ConnectionString { get; set; }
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
        public static string ConnectingString { get; set; } = "";
    }
}
