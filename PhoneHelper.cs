using System;
using System.Text;

namespace TindaTrack
{
    /// <summary>Normalises and formats Philippine phone numbers for suppliers.</summary>
    internal static class PhoneHelper
    {
        public static string DigitsOnly(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            StringBuilder digits = new StringBuilder(value.Length);

            for (int i = 0; i < value.Length; i++)
            {
                if (char.IsDigit(value[i]))
                {
                    digits.Append(value[i]);
                }
            }

            return digits.ToString();
        }

        /// <summary>
        /// Accepts 09XXXXXXXXX, +639XXXXXXXXX, or the same digits with spaces,
        /// dashes or parentheses. Returns the local 09XXXXXXXXX form.
        /// </summary>
        public static bool TryNormalize(string value, out string normalized)
        {
            string digits = DigitsOnly(value);

            if (digits.StartsWith("63", StringComparison.Ordinal) && digits.Length == 12)
            {
                digits = "0" + digits.Substring(2);
            }

            if ((digits.Length == 10 || digits.Length == 11) &&
                digits.StartsWith("0", StringComparison.Ordinal))
            {
                normalized = digits;
                return true;
            }

            normalized = digits;
            return false;
        }

        public static string Format(string value)
        {
            string normalized;

            if (!TryNormalize(value, out normalized))
            {
                return value ?? string.Empty;
            }

            if (normalized.Length == 11)
            {
                return normalized.Substring(0, 4) + " " +
                       normalized.Substring(4, 3) + " " +
                       normalized.Substring(7);
            }

            return normalized.Substring(0, 3) + " " +
                   normalized.Substring(3, 3) + " " +
                   normalized.Substring(6);
        }
    }
}
