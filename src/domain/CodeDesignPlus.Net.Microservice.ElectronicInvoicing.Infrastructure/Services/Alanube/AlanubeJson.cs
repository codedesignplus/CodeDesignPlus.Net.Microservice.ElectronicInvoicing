using System.Globalization;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Services.Alanube;

/// <summary>
/// How this service reads and writes the JSON of Alanube.
/// </summary>
/// <remarks>
/// The bodies are read as they came: the dates stay texts (a date of Alanube carries the offset of the issue, and turning
/// it into a <see cref="DateTime"/> would move it to another day) and the numbers with decimals stay decimals.
/// </remarks>
public static class AlanubeJson
{
    /// <summary>
    /// Reads a body.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>The JSON of the body.</returns>
    /// <exception cref="JsonException">Thrown when the body is not JSON or carries more than one value.</exception>
    public static JToken Parse(string body)
    {
        using var reader = new JsonTextReader(new StringReader(body))
        {
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Decimal
        };

        var root = JToken.ReadFrom(reader);

        while (reader.Read())
        {
            if (reader.TokenType != JsonToken.Comment)
            {
                throw new JsonReaderException("The body carries more than one value.");
            }
        }

        return root;
    }

    /// <summary>
    /// Writes a body as it is sent: in one line, with the numbers and the texts written as this service always wrote them.
    /// </summary>
    /// <remarks>
    /// The bytes matter beyond the meaning: the idempotency key of a document and the fingerprint of the webhooks are
    /// derived from them, so a body written another way would send a document already received under another key. A
    /// decimal goes as it is (<c>1500</c>, never <c>1500.0</c>), and a text escapes as <c>\uXXXX</c> everything outside
    /// printable ASCII and the characters <c>"</c>, <c>&amp;</c>, <c>'</c>, <c>+</c>, <c>&lt;</c>, <c>&gt;</c> and
    /// <c>`</c>, with the short forms for the line breaks, the tab and the backslash.
    /// </remarks>
    /// <param name="body">The body.</param>
    /// <returns>The body written.</returns>
    public static string Write(JToken body)
    {
        ArgumentNullException.ThrowIfNull(body);

        using var text = new StringWriter(CultureInfo.InvariantCulture);
        using var writer = new BodyWriter(text);

        body.WriteTo(writer);
        writer.Flush();

        return text.ToString();
    }

    /// <summary>
    /// Escapes a text as the bodies carry it, without its quotes.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The text escaped.</returns>
    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            switch (character)
            {
                case '\n': builder.Append(@"\n"); break;
                case '\r': builder.Append(@"\r"); break;
                case '\t': builder.Append(@"\t"); break;
                case '\b': builder.Append(@"\b"); break;
                case '\f': builder.Append(@"\f"); break;
                case '\\': builder.Append(@"\\"); break;
                case < ' ' or > '~' or '"' or '&' or '\'' or '+' or '<' or '>' or '`':
                    builder.Append(@"\u").Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
                    break;
                default: builder.Append(character); break;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// A writer in one line that writes the decimals and the texts as the remarks of <see cref="Write"/> say.
    /// </summary>
    /// <param name="text">Where it writes.</param>
    private sealed class BodyWriter(TextWriter text) : JsonTextWriter(text)
    {
        public override void WritePropertyName(string name) => base.WritePropertyName(Escape(name), false);

        public override void WritePropertyName(string name, bool escape) => WritePropertyName(name);

        public override void WriteValue(string? value)
        {
            if (value is null)
            {
                WriteNull();

                return;
            }

            WriteRawValue("\"" + Escape(value) + "\"");
        }

        public override void WriteValue(decimal value) => WriteRawValue(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Whether a value is there: missing and <c>null</c> are the same.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <returns>True when it has a value.</returns>
    public static bool Has(JToken? node) => node is not null && node.Type != JTokenType.Null;

    /// <summary>
    /// A value as text: a text as it is, a number or a boolean as it was written.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <returns>The text, or null when there is no value or it is an object or a list.</returns>
    public static string? Text(JToken? node) => node switch
    {
        JValue { Type: JTokenType.Null or JTokenType.Undefined } => null,
        JValue { Type: JTokenType.String } value => (string?)value,
        JValue value => value.ToString(Formatting.None),
        _ => null
    };

    /// <summary>
    /// A value as JSON, as it was written: a text goes with its quotes.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <returns>The JSON, or null when there is no value.</returns>
    public static string? Raw(JToken? node) => Has(node) ? node!.ToString(Formatting.None) : null;
}
