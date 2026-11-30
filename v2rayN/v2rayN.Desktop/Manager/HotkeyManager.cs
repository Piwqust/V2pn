using Avalonia.Win32.Input;
using GlobalHotKeys;

namespace v2rayN.Desktop.Manager;

public sealed class HotkeyManager
{
    private static readonly Lazy<HotkeyManager> _instance = new(() => new());
    public static HotkeyManager Instance = _instance.Value;
    private readonly Dictionary<int, EGlobalHotkey> _hotkeyTriggerDic = new();

    [SupportedOSPlatform("windows")]
    private GlobalHotKeys.HotKeyManager? _hotKeyManager;

    private Action<EGlobalHotkey>? _updateFunc;

    public bool IsPause { get; set; } = false;

    [SupportedOSPlatform("windows")]
    public void Init(Config config, Action<EGlobalHotkey> updateFunc)
    {
        Dispose();
        _updateFunc = updateFunc;
        Register(config);
    }

    public void Dispose()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        if (_hotKeyManager is { } manager)
        {
            manager.HotKeyPressed -= OnNext;
            manager.Dispose();
            _hotKeyManager = null;
        }
        _hotkeyTriggerDic.Clear();
        _updateFunc = null;
    }

    [SupportedOSPlatform("windows")]
    private void Register(Config config)
    {
        if (config.GlobalHotkeys.Any(t => t.KeyCode > 0) == false)
        {
            return;
        }
        var manager = _hotKeyManager = new GlobalHotKeys.HotKeyManager();

        foreach (var item in config.GlobalHotkeys)
        {
            if (item.KeyCode is null or 0)
            {
                continue;
            }

            var vKey = KeyInterop.VirtualKeyFromKey((Key)item.KeyCode);
            var modifiers = Modifiers.None;
            if (item.Control)
            {
                modifiers |= Modifiers.Control;
            }
            if (item.Shift)
            {
                modifiers |= Modifiers.Shift;
            }
            if (item.Alt)
            {
                modifiers |= Modifiers.Alt;
            }

            var result = manager.Register((VirtualKeyCode)vKey, modifiers);
            if (result.IsSuccessful)
            {
                _hotkeyTriggerDic.Add(result.Id, item.EGlobalHotkey);
            }
        }

        manager.HotKeyPressed += OnNext;
    }

    private void OnNext(HotKey key)
    {
        if (_updateFunc == null || IsPause)
        {
            return;
        }

        if (_hotkeyTriggerDic.TryGetValue(key.Id, out var value))
        {
            _updateFunc?.Invoke(value);
        }
    }
}
