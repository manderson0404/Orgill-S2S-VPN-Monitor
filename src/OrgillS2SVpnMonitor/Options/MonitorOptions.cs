namespace OrgillS2SVpnMonitor.Options;

public sealed class FmcOptions
{
    public const string SectionName = "Fmc";

    public string BaseUrl { get; set; } = string.Empty;
    public string DomainUuid { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool IgnoreSslErrors { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 120;
}

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 25;
    public bool UseSsl { get; set; } = false;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = "vpn-monitor@orgill.local";
    public string FromName { get; set; } = "Orgill S2S VPN Monitor";
}
