namespace Cus.Api.Infrastructure;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "Cus.Api";
    public string Audience { get; set; } = "Cus.Web";
    public string SigningKey { get; set; } = "CHANGE_ME_dev_secret_with_at_least_32_chars";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class AppOptions
{
    public string PublicApiUrl { get; set; } = "http://localhost:5087";
    public int ShareTokenHours { get; set; } = 24;
}

public sealed class StorageOptions
{
    public string PdfDirectory { get; set; } = "../../storage/pdfs";
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromEmail { get; set; } = "no-reply@cus.local";
    public string FromName { get; set; } = "Sistema CUS";
}
