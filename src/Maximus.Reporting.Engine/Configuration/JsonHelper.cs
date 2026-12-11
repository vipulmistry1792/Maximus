using System;
using System.Collections.Generic;

#if NETFRAMEWORK
using System.Web.Script.Serialization;
#else
using System.Text.Json;
using System.Text.Json.Serialization;
#endif

namespace Maximus.Reporting.Engine.Configuration
{
    /// <summary>
    /// Zero-NuGet dual-TFM JSON helper. Uses inbox <c>JavaScriptSerializer</c> on .NET Framework 4.8
    /// (avoiding WinCC binding-redirect issues) and <c>System.Text.Json</c> on .NET 8+.
    /// </summary>
    public static class JsonHelper
    {
#if NETFRAMEWORK
        private static JavaScriptSerializer CreateSerializer() =>
            new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static string Serialize<T>(T value) => CreateSerializer().Serialize(value);

        public static T? Deserialize<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return default;
            return CreateSerializer().Deserialize<T>(json);
        }

        public static Dictionary<string, object?>? DeserializeObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var raw = CreateSerializer().DeserializeObject(json);
            return raw as Dictionary<string, object?> ?? ConvertDict(raw);
        }

        private static Dictionary<string, object?>? ConvertDict(object? obj)
        {
            if (obj is Dictionary<string, object> d)
            {
                var copy = new Dictionary<string, object?>(d.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var kv in d) copy[kv.Key] = kv.Value;
                return copy;
            }
            return null;
        }
#else
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

        public static T? Deserialize<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return default;
            return JsonSerializer.Deserialize<T>(json, Options);
        }

        public static Dictionary<string, object?>? DeserializeObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
            return ConvertElement(doc.RootElement) as Dictionary<string, object?>;
        }

        private static object? ConvertElement(JsonElement el)
        {
            switch (el.ValueKind)
            {
                case JsonValueKind.Object:
                    var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in el.EnumerateObject())
                        dict[prop.Name] = ConvertElement(prop.Value);
                    return dict;
                case JsonValueKind.Array:
                    var list = new List<object?>();
                    foreach (var item in el.EnumerateArray())
                        list.Add(ConvertElement(item));
                    return list;
                case JsonValueKind.String:
                    return el.GetString();
                case JsonValueKind.Number:
                    if (el.TryGetInt64(out var l)) return l;
                    if (el.TryGetDouble(out var d)) return d;
                    return el.GetRawText();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                default:
                    return null;
            }
        }
#endif
    }
}
