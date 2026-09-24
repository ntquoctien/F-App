using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json.Nodes;

namespace FarmDoku.Generator.Documents;

public static class DocumentCodec
{
    // Every projected property must be present, even if its value legitimately is null.
    // This prevents incomplete evidence from silently becoming default zero/empty values.
    private static JsonSerializerOptions CreateOptions(bool strict)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        if (strict) resolver.Modifiers.Add(info =>
        {
            if (info.Type.Namespace == typeof(LevelDocument).Namespace && info.Kind == JsonTypeInfoKind.Object)
                foreach (var p in info.Properties.Where(p => p.Set != null)) p.IsRequired = true;
        });
        return new()
        {
            IncludeFields = true, WriteIndented = true, TypeInfoResolver = resolver,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            Converters = { new FloatBits(), new DoubleBits() }
        };
    }
    public static JsonSerializerOptions Options { get; } = CreateOptions(true);
    private static readonly JsonSerializerOptions ProjectionOptions = CreateOptions(false);
    public static T Project<T>(object value) => JsonSerializer.Deserialize<T>(
        JsonSerializer.Serialize(value, value.GetType(), ProjectionOptions), Options)!;
    public static string EvidenceJson(object value) => JsonSerializer.Serialize(value, value.GetType(), ProjectionOptions);
    public static string Encode(LevelDocument document) { document.Validate(); return JsonSerializer.Serialize(document, Options); }
    public static LevelDocument Decode(string json)
    {
        var node = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidDataException("Empty document.");
        var version = node[nameof(LevelDocument.SchemaVersion)]?.GetValue<int>() ??
            throw new InvalidDataException("Unknown or missing LevelDocument schema version.");
        if (version == 1)
        {
            node[nameof(LevelDocument.AuthoringSource)] = (int)AuthoringSource.Auto;
            node[nameof(LevelDocument.ReviewStatus)] = (int)ReviewStatus.Unreviewed;
            node[nameof(LevelDocument.Tags)] = new JsonArray();
            version = 2;
        }
        if (version == 2)
        {
            node[nameof(LevelDocument.ManualEvidence)] = null;
            node[nameof(LevelDocument.SchemaVersion)] = 3;
            version = 3;
        }
        if (version == 3)
        {
            node[nameof(LevelDocument.ManualCompletionStatus)] = (int)ManualCompletionStatus.Complete;
            node[nameof(LevelDocument.ManualDraft)] = null;
            node[nameof(LevelDocument.SchemaVersion)] = 4;
            version = 4;
        }
        if (version == 4)
        {
            var result = node[nameof(LevelDocument.Result)]?.AsObject();
            if (result != null && node[nameof(LevelDocument.AuthoringSource)]?.GetValue<int>() == (int)AuthoringSource.Auto)
            {
                var size = result[nameof(LogicFirstGenerationResultSnapshot.Data)]?["BoardSize"]?["x"]?.GetValue<int>()
                    ?? throw new InvalidDataException("Legacy Auto document is missing board size.");
                node[nameof(LevelDocument.AutoRegionDisplayColors)] = new JsonArray(
                    Enumerable.Range(0, size).Select(index => (JsonNode?)LevelDocument.DefaultRegionColor(index)).ToArray());
            }
            else node[nameof(LevelDocument.AutoRegionDisplayColors)] = null;
            node[nameof(LevelDocument.SchemaVersion)] = 5;
            version = 5;
        }
        if (version == 5)
        {
            var draft = node[nameof(LevelDocument.ManualDraft)]?.AsObject();
            if (draft != null) draft[nameof(ManualDraftSnapshot.SelectedDifficulty)] = (int)ManualSelectedDifficulty.Unassigned;
            node[nameof(LevelDocument.SchemaVersion)] = LevelDocument.CurrentSchemaVersion;
            version = LevelDocument.CurrentSchemaVersion;
        }
        if (version != LevelDocument.CurrentSchemaVersion)
            throw new InvalidDataException("Unknown or missing LevelDocument schema version.");
        var document = JsonSerializer.Deserialize<LevelDocument>(node.ToJsonString(), Options) ?? throw new InvalidDataException("Empty document.");
        document.MigrateLegacyManual();
        document.Validate();
        return document;
    }
    private sealed class FloatBits : JsonConverter<float>
    {
        public override float Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
        {
            var s = r.GetString();
            if (s?.Length != 12 || !s.StartsWith("f32:", StringComparison.Ordinal) ||
                !uint.TryParse(s.AsSpan(4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bits)) throw new JsonException("Invalid f32 bits.");
            return BitConverter.Int32BitsToSingle(unchecked((int)bits));
        }
        public override void Write(Utf8JsonWriter w, float v, JsonSerializerOptions o) =>
            w.WriteStringValue("f32:" + BitConverter.SingleToInt32Bits(v).ToString("X8", CultureInfo.InvariantCulture));
    }
    private sealed class DoubleBits : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
        {
            var s = r.GetString();
            if (s?.Length != 20 || !s.StartsWith("f64:", StringComparison.Ordinal) ||
                !ulong.TryParse(s.AsSpan(4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bits)) throw new JsonException("Invalid f64 bits.");
            return BitConverter.Int64BitsToDouble(unchecked((long)bits));
        }
        public override void Write(Utf8JsonWriter w, double v, JsonSerializerOptions o) =>
            w.WriteStringValue("f64:" + BitConverter.DoubleToInt64Bits(v).ToString("X16", CultureInfo.InvariantCulture));
    }
}
