using System;
using System.IO;
using Newtonsoft.Json.Linq;

namespace Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

/// <summary>
/// Console mode values. The JSON value is a public config contract. Read during module initialization,
/// so this must not depend on WpfConfig or logging.
/// </summary>
public static class ConsoleModes
{
    public const string ConfigKey = "ConsoleMode";
    public const string Off = "Off";
    public const string AllocConsole = "AllocConsole";
    public const string Pipe = "Pipe";

    public static bool IsKnown(string value) => value == Off || value == AllocConsole || value == Pipe;

    /// <summary>Reads only the console mode from config.json; any failure falls back to the default.</summary>
    internal static string ReadFromConfig(string configPath)
    {
        try
        {
            if (!File.Exists(configPath)) return AllocConsole;
            var value = JObject.Parse(File.ReadAllText(configPath))[ConfigKey] as JValue;
            var text = value?.Value as string;
            return IsKnown(text) ? text : AllocConsole;
        }
        catch (Exception)
        {
            // ConfigManager.Load reports a malformed file later; console selection must never block startup.
            return AllocConsole;
        }
    }
}
