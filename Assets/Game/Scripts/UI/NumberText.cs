using System;
using System.Text;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Writes numbers the English or the Vietnamese way. It does not ask the device for its culture, so the same save looks the
    /// same on every phone.
    /// </summary>
    public static class NumberText
    {
        private const double CompactFrom = 10000.0;

        /// <summary>Writes a whole number with its groups: 1,234 or 1.234.</summary>
        /// <param name="value">The number.</param>
        /// <param name="vietnamese">True for Vietnamese.</param>
        /// <returns>The text.</returns>
        public static string Whole(long value, bool vietnamese)
        {
            string digits = Math.Abs(value).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var text = new StringBuilder(digits.Length + 4);
            if (value < 0)
            {
                text.Append('-');
            }

            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0)
                {
                    text.Append(vietnamese ? '.' : ',');
                }

                text.Append(digits[i]);
            }

            return text.ToString();
        }

        /// <summary>Writes a number with at most some decimals and no zeros at the end: 1.43 or 1,43.</summary>
        /// <param name="value">The number.</param>
        /// <param name="decimals">Most decimals.</param>
        /// <param name="vietnamese">True for Vietnamese.</param>
        /// <returns>The text.</returns>
        public static string Decimal(double value, int decimals, bool vietnamese)
        {
            double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            long whole = (long)Math.Truncate(rounded);
            string text = Whole(whole, vietnamese);
            string rest = Math.Abs(rounded - whole).ToString("F" + decimals, System.Globalization.CultureInfo.InvariantCulture)
                .Substring(1).TrimEnd('0');
            if (rest.Length <= 1)
            {
                return text;
            }

            string sign = whole == 0 && rounded < 0.0 ? "-" : string.Empty;
            return sign + text + (vietnamese ? "," : ".") + rest.Substring(1);
        }

        /// <summary>Writes an amount exactly below 10,000 and as 12.5K or 12,5K from there on. It rounds down, so it never promises too much.</summary>
        /// <param name="value">The amount.</param>
        /// <param name="vietnamese">True for Vietnamese.</param>
        /// <returns>The text.</returns>
        public static string Compact(double value, bool vietnamese)
        {
            return value < CompactFrom
                ? Whole((long)Math.Floor(value), vietnamese)
                : Decimal(Math.Floor(value / 100.0) / 10.0, 1, vietnamese) + "K";
        }

        /// <summary>Writes a time in minutes and seconds, 12:05. Both languages write it the same way, and an hour is 60 minutes.</summary>
        /// <param name="seconds">The time. What is left of a second does not count.</param>
        /// <returns>The text.</returns>
        public static string Clock(double seconds)
        {
            long whole = (long)Math.Floor(Math.Max(0.0, seconds));
            return (whole / 60).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" +
                (whole % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Writes the sparks of one step: one decimal below 10, a whole number from 10 on.</summary>
        /// <param name="value">Sparks.</param>
        /// <param name="vietnamese">True for Vietnamese.</param>
        /// <returns>The text with its plus sign.</returns>
        public static string Plus(double value, bool vietnamese)
        {
            // 9.96 would round to 10.0: from there on it is a whole number.
            if (value >= 9.95)
            {
                return "+" + Compact(Math.Round(value, MidpointRounding.AwayFromZero), vietnamese);
            }

            string text = value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            return "+" + (vietnamese ? text.Replace('.', ',') : text);
        }
    }
}
