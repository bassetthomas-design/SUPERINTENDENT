using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Virgil.Core;

public record NetworkResetRequest(bool Confirmed);

public record ResetStepResult(string Name, bool Success, string Detail, bool RebootSuggested = false, bool WifiTouched = false, bool EthernetTouched = false, bool VpnConfigTouched = false);

public record NetworkResetResult(
    string GlobalStatus,
    IReadOnlyList<ResetStepResult> Steps,
    bool RebootRequired,
    bool RebootRecommended,
    bool WifiProfilesRemoved,
    bool EthernetProfilesRemoved,
    bool VpnConfigTouched,
    string Summary)
{
    public bool IsSuccess => string.Equals(GlobalStatus, "OK", System.StringComparison.OrdinalIgnoreCase);
    public static NetworkResetResult Failure(string reason) => new("Échec", new List<ResetStepResult>(), false, false, false, false, false, reason);
}

public interface IAdminRightsChecker
{
    bool HasAdminRights();
}

public interface INetworkResetOperations
{
    Task<ResetStepResult> ResetWinsockAsync(CancellationToken ct);
    Task<ResetStepResult> ResetTcpIpStackAsync(CancellationToken ct);
    Task<ResetStepResult> ReinitializeAdaptersAsync(CancellationToken ct);
    Task<ResetStepResult> RemoveCustomIpConfigurationsAsync(CancellationToken ct);
    Task<ResetStepResult> DeleteWifiProfilesAsync(CancellationToken ct);
    Task<ResetStepResult> DeleteEthernetProfilesAsync(CancellationToken ct);
    Task<ResetStepResult> RestartNetworkServicesAsync(CancellationToken ct);
}

public interface INetworkResetService
{
    Task<NetworkResetResult> ExecuteAsync(NetworkResetRequest request, CancellationToken ct);
}

public sealed class ResetReseauCompletService : INetworkResetService
{
    private readonly IAdminRightsChecker _adminChecker;
    private readonly INetworkResetOperations _ops;

    public ResetReseauCompletService(IAdminRightsChecker adminChecker, INetworkResetOperations ops)
    {
        _adminChecker = adminChecker;
        _ops = ops;
    }

    public async Task<NetworkResetResult> ExecuteAsync(NetworkResetRequest request, CancellationToken ct)
    {
        if (!_adminChecker.HasAdminRights())
        {
            return NetworkResetResult.Failure("Droits admin requis pour massacrer proprement le réseau.");
        }

        if (!request.Confirmed)
        {
            return NetworkResetResult.Failure("Confirmation manquante (connexion perdue temporairement, ça vous dit quelque chose ?)");
        }

        var steps = new List<ResetStepResult>();

        async Task RunStep(Func<CancellationToken, Task<ResetStepResult>> step)
        {
            try
            {
                var result = await step(ct).ConfigureAwait(false);
                steps.Add(result);
            }
            catch (TaskCanceledException)
            {
                steps.Add(new ResetStepResult("Interrompu", false, "Étape annulée", false, false, false, false));
            }
            catch (System.Exception ex)
            {
                steps.Add(new ResetStepResult("Exception", false, ex.Message, false, false, false, false));
            }
        }

        await RunStep(_ops.ResetWinsockAsync);
        await RunStep(_ops.ResetTcpIpStackAsync);
        await RunStep(_ops.ReinitializeAdaptersAsync);
        await RunStep(_ops.RemoveCustomIpConfigurationsAsync);
        await RunStep(_ops.DeleteWifiProfilesAsync);
        await RunStep(_ops.DeleteEthernetProfilesAsync);
        await RunStep(_ops.RestartNetworkServicesAsync);

        var anySuccess = steps.Any(s => s.Success);
        var allSuccess = steps.All(s => s.Success);

        var global = allSuccess ? "OK" : anySuccess ? "Attention" : "Échec";

        var rebootRequired = steps.Any(s => s.RebootSuggested && s.Success);
        var rebootRecommended = rebootRequired || steps.Any(s => s.RebootSuggested);
        var wifiRemoved = steps.Any(s => s.WifiTouched && s.Success);
        var ethernetRemoved = steps.Any(s => s.EthernetTouched && s.Success);
        var vpnTouched = steps.Any(s => s.VpnConfigTouched && s.Success);

        var summary = global switch
        {
            "OK" => "Reset complet terminé. Oui, ça devrait respirer.",
            "Attention" => "Reset partiel : tout n'a pas applaudi, mais ça a bougé.",
            _ => "Reset en carafe. Le réseau boude encore."
        };

        return new NetworkResetResult(global, steps, rebootRequired, rebootRecommended, wifiRemoved, ethernetRemoved, vpnTouched, summary);
    }
}

public static class NetworkResetFormatter
{
    public static string FormatForChat(NetworkResetResult result)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Reset réseau (complet): Résultat global: {result.GlobalStatus}");
        foreach (var step in result.Steps)
        {
            var status = step.Success ? "OK" : "Échec";
            sb.AppendLine($"- {step.Name}: {status} — {step.Detail}");
        }

        var rebootLine = result.RebootRequired ? "requis" : result.RebootRecommended ? "recommandé" : "non";
        sb.AppendLine($"Redémarrage: {rebootLine}");

        var wifiVpn = "À prévoir: reconfiguration Wi-Fi / VPN";
        if (result.VpnConfigTouched)
        {
            wifiVpn += " (la config VPN a peut-être été remuée, mais sans désinstaller quoi que ce soit)";
        }
        sb.AppendLine(wifiVpn);

        sb.AppendLine(result.Summary);
        sb.Append("Prochaine étape proposée: Diagnostic réseau");
        return sb.ToString();
    }
}
