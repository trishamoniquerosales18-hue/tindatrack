using System;
using System.Globalization;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>Shared parsing and key filtering for the numeric form fields.</summary>
    internal static class InputParsing
    {
        public static bool TryMoney(string text, out decimal value)
        {
            return decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value)
                || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryInt(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value)
                || int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static void AllowDecimal(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar) ||
                e.KeyChar == '.' || e.KeyChar == ',')
            {
                return;
            }

            e.Handled = true;
        }

        public static void AllowInteger(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar))
            {
                return;
            }

            e.Handled = true;
        }
    }
}
