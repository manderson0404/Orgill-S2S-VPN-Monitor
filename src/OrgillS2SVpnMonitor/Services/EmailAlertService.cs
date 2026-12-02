using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using OrgillS2SVpnMonitor.Models;
using OrgillS2SVpnMonitor.Options;

namespace OrgillS2SVpnMonitor.Services;

public sealed class EmailAlertService(
    IOptions<SmtpOptions> smtpOptions,
    ILogger<EmailAlertService> logger)
{
    private readonly SmtpOptions _smtp = smtpOptions.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_smtp.Host);

    public async Task SendVpnDownAlertAsync(
        VpnTunnel tunnel,
        IEnumerable<AlertContact> recipients,
        CancellationToken ct)
    {
        var downSince = tunnel.LastChangeUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "Unknown";
        var subject = $"[VPN DOWN] {tunnel.Name} ({tunnel.DeviceName})";
        var body = $"""
            Site-to-Site VPN Tunnel Alert

            Tunnel Name:    {tunnel.Name}
            FTD Device:     {tunnel.DeviceName}
            Current State:  {tunnel.State}
            Down Since:     {downSince}
            Source IP:      {tunnel.SourceIp} ({tunnel.SourceInterface})
            Destination IP: {tunnel.DestinationIp} ({tunnel.DestinationName})
            {(tunnel.IsVti ? $"VTI Interface:  {tunnel.VtiInterfaceName} ({tunnel.VtiInterfaceIp})" : "")}
            """;

        await SendToRecipientsAsync(recipients, subject, body, ct);
    }

    public async Task SendVpnRecoveredAlertAsync(
        VpnTunnel tunnel,
        IEnumerable<AlertContact> recipients,
        CancellationToken ct)
    {
        var changedAt = tunnel.LastChangeUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz");
        var subject = $"[VPN RECOVERED] {tunnel.Name} ({tunnel.DeviceName})";
        var body = $"""
            Site-to-Site VPN Tunnel Recovered

            Tunnel Name:    {tunnel.Name}
            FTD Device:     {tunnel.DeviceName}
            Current State:  {tunnel.State}
            Recovered At:   {changedAt}
            Source IP:      {tunnel.SourceIp} ({tunnel.SourceInterface})
            Destination IP: {tunnel.DestinationIp} ({tunnel.DestinationName})
            """;

        await SendToRecipientsAsync(recipients, subject, body, ct);
    }

    public async Task SendContainerUpdatedAsync(
        string? previousVersion,
        string currentVersion,
        string? changeSummary,
        IEnumerable<AlertContact> recipients,
        CancellationToken ct)
    {
        var subject = $"[Container Updated] Orgill S2S VPN Monitor -> {currentVersion}";
        var body = $"""
            Orgill S2S VPN Monitor container has been updated and restarted.

            Previous Version: {previousVersion ?? "(initial deployment)"}
            New Version:      {currentVersion}
            Updated At:       {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}

            What Changed:
            {(string.IsNullOrWhiteSpace(changeSummary) ? "See GitHub commits / Dependabot PR history for details." : changeSummary)}
            """;

        await SendToRecipientsAsync(recipients, subject, body, ct);
    }

    public async Task SendTestEmailAsync(string toEmail, CancellationToken ct)
    {
        var subject = "[Test] Orgill S2S VPN Monitor SMTP Verification";
        var body = $"This is a test email from Orgill S2S VPN Monitor sent at {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}.";
        await SendEmailAsync([toEmail], subject, body, ct);
    }

    private async Task SendToRecipientsAsync(
        IEnumerable<AlertContact> recipients,
        string subject,
        string body,
        CancellationToken ct)
    {
        var emails = recipients
            .Where(r => r.IsEnabled && !string.IsNullOrWhiteSpace(r.Email))
            .Select(r => r.Email.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (emails.Count == 0)
        {
            logger.LogDebug("Skipping email '{Subject}' because no enabled recipients are configured.", subject);
            return;
        }

        await SendEmailAsync(emails, subject, body, ct);
    }

    private async Task SendEmailAsync(
        IReadOnlyCollection<string> emails,
        string subject,
        string body,
        CancellationToken ct)
    {
        if (!IsConfigured)
        {
            logger.LogWarning("SMTP Host is not configured; cannot send email '{Subject}'.", subject);
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_smtp.FromName, _smtp.FromAddress));
        foreach (var email in emails)
        {
            message.To.Add(MailboxAddress.Parse(email));
        }

        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        using var client = new SmtpClient();
        var secureSocket = _smtp.UseSsl ? SecureSocketOptions.Auto : SecureSocketOptions.None;
        await client.ConnectAsync(_smtp.Host, _smtp.Port, secureSocket, ct);

        if (!string.IsNullOrWhiteSpace(_smtp.Username))
        {
            await client.AuthenticateAsync(_smtp.Username, _smtp.Password, ct);
        }

        await client.SendAsync(FormatOptions.Default, new MailKit.SendRequest(message), ct);
        await client.DisconnectAsync(true, ct);
        logger.LogInformation("Sent email '{Subject}' to {Count} recipient(s).", subject, emails.Count);
    }
}
