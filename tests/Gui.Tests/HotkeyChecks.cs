using OpenTK.Windowing.GraphicsLibraryFramework;
using SeraphAchievements;
using Vintagestory.API.Client;

internal static class HotkeyChecks
{
    public static void Run(Action<bool, string> check)
    {
        // Only initialize key-name lookup. No game or graphics window is created.
        if (!GLFW.Init()) throw new InvalidOperationException("Unable to initialize native key-name lookup");
        try
        {
            foreach (var key in new[] { GlKeys.L, GlKeys.K })
            foreach (bool shift in new[] { false, true })
            {
                using var dialog = new TestDialog();
                var combination = new KeyCombination { KeyCode = (int)key, Shift = shift };
                check(AchievementClient.TryOpenFromHotkey(dialog, combination), "open from printable hotkey");
                check(dialog.IsOpened(), "dialog opened");
                var opening = new KeyEvent { KeyChar = shift ? 'L' : 'l' };
                dialog.OnKeyPress(opening);
                check(opening.Handled, "opening character consumed");
                check(!dialog.ignoreNextKeyPress, "opening guard consumed once");
                var typed = new KeyEvent { KeyChar = 'l' };
                dialog.OnKeyPress(typed);
                check(!typed.Handled, "subsequent search input is forwarded");
                check(dialog.TryClose(), "close before reopening");
                check(AchievementClient.TryOpenFromHotkey(dialog, combination), "open again");
                dialog.OnKeyPress(opening = new KeyEvent { KeyChar = 'l' });
                check(opening.Handled, "opening guard restored for another open");
            }
            foreach (var combination in new[] {
                new KeyCombination { KeyCode = (int)GlKeys.F6 },
                new KeyCombination { KeyCode = (int)GlKeys.L, Ctrl = true },
                new KeyCombination { KeyCode = (int)GlKeys.L, Alt = true }
            })
            {
                using var dialog = new TestDialog();
                check(AchievementClient.TryOpenFromHotkey(dialog, combination), "open from non-text hotkey");
                check(!dialog.ignoreNextKeyPress, "non-text opening keeps first search character");
                var typed = new KeyEvent { KeyChar = 'l' };
                dialog.OnKeyPress(typed);
                check(!typed.Handled, "first search character is forwarded");
            }
            using var rejected = new TestDialog { AllowOpen = false };
            check(!AchievementClient.TryOpenFromHotkey(rejected, new KeyCombination { KeyCode = (int)GlKeys.L }), "failed open");
            check(!rejected.ignoreNextKeyPress, "failed open does not arm guard");
        }
        finally
        {
            GLFW.Terminate();
        }
    }

    private sealed class TestDialog() : GuiDialog(null!)
    {
        public bool AllowOpen { get; init; } = true;
        public override string ToggleKeyCombinationCode => AchievementClient.Key;
        public override bool TryOpen() => opened = AllowOpen;
        public override bool TryClose()
        {
            opened = false;
            return true;
        }
    }
}
