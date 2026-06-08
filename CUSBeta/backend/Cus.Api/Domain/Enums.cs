namespace Cus.Api.Domain;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Doctor = "Doctor";
    public const string Assistant = "Assistant";
    public const string Auditor = "Auditor";
}

public static class CusStatuses
{
    public const string Draft = "Draft";
    public const string Completed = "Completed";
    public const string PdfGenerated = "PdfGenerated";
    public const string Sent = "Sent";
    public const string Cancelled = "Cancelled";
}

public static class AptitudeStatuses
{
    public const string Pending = "Pending";
    public const string Apt = "Apt";
    public const string AptWithObservations = "AptWithObservations";
    public const string NotApt = "NotApt";
}

public static class DeliveryChannels
{
    public const string Email = "Email";
    public const string WhatsApp = "WhatsApp";
}

public static class DeliveryStatuses
{
    public const string Sent = "Sent";
    public const string Failed = "Failed";
}
