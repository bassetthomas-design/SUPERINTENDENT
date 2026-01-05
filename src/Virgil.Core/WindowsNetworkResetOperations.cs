using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Virgil.Core;

public sealed class WindowsNetworkResetOperations : INetworkResetOperations
{
    private static readonly string[] NetworkServices = new[] { "Dnscache", "Dhcp", "NlaSvc" };

    public Task<ResetStepResult> ResetWinsockAsync(CancellationToken ct)
        => RunCommandAsync("Reset Winsock", "netsh", "winsock reset", rebootHint: true, vpnTouched: true, ct: ct);

    public Task<ResetStepResult> ResetTcpIpStackAsync(CancellationToken ct)
        => RunCommandAsync("Reset TCP/IP", "netsh", "int ip reset", rebootHint: true, vpnTouched: true, ct: ct);

    public Task<ResetStepResult> ReinitializeAdaptersAsync(CancellationToken ct)
        => RunCommandAsync("Réinitialisation adaptateurs", "powershell", "-Command \"Get-NetAdapter | Restart-NetAdapter -Confirm:$false\"", ct: ct);

    public Task<ResetStepResult> RemoveCustomIpConfigurationsAsync(CancellationToken ct)
        => RunCommandAsync("IP en DHCP", "netsh", "interface ip set address name=\"*\" source=dhcp && netsh interface ip set dns name=\"*\" source=dhcp register=primary", ct: ct);

    public Task<ResetStepResult> DeleteWifiProfilesAsync(CancellationToken ct)
        => RunCommandAsync("Suppression profils Wi-Fi", "netsh", "wlan delete profile name=* i=*", wifiTouched: true, ct: ct);

    public Task<ResetStepResult> DeleteEthernetProfilesAsync(CancellationToken ct)
        => RunCommandAsync("Suppression réseaux Ethernet mémorisés", "powershell", "-Command \"Get-NetConnectionProfile -InterfaceAlias 'Ethernet*' | Remove-NetConnectionProfile -Confirm:$false\"", ethernetTouched: true, ct: ct);

    public async Task<ResetStepResult> RestartNetworkServicesAsync(CancellationToken ct)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new ResetStepResult("Services réseau", false, "Hors Windows – pas de services à relancer", false, false, false, false);
        }

        foreach (var svc in NetworkServices)
        {
            var stop = await RunCommandAsync($"Arrêt {svc}", "sc", $"stop {svc}", ct: ct);
            if (!stop.Success)
                return new ResetStepResult("Services réseau", false, stop.Detail, false, false, false, false);

            var start = await RunCommandAsync($"Démarrage {svc}", "sc", $"start {svc}", ct: ct);
            if (!start.Success)
                return new ResetStepResult("Services réseau", false, start.Detail, false, false, false, false);
        }

        return new ResetStepResult("Services réseau", true, "Services critiques relancés", false, false, false, false);
    }

    private async Task<ResetStepResult> RunCommandAsync(string name, string fileName, string arguments, bool rebootHint = false, bool wifiTouched = false, bool ethernetTouched = false, bool vpnTouched = false, CancellationToken ct = default)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new ResetStepResult(name, false, "Commandes Windows uniquement", rebootHint, wifiTouched, ethernetTouched, vpnTouched);
        }

        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                }
            };

            proc.Start();

            var exited = await Task.Run(() => proc.WaitForExit(15_000), ct).ConfigureAwait(false);
            if (!exited)
            {
                try { proc.Kill(true); } catch { }
                return new ResetStepResult(name, false, "Timeout dépassé", rebootHint, wifiTouched, ethernetTouched, vpnTouched);
            }

            var output = await proc.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
            var error = await proc.StandardError.ReadToEndAsync().ConfigureAwait(false);
            var text = string.IsNullOrWhiteSpace(output) ? error : output;
            var success = proc.ExitCode == 0;

            return new ResetStepResult(name, success, string.IsNullOrWhiteSpace(text) ? (success ? "OK" : "Erreur inconnue") : text.Trim(), rebootHint, wifiTouched, ethernetTouched, vpnTouched);
        }
        catch (Exception ex)
        {
            return new ResetStepResult(name, false, ex.Message, rebootHint, wifiTouched, ethernetTouched, vpnTouched);
        }
    }
}
