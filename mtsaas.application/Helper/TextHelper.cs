using System.Text;
using System.Text.RegularExpressions;

namespace Services.Helper
{
    public static class TextHelper
    {
        private static readonly Regex EgyptianMobile = new("^01[0125][0-9]{8}$", RegexOptions.Compiled);

        public static string NormalizeEgyptianPhone(string value)
        {
            var phone = Regex.Replace(ToLatinDigits(value), @"[\s\-()]", string.Empty);
            if (phone.StartsWith("+20")) return "0" + phone[3..];
            if (phone.StartsWith("0020")) return "0" + phone[4..];
            if (phone.StartsWith("20") && phone.Length == 12) return "0" + phone[2..];
            return phone;
        }

        public static bool IsEgyptianMobile(string value) => EgyptianMobile.IsMatch(value);

        // Arabic keyboards type ٠١٢٣٤٥٦٧٨٩ (or the Persian ۰۱۲۳۴۵۶۷۸۹): converted to 0123456789
        public static string ToLatinDigits(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;

            var builder = new StringBuilder(value.Length);
            foreach (var character in value)
            {
                if (character >= '٠' && character <= '٩')
                    builder.Append((char)('0' + (character - '٠')));
                else if (character >= '۰' && character <= '۹')
                    builder.Append((char)('0' + (character - '۰')));
                else
                    builder.Append(character);
            }
            return builder.ToString();
        }
    }
}
