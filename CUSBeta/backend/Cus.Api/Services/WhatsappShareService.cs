using System.Net;
using Cus.Api.Infrastructure;

namespace Cus.Api.Services;

public sealed class WhatsappShareService
{
    public string BuildShareUrl(string phone, string message)
    {
        var normalizedPhone = new string(phone.Where(char.IsDigit).ToArray());
        if (string.IsNullOrWhiteSpace(normalizedPhone))
        {
            throw ApiException.BadRequest("A valid WhatsApp phone number is required.");
        }

        var encoded = WebUtility.UrlEncode(message);
        return $"https://wa.me/{normalizedPhone}?text={encoded}";
    }
}
