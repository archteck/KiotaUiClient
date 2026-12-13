using System.Globalization;
using System.Text;

namespace KiotaUiClient.Infrastructure.Services;

/// <summary>
/// Turns the raw bytes a console tool wrote into text. Tools such as kiota write UTF-8 on Linux and macOS,
/// but on Windows they often write in the console's OEM code page (850 on a Portuguese system), which the
/// default decoder reads as ANSI and turns the tree lines of <c>kiota show</c> into "ÃÄ". This decoder
/// uses UTF-8 when the bytes are valid UTF-8 and falls back to the OEM code page otherwise.
/// </summary>
public static class ConsoleOutputDecoder
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static ConsoleOutputDecoder()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>The encoding that keeps every byte as one char, so the text can be turned back into bytes.</summary>
    public static Encoding ByteEncoding => Encoding.Latin1;

    /// <summary>Decodes text that was read with <see cref="ByteEncoding"/>.</summary>
    public static string Decode(string byteText) => Decode(ByteEncoding.GetBytes(byteText));

    public static string Decode(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return string.Empty;
        }

        try
        {
            var text = StrictUtf8.GetString(bytes);
            return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
        }
        catch (DecoderFallbackException)
        {
            return FallbackEncoding().GetString(bytes);
        }
    }

    private static Encoding FallbackEncoding()
    {
        foreach (var codePage in new[] { CultureInfo.CurrentCulture.TextInfo.OEMCodePage, 437 })
        {
            try
            {
                return Encoding.GetEncoding(codePage);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
                // Try the next one.
            }
        }

        return Encoding.Latin1;
    }
}
