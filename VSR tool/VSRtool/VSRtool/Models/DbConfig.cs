using System;
using System.IO;
using System.Text.Json;

namespace VSRtool.Models;

public class DbConfig
{
    public string Host { get; set; } = "10.43.30.71";
    public int Port { get; set; } = 5432;
    public string Database { get; set; } = "Environment";
    public string Username { get; set; } = "postgres";
    public string Password { get; set; } = "admin@123";
    public string Schema { get; set; } = "vsr";

    public string BuildConnectionString()
    {
        var cleanSchema = string.IsNullOrWhiteSpace(Schema) ? "vsr" : Schema.Trim();
        return $"Host={Host.Trim()};Port={Port};Database={Database.Trim()};Username={Username.Trim()};Password={Password};Search Path={cleanSchema},public;Timeout=15;Command Timeout=60;";
    }

    private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "saved_db_config.json");

    public static DbConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<DbConfig>(json);
                if (cfg != null) return cfg;
            }
        }
        catch { }

        return new DbConfig();
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch { }
    }
}
