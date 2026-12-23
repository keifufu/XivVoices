using Dalamud.Game.Addon.Events;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI;
using KamiToolKit.UI.Events;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Overlays.UiOverlay;

namespace XivVoices.Windows;

public interface IOverlayAddon : IHostedService
{
  unsafe bool CheckCollision(AtkEventData* atkEventData);
}

public class OverlayAddon(
  ILogger _logger,
  IFramework _framework,
  IClientState _clientState,
  IServiceProvider services,
  Configuration _configuration
) : IOverlayAddon
{
  private OverlayController? _overlayController;
  private XivvOverlayNode? _xivvOverlayNode;

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _clientState.Login += RebuildOverlay;
    _configuration.Saved += RebuildOverlay;
    RebuildOverlay();

    return _logger.ServiceLifecycle();
  }

  public async Task StopAsync(CancellationToken cancellationToken)
  {
    _clientState.Login -= RebuildOverlay;
    _configuration.Saved -= RebuildOverlay;

    if (!_framework.IsFrameworkUnloading)
    {
      await _framework.Run(() =>
      {
        _overlayController?.Dispose();
        _overlayController = null;
      }, cancellationToken);
    }

    await _logger.ServiceLifecycle();
  }

  private void RebuildOverlay() => _framework.Run(() =>
  {
    if (!_clientState.IsLoggedIn || !_configuration.OverlayOpen)
    {
      _overlayController?.Dispose();
      _overlayController = null;
      _xivvOverlayNode = null;
    }
    else if (_overlayController == null)
    {
      _overlayController = new();
      _xivvOverlayNode = new XivvOverlayNode(services)
      {
        Size = new(370.0f, 100.0f),
        Position = _configuration.OverlayPosition,
      };
      _overlayController?.AddNode(_xivvOverlayNode);
      _ = _overlayController?.EnableAsync();
    }
  });

  public unsafe bool CheckCollision(AtkEventData* atkEventData)
  {
    if (_xivvOverlayNode == null || !_xivvOverlayNode.IsVisible) return false;
    return _xivvOverlayNode.Frame.CheckCollision(atkEventData);
  }
}

public unsafe class XivvOverlayNode : OverlayNode
{
  public override OverlayLayer OverlayLayer => OverlayLayer.Foreground;
  public override bool HideWithNativeUi => false;

  private readonly IGameInteropService _gameInteropService;
  private readonly IAddonEventManager _addonEventManager;
  private readonly IMessageDispatcher _messageDispatcher;
  private readonly IPlaybackService _playbackService;
  private readonly IWindowService _windowService;
  private readonly Configuration _configuration;
  private readonly ILogger _logger;

  public WindowBackgroundTextureNode Frame { get; private init; }
  private readonly ResNode _moveNode;
  private readonly ViewportEventListener _editEventListener;
  private readonly WindowBackgroundTextureNode _frameFront;
  private readonly TextNode _titleText;
  private readonly CircleButtonNode _pinButton;
  private readonly CircleButtonNode _expandButton;
  private readonly CircleButtonNode _configButton;
  private readonly CircleButtonNode _closeButton;
  private readonly HorizontalLineNode _horizontalLine;
  private readonly TextButtonNode _pauseButton;
  private readonly CircleButtonNode _fastForwardButton;
  private readonly CircleButtonNode _muteButton;
  private readonly SliderNode _volumeSlider;
  private readonly HorizontalListNode _horizontalList;
  private readonly HorizontalLineNode _horizontalLine2;
  private readonly TextNode _textNode;

  private Vector2 _clickStartPosition = Vector2.Zero;
  private bool _hasVisitedOverlaySettings;
  private bool _isCursorSet;
  private bool _isMoving;

  public XivvOverlayNode(IServiceProvider services)
  {
    _logger = services.GetRequiredService<ILogger>();
    _configuration = services.GetRequiredService<Configuration>();
    _windowService = services.GetRequiredService<IWindowService>();
    _playbackService = services.GetRequiredService<IPlaybackService>();
    _messageDispatcher = services.GetRequiredService<IMessageDispatcher>();
    _addonEventManager = services.GetRequiredService<IAddonEventManager>();
    _gameInteropService = services.GetRequiredService<IGameInteropService>();

    _moveNode = new();
    _moveNode.AttachNode(this);

    Frame = new WindowBackgroundTextureNode(false)
    {
      Position = Vector2.Zero,
      Offsets = new Vector4(64.0f, 32.0f, 32.0f, 32.0f),
      NodeFlags = NodeFlags.Visible | NodeFlags.Fill,
      PartsRenderType = 19,
    };
    Frame.AttachNode(this);

    _editEventListener = new ViewportEventListener(OnEditEvent);
    _editEventListener.AddEvent(AtkEventType.MouseMove, Frame);
    _editEventListener.AddEvent(AtkEventType.MouseDown, Frame);

    _frameFront = new WindowBackgroundTextureNode(true)
    {
      Position = Vector2.Zero,
      Offsets = new Vector4(64.0f, 32.0f, 32.0f, 32.0f),
      NodeFlags = NodeFlags.Visible | NodeFlags.Fill,
      PartsRenderType = 19,
    };
    _frameFront.AttachNode(this);

    _titleText = new TextNode
    {
      FontType = FontType.TrumpGothic,
      FontSize = 23,
      TextColor = ColorHelper.GetColor(50),
      TextOutlineColor = ColorHelper.GetColor(54),
      TextFlags = TextFlags.Edge,
      String = "XivVoices Overlay",
    };
    _titleText.AttachNode(this);

    _pinButton = new CircleButtonNode
    {
      Icon = CircleButtonIcon.Edit,
      OnClick = () =>
      {
        _configuration.OverlayPinned = !_configuration.OverlayPinned;
        _configuration.Save();
      }
    };
    _pinButton.AttachNode(this);

    _expandButton = new CircleButtonNode
    {
      Icon = _configuration.OverlayExpanded ? CircleButtonIcon.UpArrow : CircleButtonIcon.ArrowDown,
      OnClick = () =>
      {
        _configuration.OverlayExpanded = !_configuration.OverlayExpanded;
        _configuration.Save();
      },
    };
    _expandButton.AttachNode(this);
    _expandButton.AddEvent(AtkEventType.MouseOver, ExpandButtonMouseOver);
    _expandButton.AddEvent(AtkEventType.MouseOut, ExpandButtonMouseOut);

    _configButton = new CircleButtonNode
    {
      Icon = CircleButtonIcon.GearCog,
      TextTooltip = "Open Configuration",
      OnClick = () =>
      {
        if (!_hasVisitedOverlaySettings)
        {
          _windowService.OpenTab(ConfigTab.OverlaySettings);
          _hasVisitedOverlaySettings = true;
        }
        else
        {
          _windowService.Toggle();
        }
      },
    };
    _configButton.AttachNode(this);

    _closeButton = new CircleButtonNode
    {
      Icon = CircleButtonIcon.Cross,
      TextTooltip = "Close",
      OnClick = () =>
      {
        _configuration.OverlayOpen = false;
        _configuration.Save();
      },
    };
    _closeButton.AttachNode(this);

    _horizontalLine = new HorizontalLineNode();
    _horizontalLine.AttachNode(this);

    _pauseButton = new TextButtonNode
    {
      Height = 28.0f,
      Width = 60.0f,
      OnClick = () =>
      {
        _playbackService.Paused = !_playbackService.Paused;
      },
    };

    _muteButton = new CircleButtonNode
    {
      Width = 28.0f,
      Y = -2.0f,
      OnClick = () =>
      {
        _configuration.MuteEnabled = !_configuration.MuteEnabled;
        _configuration.Save();
        if (_configuration.MuteEnabled)
        {
          _messageDispatcher.ClearQueue();
          _playbackService.ClearQueue();
          _playbackService.StopAll();
        }
      }
    };

    _fastForwardButton = new CircleButtonNode
    {
      Width = 28.0f,
      Y = -2.0f,
      Icon = CircleButtonIcon.RightArrow,
      OnClick = () =>
      {
        _configuration.FastForward = !_configuration.FastForward;
        _configuration.Save();
      }
    };

    _volumeSlider = new SliderNode
    {
      Range = _configuration.IncreaseVolumeLimits ? 1..200 : 1..100,
      IsEnabled = !_configuration.MuteEnabled,
      Size = new Vector2(150.0f, 16.0f),
      Position = new Vector2(225.0f, 56.0f),
      OnValueUpdate = (value) =>
      {
        if (_configuration.Volume != value)
        {
          _configuration.Volume = value;
          _configuration.Save();
        }
      },
    };
    _volumeSlider.AttachNode(this);

    _horizontalList = new HorizontalListNode
    {
      Height = 28.0f,
      FitHeight = true,
      InitialNodes = [
        new TextButtonNode {
          Height = 28.0f,
          Width = 50.0f,
          String = "Prev",
          OnClick = () => _messageDispatcher.Prev(),
        },
        _pauseButton,
        new TextButtonNode {
          Height = 28.0f,
          Width = 50.0f,
          String = "Skip",
          OnClick = () => _playbackService.Skip(),
        },
        _fastForwardButton,
        _muteButton,
      ]
    };
    _horizontalList.AttachNode(this);

    _horizontalLine2 = new HorizontalLineNode
    {
      IsVisible = _configuration.OverlayExpanded
    };
    _horizontalLine2.AttachNode(this);

    _textNode = new TextNode
    {
      FontSize = 14,
      LineSpacing = 14,
      TextFlags = TextFlags.MultiLine | TextFlags.WordWrap,
      IsVisible = _configuration.OverlayExpanded,
      AlignmentType = AlignmentType.TopLeft
    };
    _textNode.AttachNode(this);

    ConfigurationSaved();
    _configuration.Saved += ConfigurationSaved;
  }

  private bool _expandButtonTooltipVisible;
  private void ExpandButtonMouseOver() => _expandButtonTooltipVisible = true;
  private void ExpandButtonMouseOut() => _expandButtonTooltipVisible = false;

  protected override void Dispose(bool isNativeDestructor)
  {
    if (IsDisposed) return;

    _configuration.Saved -= ConfigurationSaved;
    _editEventListener.Dispose();

    base.Dispose(isNativeDestructor);
  }

  private void ConfigurationSaved()
  {
    if (IsDisposed || !IsVisible) return;

    Scale = new(_configuration.OverlayScale / 100.0f);
    _muteButton.Icon = _configuration.MuteEnabled ? CircleButtonIcon.Mute : CircleButtonIcon.Volume;

    _frameFront.IsVisible = _configuration.OverlayBorder;

    _fastForwardButton.AddColor = new(_configuration.FastForward ? 0.15f : 0.0f);

    _volumeSlider.IsEnabled = !_configuration.MuteEnabled;
    _volumeSlider.Value = _configuration.Volume;
    _volumeSlider.Range = _configuration.IncreaseVolumeLimits ? 1..200 : 1..100;
    NativeUtils.FixSliderNode(_volumeSlider);

    _pinButton.TextTooltip = _configuration.OverlayPinned ? "Enable Moving" : "Disable Moving";
    _pinButton.AddColor = new(_configuration.OverlayPinned ? 0.0f : 0.2f);

    _expandButton.TextTooltip = _configuration.OverlayExpanded ? "Collapse" : "Expand";
    _expandButton.Icon = _configuration.OverlayExpanded ? CircleButtonIcon.UpArrow : CircleButtonIcon.ArrowDown;
    if (_expandButtonTooltipVisible) _expandButton.ShowTooltip();

    _horizontalLine2.IsVisible = _configuration.OverlayExpanded;
    _textNode.IsVisible = _configuration.OverlayExpanded;
  }

  protected override void OnUpdate()
  {
    bool previouslyVisible = IsVisible;
    IsVisible = !(_configuration.OverlayHideInCombat && _gameInteropService.IsInCombat()) && !(_configuration.OverlayHideInDuty && _gameInteropService.IsInDuty()) && !(_configuration.OverlayHideWhenMuted && _configuration.MuteEnabled);
    if (IsVisible && !previouslyVisible) ConfigurationSaved();
    if (!IsVisible) return;

    _pauseButton.String = _playbackService.Paused ? "Play" : "Pause";
    _pauseButton.AddColor = new(_playbackService.Paused ? 0.15f : 0.0f);

    XivMessage? message = _playbackService.GetLatestCurrentlyPlayingMessage();
    _textNode.String = message == null ? "Nothing is currently playing." : $"{message.RawSpeaker}: {message.AddName(message.RawSentence)}";
    Vector2 newSize = new(Size.X, _configuration.OverlayExpanded ? (_horizontalLine2.Bounds.Bottom + 20.0f + _textNode.GetTextDrawSize(false).Y) : 100.0f);
    if (Size != newSize) Size = newSize;
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    Frame.Size = Size;
    _frameFront.Size = Size;

    _titleText.Size = new Vector2(Width - 8.0f, 31.0f);
    _titleText.Position = new Vector2(12.0f, 7.0f);

    _pinButton.Size = new Vector2(32.0f, 32.0f);
    _pinButton.Position = new Vector2(Width - 130, 7.0f);

    _expandButton.Size = new Vector2(32.0f, 32.0f);
    _expandButton.Position = new Vector2(Width - 100, 7.0f);

    _configButton.Size = new Vector2(32.0f, 32.0f);
    _configButton.Position = new Vector2(Width - 70.0f, 7.0f);

    _closeButton.Size = new Vector2(32.0f, 32.0f);
    _closeButton.Position = new Vector2(Width - 40.0f, 7.0f);

    _horizontalLine.Size = new Vector2(Width - 16.0f, 4.0f);
    _horizontalLine.Position = new Vector2(8.0f, _titleText.Bounds.Bottom + 2.0f);

    _horizontalList.Position = new Vector2(8.0f, _horizontalLine.Bounds.Bottom + 8.0f);

    _horizontalLine2.Size = new Vector2(Width - 16.0f, 4.0f);
    _horizontalLine2.Position = new Vector2(8.0f, _horizontalList.Bounds.Bottom + 2.0f);

    _textNode.Width = Width - 16.0f;
    _textNode.Position = new Vector2(8.0f, _horizontalLine2.Bounds.Bottom + 4.0f);

    _moveNode.Size = new Vector2(_pinButton.Bounds.Left, _horizontalLine.Bounds.Top);
  }

  private void OnEditEvent(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
  {
    if (_configuration.OverlayPinned)
    {
      if (_isCursorSet) _addonEventManager.ResetCursor();
      return;
    }

    ref AtkEventData.AtkMouseData mouseData = ref atkEventData->MouseData;
    Vector2 mousePosition = new(mouseData.PosX, mouseData.PosY);
    Vector2 mouseDelta = mousePosition - _clickStartPosition;

    switch (eventType)
    {
      case AtkEventType.MouseMove when _isMoving:
        {
          Position += mouseDelta;
          _clickStartPosition = mousePosition;

          atkEvent->SetEventIsHandled(true);
        }
        break;

      case AtkEventType.MouseDown when _moveNode.CheckCollision(atkEventData) && !_isMoving:
        {
          _isMoving = true;
          _clickStartPosition = mousePosition;
          _editEventListener.AddEvent(AtkEventType.MouseUp, Frame);

          atkEvent->SetEventIsHandled(true);
        }
        break;

      case AtkEventType.MouseUp when _isMoving:
        {
          _isMoving = false;
          _editEventListener.RemoveEvent(AtkEventType.MouseUp);

          if (_configuration.OverlayPosition != Position)
          {
            _configuration.OverlayPosition = Position;
            _configuration.Save();
          }
        }
        break;
    }

    if (_isCursorSet)
    {
      _addonEventManager.ResetCursor();
      _isCursorSet = false;
    }

    if (_isMoving)
    {
      _addonEventManager.SetCursor(AddonCursorType.Grab);
      _isCursorSet = true;
    }
    else if (_moveNode.CheckCollision(atkEventData))
    {
      _addonEventManager.SetCursor(AddonCursorType.Hand);
      _isCursorSet = true;
    }
  }
}
