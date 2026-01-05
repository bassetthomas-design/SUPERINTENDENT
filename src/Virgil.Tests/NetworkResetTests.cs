using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Virgil.Core;
using Xunit;

namespace Virgil.Tests;

public class NetworkResetTests
{
    [Fact]
    public async Task NonAdmin_RequestIsRejectedWithoutRunningSteps()
    {
        var admin = new FakeAdminChecker(false);
        var ops = new SpyOps();
        var svc = new ResetReseauCompletService(admin, ops);

        var result = await svc.ExecuteAsync(new NetworkResetRequest(true), CancellationToken.None);

        Assert.Equal("Échec", result.GlobalStatus);
        Assert.Empty(result.Steps);
        Assert.False(ops.HasRunAnyStep);
    }

    [Fact]
    public async Task AdminAndConfirmed_ReturnsDetailedChatMessage()
    {
        var admin = new FakeAdminChecker(true);
        var ops = new SpyOps
        {
            StepResults = new Queue<ResetStepResult>(new[]
            {
                new ResetStepResult("Reset Winsock", true, "OK", true, vpnConfigTouched: true),
                new ResetStepResult("Reset TCP/IP", true, "OK", true, vpnConfigTouched: true),
                new ResetStepResult("Réinitialisation adaptateurs", true, "Done"),
                new ResetStepResult("IP en DHCP", true, "OK"),
                new ResetStepResult("Suppression profils Wi-Fi", true, "Nettoyé", false, true),
                new ResetStepResult("Suppression réseaux Ethernet mémorisés", false, "Rien à faire", false, false, true),
                new ResetStepResult("Services réseau", true, "Relancés")
            })
        };

        var svc = new ResetReseauCompletService(admin, ops);
        var result = await svc.ExecuteAsync(new NetworkResetRequest(true), CancellationToken.None);
        var message = NetworkResetFormatter.FormatForChat(result);

        Assert.Equal("Attention", result.GlobalStatus); // une étape a échoué
        Assert.Contains("Reset réseau (complet): Résultat global", message);
        Assert.Contains("Redémarrage:", message);
        Assert.Contains("reconfiguration Wi-Fi / VPN", message);
        Assert.Contains("Diagnostic réseau", message);
    }

    [Fact]
    public async Task VpnNotUninstalled()
    {
        var admin = new FakeAdminChecker(true);
        var ops = new SpyOps();
        var svc = new ResetReseauCompletService(admin, ops);

        var result = await svc.ExecuteAsync(new NetworkResetRequest(true), CancellationToken.None);

        Assert.DoesNotContain(result.Steps, s => s.Name.Contains("vpn", System.StringComparison.OrdinalIgnoreCase));
    }

    private sealed class FakeAdminChecker : IAdminRightsChecker
    {
        private readonly bool _isAdmin;
        public FakeAdminChecker(bool isAdmin) => _isAdmin = isAdmin;
        public bool HasAdminRights() => _isAdmin;
    }

    private sealed class SpyOps : INetworkResetOperations
    {
        public Queue<ResetStepResult> StepResults { get; set; } = new();
        public bool HasRunAnyStep { get; private set; }

        public Task<ResetStepResult> DeleteEthernetProfilesAsync(CancellationToken ct) => DequeueOrDefault("Suppression réseaux Ethernet mémorisés");
        public Task<ResetStepResult> DeleteWifiProfilesAsync(CancellationToken ct) => DequeueOrDefault("Suppression profils Wi-Fi");
        public Task<ResetStepResult> ReinitializeAdaptersAsync(CancellationToken ct) => DequeueOrDefault("Réinitialisation adaptateurs");
        public Task<ResetStepResult> RemoveCustomIpConfigurationsAsync(CancellationToken ct) => DequeueOrDefault("IP en DHCP");
        public Task<ResetStepResult> ResetTcpIpStackAsync(CancellationToken ct) => DequeueOrDefault("Reset TCP/IP", vpnTouched: true);
        public Task<ResetStepResult> ResetWinsockAsync(CancellationToken ct) => DequeueOrDefault("Reset Winsock", vpnTouched: true);
        public Task<ResetStepResult> RestartNetworkServicesAsync(CancellationToken ct) => DequeueOrDefault("Services réseau");

        private Task<ResetStepResult> DequeueOrDefault(string name, bool vpnTouched = false)
        {
            HasRunAnyStep = true;
            var res = StepResults.Count > 0
                ? StepResults.Dequeue()
                : new ResetStepResult(name, true, "OK", vpnConfigTouched: vpnTouched);
            return Task.FromResult(res);
        }
    }
}
