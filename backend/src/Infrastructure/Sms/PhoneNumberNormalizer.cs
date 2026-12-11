using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LifeFitAI.Application.Sms;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class PhoneNumberNormalizer : IPhoneNumberNormalizer
{
    private static readonly Regex DigitsOnly = new(@"[^\d+]", RegexOptions.Compiled);

    public bool TryNormalize(string? raw, string defaultCountryCode, out string e164)
    {
        e164 = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var cleaned = DigitsOnly.Replace(raw.Trim(), string.Empty);
        if (cleaned.StartsWith('+'))
        {
            cleaned = cleaned[1..];
        }

        if (cleaned.StartsWith("00"))
        {
            cleaned = cleaned[2..];
        }

        if (cleaned.Length is < 8 or > 15 || !cleaned.All(char.IsDigit))
        {
            return false;
        }

        var defaultCode = string.IsNullOrWhiteSpace(defaultCountryCode) ? "91" : defaultCountryCode.Trim().TrimStart('+');
        if (cleaned.Length == 10 && defaultCode == "91")
        {
            cleaned = defaultCode + cleaned;
        }
        else if (!cleaned.StartsWith(defaultCode, StringComparison.Ordinal) && cleaned.Length <= 10)
        {
            cleaned = defaultCode + cleaned;
        }

        if (cleaned.Length is < 10 or > 15)
        {
            return false;
        }

        e164 = "+" + cleaned;
        return true;
    }

    public string Mask(string e164)
    {
        var digits = e164.TrimStart('+');
        if (digits.Length < 4)
        {
            return "+****";
        }

        var visible = digits[^4..];
        var countryLen = Math.Min(3, digits.Length - 4);
        var country = digits[..countryLen];
        return $"+{country}{new string('*', Math.Max(4, digits.Length - countryLen - 4))}{visible}";
    }

    public string Hash(string e164)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(e164.Trim()));
        return Convert.ToHexString(bytes);
    }

    public string CountryCode(string e164)
    {
        var digits = e164.TrimStart('+');
        if (digits.StartsWith("91", StringComparison.Ordinal) && digits.Length == 12)
        {
            return "91";
        }

        if (digits.Length >= 11)
        {
            return digits[..Math.Min(3, digits.Length - 8)];
        }

        return digits.Length >= 2 ? digits[..2] : digits;
    }
}
