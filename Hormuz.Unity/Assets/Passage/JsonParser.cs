// JSON reader retained from the original RegionalGeoJsonParser.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Passage
{
    internal sealed class JsonParser
    {
        private readonly string text;
        private int index;

        public JsonParser(string text)
        {
            this.text = text;
        }

        public object Parse()
        {
            var value = ParseValue();
            SkipWhitespace();
            if (index != text.Length)
            {
                throw Error("Unexpected trailing content");
            }

            return value;
        }

        private object ParseValue()
        {
            SkipWhitespace();
            if (index >= text.Length)
            {
                throw Error("Unexpected end of JSON");
            }

            switch (text[index])
            {
                case '{':
                    return ParseObject();
                case '[':
                    return ParseArray();
                case '"':
                    return ParseString();
                case 't':
                    ConsumeLiteral("true");
                    return true;
                case 'f':
                    ConsumeLiteral("false");
                    return false;
                case 'n':
                    ConsumeLiteral("null");
                    return null;
                default:
                    return ParseNumber();
            }
        }

        private IDictionary<string, object> ParseObject()
        {
            Expect('{');
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            SkipWhitespace();
            if (TryConsume('}'))
            {
                return result;
            }

            while (true)
            {
                SkipWhitespace();
                var key = ParseString();
                SkipWhitespace();
                Expect(':');
                result.Add(key, ParseValue());
                SkipWhitespace();
                if (TryConsume('}'))
                {
                    return result;
                }

                Expect(',');
            }
        }

        private IList ParseArray()
        {
            Expect('[');
            var result = new List<object>();
            SkipWhitespace();
            if (TryConsume(']'))
            {
                return result;
            }

            while (true)
            {
                result.Add(ParseValue());
                SkipWhitespace();
                if (TryConsume(']'))
                {
                    return result;
                }

                Expect(',');
            }
        }

        private string ParseString()
        {
            Expect('"');
            var start = index;
            System.Text.StringBuilder builder = null;
            while (index < text.Length)
            {
                var character = text[index++];
                if (character == '"')
                {
                    if (builder == null)
                    {
                        return text.Substring(start, index - start - 1);
                    }

                    builder.Append(text, start, index - start - 1);
                    return builder.ToString();
                }

                if (character != '\\')
                {
                    continue;
                }

                builder = builder ?? new System.Text.StringBuilder();
                builder.Append(text, start, index - start - 1);
                if (index >= text.Length)
                {
                    throw Error("Unterminated string escape");
                }

                var escape = text[index++];
                switch (escape)
                {
                    case '"':
                    case '\\':
                    case '/':
                        builder.Append(escape);
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'f':
                        builder.Append('\f');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'u':
                        builder.Append(ParseUnicodeEscape());
                        break;
                    default:
                        throw Error($"Invalid string escape '\\{escape}'");
                }

                start = index;
            }

            throw Error("Unterminated string");
        }

        private char ParseUnicodeEscape()
        {
            if (index + 4 > text.Length)
            {
                throw Error("Incomplete unicode escape");
            }

            var hexadecimal = text.Substring(index, 4);
            index += 4;
            return (char)int.Parse(
                hexadecimal,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture);
        }

        private double ParseNumber()
        {
            var start = index;
            if (index < text.Length && text[index] == '-')
            {
                index++;
            }

            while (index < text.Length && char.IsDigit(text[index]))
            {
                index++;
            }

            if (index < text.Length && text[index] == '.')
            {
                index++;
                while (index < text.Length && char.IsDigit(text[index]))
                {
                    index++;
                }
            }

            if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
            {
                index++;
                if (index < text.Length && (text[index] == '+' || text[index] == '-'))
                {
                    index++;
                }

                while (index < text.Length && char.IsDigit(text[index]))
                {
                    index++;
                }
            }

            if (start == index ||
                !double.TryParse(
                    text.Substring(start, index - start),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var value))
            {
                throw Error("Invalid number");
            }

            return value;
        }

        private void ConsumeLiteral(string literal)
        {
            if (index + literal.Length > text.Length ||
                string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
            {
                throw Error($"Expected '{literal}'");
            }

            index += literal.Length;
        }

        private bool TryConsume(char expected)
        {
            if (index < text.Length && text[index] == expected)
            {
                index++;
                return true;
            }

            return false;
        }

        private void Expect(char expected)
        {
            SkipWhitespace();
            if (!TryConsume(expected))
            {
                throw Error($"Expected '{expected}'");
            }
        }

        private void SkipWhitespace()
        {
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }
        }

        private FormatException Error(string message)
        {
            return new FormatException($"{message} at JSON offset {index}.");
        }
    }
}
