using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Keys;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace Miosuke.UserActions;

// fires once per press, call Update on every framework update
public sealed class Shortcut
{
    private bool _idle = true;

    public void Update(bool enabled, VirtualKey[] keys, WindowSystem ownWindows, Action trigger, bool strict = false)
    {
        if (!enabled)
        {
            _idle = true;
            return;
        }

        if (_idle)
        {
            if (!IsPressed(keys, ownWindows, strict)) return;

            trigger();
            _idle = false;
        }

        if (!IsHeld(keys))
        {
            _idle = true;
            return;
        }

        SuppressGameInput(keys);
    }

    // not KeyState, the game misses keys pressed while an imgui text box has focus and then thinks they're still up.
    // typing anywhere but our own windows doesn't count, e.g. AltGr+S is Ctrl+Alt+S
    private static bool IsPressed(VirtualKey[] keys, WindowSystem ownWindows, bool strict) =>
        IsHeld(keys)
        && (!strict || !IsOtherKeyHeld(keys))
        && Dalamud.Utility.Util.ApplicationIsActivated()
        && (!ImGui.GetIO().WantTextInput || ownWindows.HasAnyFocus)
        && !IsGameTextInputActive();

    private static unsafe bool IsGameTextInputActive()
    {
        var module = RaptureAtkModule.Instance();
        return module != null && module->IsTextInputActive();
    }

    private static bool IsHeld(VirtualKey[] keys) => keys.All(IsDown);

    // same keys Hotkey.IsActive checks. the valid list has no LCONTROL and friends or mouse buttons,
    // so holding ctrl doesn't count as an extra key
    private static bool IsOtherKeyHeld(VirtualKey[] keys) =>
        Service.KeyState.GetValidVirtualKeys().Any(key => !keys.Contains(key) && IsDown(key));

    private static bool IsDown(VirtualKey key) => (GetAsyncKeyState((int)key) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    // stop the game from using the same key too, e.g. a hotbar slot on it.
    // framework update runs before the game reads KeyState, so clear it every frame while held
    private static void SuppressGameInput(VirtualKey[] keys)
    {
        foreach (var key in keys)
        {
            if (key is VirtualKey.CONTROL or VirtualKey.MENU or VirtualKey.SHIFT) continue;

            Service.KeyState[key] = false;
        }
    }
}
