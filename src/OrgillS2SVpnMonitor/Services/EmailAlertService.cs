using System.Net;
using System.Runtime.InteropServices;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using OrgillS2SVpnMonitor.Models;
using OrgillS2SVpnMonitor.Options;

namespace OrgillS2SVpnMonitor.Services;

public sealed class EmailAlertService(
    IOptions<SmtpOptions> smtpOptions,
    IOptions<AppInfoOptions> appInfoOptions,
    ILogger<EmailAlertService> logger)
{
    private readonly SmtpOptions _smtp = smtpOptions.Value;
    private readonly AppInfoOptions _appInfo = appInfoOptions.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_smtp.Host);

    public async Task SendVpnDownAlertAsync(
        VpnTunnel tunnel,
        IEnumerable<AlertContact> recipients,
        CancellationToken ct)
    {
        var downSince = tunnel.LastChangeUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "Unknown";
        var subject = $"[VPN DOWN] {tunnel.Name} ({tunnel.DeviceName})";
        var body = $"""
            {BuildProvenanceHeader()}

            ALERT DETAILS — VPN TUNNEL DOWN
            ----------------------------------------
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
            {BuildProvenanceHeader()}

            ALERT DETAILS — VPN TUNNEL RECOVERED
            ----------------------------------------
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
        var host = GetServerLabel();
        var subject = $"[Container Updated] Orgill S2S VPN Monitor -> {currentVersion}";
        var body = $"""
            {BuildProvenanceHeader()}

            DEPLOYMENT DETAILS
            ----------------------------------------
            Completed:         {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}
            Host:              {host}
            .NET Runtime:      {RuntimeInformation.FrameworkDescription}
            Previous Version:  {previousVersion ?? "(initial deployment)"}
            Current Version:   {currentVersion}

            WHAT CHANGED
            ----------------------------------------
            {(string.IsNullOrWhiteSpace(changeSummary) ? "See GitHub commits / Dependabot PR history for details." : changeSummary)}
            """;

        await SendToRecipientsAsync(recipients, subject, body, ct);
    }

    public async Task SendTestEmailAsync(string toEmail, CancellationToken ct)
    {
        var subject = "[Test] Orgill S2S VPN Monitor SMTP Verification";
        var body = $"""
            {BuildProvenanceHeader()}

            TEST MESSAGE
            ----------------------------------------
            This is a test email sent at {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} to verify SMTP relay connectivity.
            """;
        await SendEmailAsync([toEmail], subject, body, ct);
    }

    private string BuildProvenanceHeader()
    {
        var host = GetServerLabel();
        var dashboardLine = string.IsNullOrWhiteSpace(_appInfo.DashboardUrl)
            ? $"Host: {host}"
            : $"Dashboard: {_appInfo.DashboardUrl}";

        return $"""
            This message was generated automatically by Orgill S2S VPN Monitor running on server {host}.
            This program was created by {_appInfo.CreatedBy}. Its purpose is to {_appInfo.Purpose}.

            {dashboardLine}
            Deployment directory: {_appInfo.DeployPath}
            To disable or modify alerts, open the Dashboard -> Alert Contacts (or uncheck Alert on the tunnel), or stop the container in {_appInfo.DeployPath}.
            """;
    }

    private string GetServerLabel() =>
        !string.IsNullOrWhiteSpace(_appInfo.ServerHost)
            ? _appInfo.ServerHost
            : Dns.GetHostName();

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
