using System.Text;

namespace Services.Helper
{
    public static class TextHelper
    {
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
