using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinMuse.Helpers;

/// <summary>
/// Stores a setting encrypted for the current Windows user (DPAPI), as "dpapi:&lt;base64&gt;" in settings.json; used for API
/// keys. Only the same account on the same PC can read it back. A value saved in plain text by an older version is read
/// as it is and encrypted the next time settings are saved. One that can't be decrypted (the file came from another PC
/// or account) reads as empty, so that key is added again in Settings instead of the whole file failing.
/// </summary>
public sealed class ProtectedStringConverter : JsonConverter<string?>
{
    public const string Prefix = "dpapi:";
    private static readonly byte[] Entropy = "WinMuse settings"u8.ToArray();

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => Unprotect(reader.GetString());

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else writer.WriteStringValue(Protect(value));
    }

    public static string Protect(string plain) =>
        Prefix + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser));

    public static string? Unprotect(string? stored)
    {
        if (stored is null || !stored.StartsWith(Prefix, StringComparison.Ordinal)) return stored;
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(stored[Prefix.Length..]), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            AppPaths.Log("An API key in the settings can't be read by this Windows account (copied from another PC?); add it again in Settings.");
            return null;
        }
    }
}
