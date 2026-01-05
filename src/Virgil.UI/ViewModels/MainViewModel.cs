using System;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Virgil.Core;
using Virgil.UI.Services;

namespace Virgil.UI.ViewModels
{
    public partial class MainViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private bool _isChatterEnabled;
        public bool IsChatterEnabled
        {
            get => _isChatterEnabled;
            set
            {
                if (_isChatterEnabled != value)
                {
                    _isChatterEnabled = value;
                    EmotionRuntime.SetEnabled(_isChatterEnabled);
                    OnPropertyChanged();
                }
            }
        }

        public ObservableCollection<ChatMessage> Messages { get; } = new();

        public RelayCommand ToggleMonitorCommand { get; }
        public RelayCommand SayRandomCommand { get; }
        public RelayCommand ScanCmd { get; }
        public RelayCommand CleanCmd { get; }
        public RelayCommand UpdateCmd { get; }
        public RelayCommand ResetNetworkCmd { get; }

        private readonly INetworkResetService _networkReset;
        private readonly IAdminRightsChecker _adminChecker;

        public MainViewModel()
        {
            _adminChecker = new WindowsAdminRightsChecker();
            _networkReset = new ResetReseauCompletService(_adminChecker, new WindowsNetworkResetOperations());

            ToggleMonitorCommand = new RelayCommand(_ => IsChatterEnabled = !IsChatterEnabled);
            SayRandomCommand = new RelayCommand(_ => EmotionRuntime.ForceSpeakOnce());

            ScanCmd = new RelayCommand(_ => AppendChat("Virgil", "Scan indisponible pour l'instant. La priorité du jour: le reset réseau."));
            CleanCmd = new RelayCommand(_ => AppendChat("Virgil", "Nettoyage pas implémenté ici, mais le reset réseau est prêt."));
            UpdateCmd = new RelayCommand(_ => AppendChat("Virgil", "Mises à jour en attente. On se concentre sur le réseau."));
            ResetNetworkCmd = new RelayCommand(async _ => await RunResetNetworkAsync());
        }

        private void AppendChat(string role, string text)
        {
            Messages.Add(new ChatMessage(role, text));
        }

        private async Task RunResetNetworkAsync()
        {
            if (!_adminChecker.HasAdminRights())
            {
                AppendChat("Virgil", "Droits admin requis. Sans ça, je ne touche pas au réseau.");
                return;
            }

            var confirm = MessageBox.Show(
                "Reset réseau (complet)\nAvertissement: connexion perdue temporairement. On y va ?",
                "Confirmation",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.OK)
            {
                AppendChat("Virgil", "Reset annulé. La connexion reste comme elle est, pour le meilleur ou pour le pire.");
                return;
            }

            var result = await _networkReset.ExecuteAsync(new NetworkResetRequest(true), CancellationToken.None);
            var message = NetworkResetFormatter.FormatForChat(result);
            AppendChat("Virgil", message);
        }
    }
}


