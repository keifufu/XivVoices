using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;

namespace XivVoices.Services;

public interface IClientStateService : IHostedService { }

public class ClientStateService(
  ILogger _logger,
  IClientState _clientState,
  IDataService _dataService,
  Configuration _configuration, IDalamudPluginInterface _pluginInterface) : IClientStateService
{
  public Task StartAsync(CancellationToken cancellationToken)
  {
    _clientState.Login += OnLogin;
    _dataService.OnLatestVersionChanged += WarnOutdated;

    // Don't want to warn outdated here, DataService will already do that OnLatestVersionChanged.
    WarnMuted();

    return _logger.ServiceLifecycle();
  }

  public Task StopAsync(CancellationToken cancellationToken)
  {
    _clientState.Login -= OnLogin;
    _dataService.OnLatestVersionChanged -= WarnOutdated;

    return _logger.ServiceLifecycle();
  }

  private void OnLogin()
  {
    WarnMuted();
    WarnOutdated();
  }

  private void WarnMuted()
  {
    if (_configuration.MuteEnabled)
      _logger.Chat("Plugin is muted. \"/xivv mute\" to unmute.");
  }

  private void WarnOutdated()
  {
    // I don't want to have the dalamud toast pop up in the main menu.
    if (!_clientState.IsLoggedIn) return;

    if (_dataService.IsOutdated)
    {
      _logger.Chat(pre: "Plugin is outdated. Reports will not be processed.", preColor: 25);
      _logger.DalamudToast(
        NotificationType.Warning,
        "Plugin is outdated",
        "Please update the plugin via dalamud.",
        durationSeconds: 15,
        actionText: "Open Plugin Installer",
        action: () =>
        {
          _pluginInterface.OpenPluginInstallerTo(PluginInstallerOpenKind.InstalledPlugins, _pluginInterface.InternalName);
        });
    }
  }
}
