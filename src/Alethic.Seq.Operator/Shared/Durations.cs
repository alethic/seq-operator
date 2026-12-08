using System;
using System.Globalization;
using System.Text;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// Reads and writes durations the way Kubernetes resources do, as Go writes a <c>time.Duration</c> and as
    /// <c>metav1.Duration</c> holds one: a sequence of numbers, each with an optional fraction and a unit, such as
    /// <c>300ms</c>, <c>5m</c>, <c>1h30m</c> or <c>1.5h</c>. The units are <c>ns</c>, <c>us</c> (or <c>µs</c>),
    /// <c>ms</c>, <c>s</c>, <c>m</c> and <c>h</c>; there is no unit for days, so a day is <c>24h</c>.
    /// </summary>
    public static class Durations
    {

        const long NanosecondsPerTick = 100;

        /// <summary>
        /// Parses a duration such as <c>5m</c> or <c>1h30m</c>. <c>0</c> is the only number allowed without a unit.
        /// Precision below a tick, 100 nanoseconds, is dropped.
        /// </summary>
        /// <param name="value"></param>
        /// <param name="result"></param>
        /// <returns></returns>
        public static bool TryParse(string? value, out TimeSpan result)
        {
            result = TimeSpan.Zero;
            if (string.IsNullOrEmpty(value))
                return false;

            var s = value;
            var negative = false;
            if (s[0] is '-' or '+')
            {
                negative = s[0] == '-';
                s = s[1..];
            }

            if (s == "0")
                return true;

            if (s.Length == 0)
                return false;

            decimal nanoseconds = 0;
            var i = 0;
            while (i < s.Length)
            {
                var start = i;
                while (i < s.Length && char.IsAsciiDigit(s[i]))
                    i++;
                var whole = i > start;

                if (i < s.Length && s[i] == '.')
                {
                    i++;
                    var fractionStart = i;
                    while (i < s.Length && char.IsAsciiDigit(s[i]))
                        i++;
                    if (whole == false && i == fractionStart)
                        return false;
                }
                else if (whole == false)
                {
                    return false;
                }

                if (decimal.TryParse(s[start..i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) == false)
                    return false;

                var unitStart = i;
                while (i < s.Length && char.IsAsciiDigit(s[i]) == false && s[i] != '.')
                    i++;

                decimal? scale = s[unitStart..i] switch
                {
                    "ns" => 1m,
                    "us" or "µs" or "μs" => 1_000m,
                    "ms" => 1_000_000m,
                    "s" => 1_000_000_000m,
                    "m" => 60_000_000_000m,
                    "h" => 3_600_000_000_000m,
                    _ => null,
                };
                if (scale is null)
                    return false;

                nanoseconds += number * scale.Value;
                if (nanoseconds > (decimal)TimeSpan.MaxValue.Ticks * NanosecondsPerTick)
                    return false;
            }

            var ticks = (long)decimal.Truncate(nanoseconds / NanosecondsPerTick);
            result = TimeSpan.FromTicks(negative ? -ticks : ticks);
            return true;
        }

        /// <summary>
        /// Writes a duration as Go's <c>time.Duration.String</c> does, such as <c>5m0s</c>, <c>1h30m0s</c>,
        /// <c>1.5s</c> or <c>300ms</c>.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static string Format(TimeSpan value)
        {
            if (value == TimeSpan.Zero)
                return "0s";

            var negative = value < TimeSpan.Zero;
            var u = (ulong)Math.Abs((decimal)value.Ticks * NanosecondsPerTick);
            var result = new StringBuilder();

            if (u < 1_000_000_000UL)
            {
                var (unit, precision) = u switch
                {
                    < 1_000UL => ("ns", 0),
                    < 1_000_000UL => ("µs", 3),
                    _ => ("ms", 6),
                };
                var fraction = Fraction(ref u, precision);
                result.Append(u.ToString(CultureInfo.InvariantCulture)).Append(fraction).Append(unit);
            }
            else
            {
                var fraction = Fraction(ref u, 9);
                var seconds = u % 60;
                var minutes = u / 60 % 60;
                var hours = u / 3600;
                if (hours > 0)
                    result.Append(hours.ToString(CultureInfo.InvariantCulture)).Append('h');
                if (hours > 0 || minutes > 0)
                    result.Append(minutes.ToString(CultureInfo.InvariantCulture)).Append('m');
                result.Append(seconds.ToString(CultureInfo.InvariantCulture)).Append(fraction).Append('s');
            }

            return negative ? "-" + result : result.ToString();
        }

        /// <summary>
        /// Takes the last <paramref name="precision"/> digits off <paramref name="value"/> and writes them as a
        /// fraction without trailing zeros, such as <c>.25</c>, or nothing if they are all zero.
        /// </summary>
        /// <param name="value"></param>
        /// <param name="precision"></param>
        /// <returns></returns>
        static string Fraction(ref ulong value, int precision)
        {
            var digits = new StringBuilder();
            var print = false;
            for (var i = 0; i < precision; i++)
            {
                var digit = value % 10;
                print = print || digit != 0;
                if (print)
                    digits.Insert(0, (char)('0' + digit));
                value /= 10;
            }

            return print ? "." + digits : "";
        }

    }

}
