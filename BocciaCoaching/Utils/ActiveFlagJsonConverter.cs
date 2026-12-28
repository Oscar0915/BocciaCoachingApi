using System.Text.Json;
using System.Text.Json.Serialization;

namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Lee un estado activo/inactivo enviado como booleano o como texto en los idiomas de la app.
    /// Un texto desconocido se rechaza, como cualquier dato inválido.
    /// </summary>
    public sealed class ActiveFlagJsonConverter : JsonConverter<bool>
    {
        public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.True: return true;
                case JsonTokenType.False: return false;
                case JsonTokenType.String:
                    switch ((reader.GetString() ?? string.Empty).Trim().ToLowerInvariant())
                    {
                        case "true" or "activo" or "active" or "ativo": return true;
                        case "false" or "inactivo" or "inactive" or "inativo": return false;
                    }
                    break;
            }
            throw new JsonException("El estado debe ser verdadero o falso.");
        }

        public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) =>
            writer.WriteBooleanValue(value);
    }
}
