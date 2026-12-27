namespace IsikPass.Api;

// Settings from the "IsikPass" section of appsettings.json.
public sealed class AppOptions
{
    public const string Section = "IsikPass";

    public string ConnectionString { get; set; } = "Data Source=App_Data/isikpass.db";
    public string EmailDomain { get; set; } = "isik.edu.tr";
    public string TimeZone { get; set; } = "Europe/Istanbul";
    public string ReceiptFolder { get; set; } = "App_Data/receipts";
    public string EventImageFolder { get; set; } = "App_Data/event-images";
    public int LoginAttemptsPerMinute { get; set; } = 10;
    public TimeSpan ExpiryInterval { get; set; } = TimeSpan.FromMinutes(1); // zero turns the worker off
    public string OcrCommand { get; set; } = "tesseract"; // reads image receipts; empty turns it off
    public TimeSpan OcrTimeout { get; set; } = TimeSpan.FromSeconds(20);
}
