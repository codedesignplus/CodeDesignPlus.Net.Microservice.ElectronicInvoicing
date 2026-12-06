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
    /// Writes a body as it is sent: in one line.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>The body written.</returns>
    public static string Write(JToken body)
    {
        ArgumentNullException.ThrowIfNull(body);

        return body.ToString(Formatting.None);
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
