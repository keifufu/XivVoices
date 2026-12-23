using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes.Simplified;

namespace XivVoices.Windows;

public class ConfigAddon : NativeAddon
{
  public ConfigTab CurrentTab { get; set; } = ConfigTab.Overview;

  private readonly IServiceProvider _services;
  private readonly Configuration _configuration;
  private readonly IDataService _dataService;
  private readonly IFramework _framework;

  private int _visibleTabButtons = 0;
  private readonly List<TabButtonNode> _tabButtons = [];
  private readonly List<TabPanelNode> _tabPanels = [];
  private TabButtonNode _patreonButtonNode = null!;
  private TabButtonNode _discordButtonNode = null!;
  private SimpleNineGridNode _verticalSeparator = null!;

  public ConfigAddon(Configuration configuration, IDataService dataService, IServiceProvider services, IFramework framework)
  {
    _services = services;
    _configuration = configuration;
    _dataService = dataService;
    _framework = framework;

    InternalName = "XivVoicesConfiguration";
    Title = "XivVoices Configuration";
    Size = new(450.0f, 600.0f);
    CloseOnZoneTransition = false;
    RespectCloseAll = false;
    Subtitle = "";
  }

  protected override unsafe void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
  {
    foreach (ConfigTab tab in Enum.GetValues<ConfigTab>())
    {
      (uint iconId, string tooltip, bool enabled, bool visible) = GetTabDetail(tab);
      TabButtonNode node = new()
      {
        NavIndex = (byte)(_visibleTabButtons + 1),
        NavUp = (byte)_visibleTabButtons,
        NavDown = (byte)(_visibleTabButtons + 2),
        IconId = iconId,
        Size = new Vector2(44.0f, 44.0f),
        StartPosition = new Vector2(ContentStartPosition.X, ContentStartPosition.Y),
        TextTooltip = tooltip,
        Index = _visibleTabButtons,
        Tab = tab,
        IsActive = CurrentTab == tab,
        IsVisible = visible,
        IsEnabled = enabled,
        OnClick = () => SetTab(tab),
      };
      if (visible) _visibleTabButtons++;
      node.AttachNode(this);
      _tabButtons.Add(node);
    }

    _patreonButtonNode = new()
    {
      NavIndex = (byte)(_visibleTabButtons + 1),
      NavUp = (byte)_visibleTabButtons,
      NavDown = (byte)(_visibleTabButtons + 2),
      IconId = 54,
      Size = new Vector2(44.0f, 44.0f),
      StartPosition = new Vector2(ContentStartPosition.X, ContentSize.Y - 4.0f - (48.0f * 1)),
      Index = 0,
      TextTooltip = "Support us on Patreon!",
      OnClick = () => Util.OpenLink("https://xivv.keifufu.dev/patreon"),
    };
    _patreonButtonNode.AttachNode(this);

    _discordButtonNode = new()
    {
      NavIndex = (byte)(_visibleTabButtons + 1),
      NavUp = (byte)_visibleTabButtons,
      NavDown = (byte)(_visibleTabButtons + 2),
      IconId = 83,
      Size = new Vector2(44.0f, 44.0f),
      StartPosition = new Vector2(ContentStartPosition.X, ContentSize.Y - 4.0f - (48.0f * 0)),
      Index = 0,
      TextTooltip = "Join us on Discord!",
      OnClick = () => Util.OpenLink("https://xivv.keifufu.dev/discord"),
    };
    _discordButtonNode.AddEvent(AtkEventType.MouseClick, OnDiscordButtonMouseClick);
    _discordButtonNode.AttachNode(this);

    _verticalSeparator = new SimpleNineGridNode
    {
      TexturePath = "ui/uld/ConfigSystem_hr1.tex",
      TextureCoordinates = new Vector2(56.0f, 0.0f),
      TextureSize = new Vector2(8.0f, 28.0f),
      TopOffset = 8.0f,
      BottomOffset = 8.0f,
      Position = new Vector2(60.0f, 35.0f),
      Height = Size.Y - 46.0f,
      Width = 8.0f,
    };
    _verticalSeparator.AttachNode(this);

    AddTabPanel<OverviewTabPanelNode>();
    AddTabPanel<DialogueSettingsTabPanelNode>();
    AddTabPanel<PlaybackSettingsTabPanelNode>();
    AddTabPanel<LocalTTSSettingsTabPanelNode>();
    AddTabPanel<LocalTTSLexiconTabPanelNode>();
    AddTabPanel<LocalTTSAdvancedTabPanelNode>();
    AddTabPanel<OverlaySettingsTabPanelNode>();
    AddTabPanel<AudioHistoryTabPanelNode>();
    AddTabPanel<DebugTabPanelNode>();
    AddTabPanel<SelfTestTabPanelNode>();

    SetTab(CurrentTab);
    _tabButtons.First(t => t.IsActive).SetFocus();

    _configuration.Saved += ConfigurationSaved;
    ConfigurationSaved();
  }

  protected override unsafe void OnFinalize(AtkUnitBase* addon)
  {
    _configuration.Saved -= ConfigurationSaved;
    _visibleTabButtons = 0;
    _tabButtons.Clear();
    _tabPanels.Clear();
    _lastTab = null;
    base.OnFinalize(addon);
  }

  private void ConfigurationSaved()
  {
    _visibleTabButtons = 0;
    foreach (TabButtonNode node in _tabButtons)
    {
      node.IsVisible = GetTabDetail(node.Tab).visible;
      node.IsEnabled = GetTabDetail(node.Tab).enabled;
      node.Index = _visibleTabButtons;
      node.NavIndex = (byte)(_visibleTabButtons + 1);
      node.NavUp = (byte)_visibleTabButtons;
      node.NavDown = (byte)(_visibleTabButtons + 2);
      if (node.IsVisible) _visibleTabButtons++;
    }

    _patreonButtonNode.NavIndex = (byte)(_visibleTabButtons + 1);
    _patreonButtonNode.NavUp = (byte)_visibleTabButtons;
    _patreonButtonNode.NavDown = (byte)(_visibleTabButtons + 2);
    _discordButtonNode.NavIndex = (byte)(_visibleTabButtons + 2);
    _discordButtonNode.NavUp = (byte)(_visibleTabButtons + 1);
    _discordButtonNode.NavDown = (byte)(_visibleTabButtons + 3);

    foreach (TabPanelNode node in _tabPanels)
    {
      if (node.IsActive) node.ConfigurationSaved();
    }

    Size = new Vector2(Size.X, 110.0f + ((_visibleTabButtons + 2) * 48.0f));
    if (WindowNode?.Size != Size)
    {
      WindowNode?.Size = Size;
      OnSizeChanged();
    }
  }

  private void OnSizeChanged()
  {
    _verticalSeparator.Height = Size.Y - 47.0f;
    _patreonButtonNode.StartPosition = new Vector2(ContentStartPosition.X, ContentSize.Y - 4.0f - (48.0f * 1));
    _patreonButtonNode.Index = 0;
    _discordButtonNode.StartPosition = new Vector2(ContentStartPosition.X, ContentSize.Y - 4.0f - (48.0f * 0));
    _discordButtonNode.Index = 0;

    foreach (TabPanelNode node in _tabPanels)
    {
      node.Size = new Vector2(ContentSize.X - 60.0f, ContentSize.Y);
    }
  }

  private string? _lastDataDirectory = "";
  protected override unsafe void OnUpdate(AtkUnitBase* addon)
  {
    base.OnUpdate(addon);

    foreach (TabPanelNode node in _tabPanels)
    {
      if (node.IsActive) node.OnUpdate();
    }

    if (_dataService.DataDirectory != _lastDataDirectory)
    {
      _lastDataDirectory = _dataService.DataDirectory;
      ConfigurationSaved();
    }
  }

  private unsafe void AddTabPanel<T>() where T : TabPanelNode
  {
    T node = (T)Activator.CreateInstance(typeof(T), _services)!;
    node.Size = new Vector2(ContentSize.X - 60.0f, ContentSize.Y);
    node.Position = new Vector2(72.0f, ContentStartPosition.Y);
    node.SetTab = SetTab;
    node.AttachNode(this);
    _tabPanels.Add(node);

    node.AddEvent(AtkEventType.InputReceived, (thisPtr, eventType, eventParam, atkEvent, atkEventData) =>
    {
      if (node.IsFocused && atkEventData->InputData.InputId == (int)InputId.CANCEL)
      {
        atkEvent->SetEventIsHandled(true);
        node.IsFocused = false;
        _tabButtons.First(t => t.IsActive).SetFocus();
      }
    });
  }

  private (uint iconId, string tooltip, bool enabled, bool visible) GetTabDetail(ConfigTab tab)
  {
    bool enabled = _dataService.DataDirectory != null;
    return tab switch
    {
      ConfigTab.Overview => (1, "Overview", true, true),
      ConfigTab.DialogueSettings => (29, "Dialogue Settings", enabled, true),
      ConfigTab.PlaybackSettings => (36, "Playback Settings", enabled, true),
      ConfigTab.LocalTTSSettings => (40, "Local TTS Settings", enabled, true),
      ConfigTab.OverlaySettings => (42, "Overlay Settings", enabled, true),
      ConfigTab.AudioHistory => (45, "Audio History", enabled, true),
      ConfigTab.Debug => (28, "Debug", enabled && _configuration.DebugMode, true),
      ConfigTab.SelfTest => (73, "Self-Test", enabled && _configuration.DebugMode, true),
      _ => (0, "", false, false),
    };
  }

  private ConfigTab? _lastTab;
  public void SetTab(ConfigTab tab)
  {
    CurrentTab = tab;
    foreach (TabButtonNode node in _tabButtons)
      node.IsActive = node.Tab == tab || ((tab == ConfigTab.LocalTTSLexicon || tab == ConfigTab.LocalTTSAdvanced) && node.Tab == ConfigTab.LocalTTSSettings);

    foreach (TabPanelNode node in _tabPanels)
    {
      node.IsActive = node.Tab == tab;
      if (node.IsActive && _lastTab == tab)
      {
        node.IsFocused = true;
        node.SetFocus();
      }
      if (node.IsActive) _lastTab = tab;
    }
  }

  private int _debugModeClickCount;
  private DateTime _debugModeLastClickTime;
  private readonly TimeSpan _debugModeMaxClickInteral = TimeSpan.FromSeconds(1);
  private unsafe void OnDiscordButtonMouseClick(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
  {
    if (atkEventData->MouseData.ButtonId == 0)
    {
      Util.OpenLink("https://xivv.keifufu.dev/discord");
      return;
    }

    if (atkEventData->MouseData.ButtonId != 1) return;

    DateTime currentTime = DateTime.UtcNow;
    if (currentTime - _debugModeLastClickTime <= _debugModeMaxClickInteral)
      _debugModeClickCount++;
    else
      _debugModeClickCount = 1;

    _debugModeLastClickTime = currentTime;

    if (_debugModeClickCount >= 3)
    {
      _debugModeClickCount = 0;
      _configuration.DebugMode = !_configuration.DebugMode;
      _configuration.Save();

      if (CurrentTab is ConfigTab.Debug or ConfigTab.SelfTest)
        SetTab(ConfigTab.Overview);
    }
  }

  public unsafe bool CheckCollision(AtkEventData* atkEventData)
    => WindowNode?.CheckCollision(atkEventData) ?? false;
}
