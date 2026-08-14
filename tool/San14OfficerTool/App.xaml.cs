namespace San14OfficerTool;

public partial class App : System.Windows.Application
{
    private readonly Dictionary<System.Windows.Window, WindowMinimumSize> _trackedWindows = new();
    private bool _adjustingWindowBounds;

    private static readonly IReadOnlyDictionary<string, string> ButtonHelp =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Load Default"] = "Load the default SAN14 officer data and ADD_FACE folders.",
            ["View Game Data"] = "Open the live SAN14 officer file in read-only mode.",
            ["GAME DATA"] = "Return to the live SAN14 data view. This view cannot be edited.",
            ["Open Data"] = "Choose an editdataex.s14 file to edit.",
            ["Open Faces"] = "Choose the ADD_FACE folder used for face previews.",
            ["Save"] = "Write the current editor contents to the loaded game data after creating a backup.",
            ["New Officer"] = "Create one officer in the current deck from a template.",
            ["Family / Deck Lab"] = "Open relationship editing and batch family generation.",
            ["Add Clone"] = "Clone the selected officer into the next empty slot.",
            ["Delete"] = "Clear the selected officer slot after confirmation.",
            ["Create CSV"] = "Create a batch-import CSV template from the selected officer.",
            ["Import CSV"] = "Add multiple officers from a CSV file.",
            ["Patch CSV"] = "Update existing officers using only populated CSV fields.",
            ["Export CSV"] = "Export all current deck officers to CSV.",
            ["Restore"] = "Restore a selected automatic backup.",
            ["Refresh"] = "Reload the available items in this list.",
            ["Apply"] = "Apply the selected deck to the live SAN14 game data after creating a backup.",
            ["Load"] = "Load the selected saved deck into the editor without changing game data.",
            ["+ Deck"] = "Create a new empty 150-slot deck and switch to it.",
            ["Save Current Deck"] = "Save all current officer edits to the active deck.",
            ["Apply to Game"] = "Back up the live files, then explicitly apply the selected deck to SAN14 GAME DATA.",
            ["Import From Deck"] = "Copy an officer from another deck with a new slot ID and cleared relationships.",
            ["Create Family"] = "Open the batch family generator for the current deck.",
            ["Move Up"] = "Move the selected officer one ID upward and keep relationship references attached to each person.",
            ["Move Down"] = "Move the selected officer one ID downward and keep relationship references attached to each person.",
            ["Move to ID"] = "Move the selected officer to the entered ID and shift the intervening slots.",
            ["Swap ID"] = "Exchange the selected officer with the officer or empty slot at the entered ID.",
            ["Normalize Yomi"] = "Repair name-yomi segments to six characters plus a terminator while preserving Extra Yomi.",
            ["Save AI Settings"] = "Save the AIAGENT command, model, arguments, and timeout.",
            ["Reset CodexSpark"] = "Restore the default CodexSpark AIAGENT settings.",
            ["Select Face"] = "Search ADD_FACE slots and preview the selected face.",
            ["Face -1"] = "Use the previous ADD_FACE slot.",
            ["Face +1"] = "Use the next ADD_FACE slot.",
            ["Random Family"] = "Generate only a new family name.",
            ["Random Given"] = "Generate only a new given name locally.",
            ["AI Given"] = "Ask AIAGENT for a new given name while keeping the family name.",
            ["AI Name"] = "Ask AIAGENT for a complete new name.",
            ["Random Name"] = "Generate a complete name using the normal generator.",
            ["Build Name Prompt"] = "Rebuild the editable AI name prompt from current officer data.",
            ["Copy Name Prompt"] = "Copy the AI name prompt to the clipboard.",
            ["Random Bonds"] = "Randomly choose affinity and occasional sworn-sibling candidates in this deck.",
            ["Select"] = "Open the formation selection checklist.",
            ["AI Generate Bio"] = "Generate a biography after using stats, traits, faces, and relationships as context.",
            ["Copy Prompt"] = "Copy the biography prompt to the clipboard.",
            ["Apply Raw Hex To Selected Record"] = "Replace the selected raw officer record with the edited hexadecimal data.",
            ["Apply relationships"] = "Save the selected relationship links and synchronize the spouse link.",
            ["Generate family into current deck"] = "Batch-create siblings with sequential years and FACE slots in empty deck slots.",
            ["Copy to deck"] = "Copy this officer to another deck with a new ID and cleared relationships.",
            ["Move to deck"] = "Copy this officer to another deck, then remove it from the current editor.",
            ["Close"] = "Close this window and return to the officer list."
        };

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        System.Windows.EventManager.RegisterClassHandler(
            typeof(System.Windows.Window),
            System.Windows.FrameworkElement.LoadedEvent,
            new System.Windows.RoutedEventHandler(Window_LoadedForViewport));
    }

    private void Window_LoadedForViewport(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Window window || _trackedWindows.ContainsKey(window)) return;

        _trackedWindows.Add(window, new WindowMinimumSize(window.MinWidth, window.MinHeight));
        window.LocationChanged += Window_ViewportChanged;
        window.SizeChanged += Window_ViewportChanged;
        window.StateChanged += Window_ViewportChanged;
        window.Closed += Window_Closed;
        FitWindowToCurrentMonitor(window);
    }

    private void Window_ViewportChanged(object? sender, System.EventArgs e)
    {
        if (sender is System.Windows.Window window) FitWindowToCurrentMonitor(window);
    }

    private void Window_Closed(object? sender, System.EventArgs e)
    {
        if (sender is not System.Windows.Window window) return;

        window.LocationChanged -= Window_ViewportChanged;
        window.SizeChanged -= Window_ViewportChanged;
        window.StateChanged -= Window_ViewportChanged;
        window.Closed -= Window_Closed;
        _trackedWindows.Remove(window);
    }

    private void FitWindowToCurrentMonitor(System.Windows.Window window)
    {
        if (_adjustingWindowBounds || window.WindowState != System.Windows.WindowState.Normal) return;

        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (handle == System.IntPtr.Zero || !GetWindowRect(handle, out var bounds)) return;

        var workArea = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        var originalMinimum = _trackedWindows[window];

        _adjustingWindowBounds = true;
        try
        {
            window.MinWidth = System.Math.Min(originalMinimum.Width, workArea.Width / dpi.DpiScaleX);
            window.MinHeight = System.Math.Min(originalMinimum.Height, workArea.Height / dpi.DpiScaleY);

            var width = System.Math.Min(bounds.Width, workArea.Width);
            var height = System.Math.Min(bounds.Height, workArea.Height);
            var left = System.Math.Clamp(bounds.Left, workArea.Left, workArea.Right - width);
            var top = System.Math.Clamp(bounds.Top, workArea.Top, workArea.Bottom - height);

            if (left != bounds.Left || top != bounds.Top || width != bounds.Width || height != bounds.Height)
            {
                SetWindowPos(handle, System.IntPtr.Zero, left, top, width, height, SetWindowPosFlags);
            }
        }
        finally
        {
            _adjustingWindowBounds = false;
        }
    }

    private readonly record struct WindowMinimumSize(double Width, double Height);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    private const uint SetWindowPosFlags = 0x0004 | 0x0010;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetWindowRect(System.IntPtr windowHandle, out NativeRect bounds);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        System.IntPtr windowHandle,
        System.IntPtr insertAfter,
        int left,
        int top,
        int width,
        int height,
        uint flags);

    private void Button_Loaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button || button.ToolTip is not null) return;
        var label = button.Content?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(label)) return;
        button.ToolTip = ButtonHelp.TryGetValue(label, out var help)
            ? help
            : $"Run '{label}'.";
        System.Windows.Controls.ToolTipService.SetInitialShowDelay(button, 350);
        System.Windows.Controls.ToolTipService.SetShowDuration(button, 15000);
    }
}