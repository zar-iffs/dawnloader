// Replaces the Windows-only JavaScriptSerializer: gives the same plain shapes the app already reads
// (Dictionary<string, object>, object[], string, long or double, bool, null).
using System.Collections.Generic;
using System.Text.Json;

namespace Dawnloader.Core
{
    public static class Json
    {
        public static object Parse(string text)
        {
            using (var doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true }))
                return Convert(doc.RootElement);
        }

        static object Convert(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    var d = new Dictionary<string, object>();
                    foreach (var p in e.EnumerateObject()) d[p.Name] = Convert(p.Value);
                    return d;
                case JsonValueKind.Array:
                    var l = new List<object>();
                    foreach (var x in e.EnumerateArray()) l.Add(Convert(x));
                    return l.ToArray();
                case JsonValueKind.String: return e.GetString();
                case JsonValueKind.Number:
                    long n; if (e.TryGetInt64(out n)) return n;
                    return e.GetDouble();
                case JsonValueKind.True: return true;
                case JsonValueKind.False: return false;
                default: return null;
            }
        }
    }
}
