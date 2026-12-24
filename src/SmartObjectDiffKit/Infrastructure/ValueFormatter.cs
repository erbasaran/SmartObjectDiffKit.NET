using System.Globalization;
using System.Text;

namespace SmartObjectDiffKit.Infrastructure;

/// <summary>
/// Turns compared values into text that does not depend on the culture of the current thread.
/// </summary>
internal static class ValueFormatter
{
    private const string NullText = "(null)";

    public static string? Format(object? value) => value switch
    {
        null => null,
        string text => text,

        // The default formats of these types drop digits, which could make two different values look the same.
        DateTime or DateTimeOffset => ((IFormattable)value).ToString("O", CultureInfo.InvariantCulture),
#if NET
        TimeOnly => ((IFormattable)value).ToString("O", CultureInfo.InvariantCulture),
        DateOnly => ((IFormattable)value).ToString("O", CultureInfo.InvariantCulture),
#endif
        double or float => ((IFormattable)value).ToString("R", CultureInfo.InvariantCulture),

        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };

    public static string FormatOrNullText(object? value) => Format(value) ?? NullText;

    public static string FormatMilliseconds(TimeSpan value) =>
        value.TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture);

    /// <summary>
    /// Replaces control characters with visible escape sequences, so that a value can neither forge
    /// extra lines in a report nor send commands to the terminal.
    /// </summary>
    public static string EscapeControlCharacters(string value)
    {
        var index = 0;
        while (index < value.Length && !char.IsControl(value[index]))
            index++;

        if (index == value.Length)
            return value;

        var result = new StringBuilder(value, 0, index, value.Length + 16);
        for (; index < value.Length; index++)
        {
            var c = value[index];
            switch (c)
            {
                case '\r': result.Append("\\r"); break;
                case '\n': result.Append("\\n"); break;
                case '\t': result.Append("\\t"); break;
                default:
                    if (char.IsControl(c))
                        result.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    else
                        result.Append(c);
                    break;
            }
        }

        return result.ToString();
    }
}
