using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace ToddlerType;

public partial class MainWindow : Window
{
    private readonly KeyboardHook _keyboardHook;
    private readonly MouseHook _mouseHook;
    private readonly LockScreenHelper _lockScreenHelper = new();
    private readonly Random _random = new();
    
    // Bright, vibrant colors that toddlers love
    private readonly SolidColorBrush[] _brightBrushes;

    private ScrollAnimator? _scrollAnimator;

    public MainWindow()
    {
        InitializeComponent();
        
        _brightBrushes = new SolidColorBrush[]
        {
            new(Color.FromRgb(255, 80, 80)),      // Red
            new(Color.FromRgb(255, 160, 40)),     // Orange  
            new(Color.FromRgb(255, 240, 60)),     // Yellow
            new(Color.FromRgb(80, 255, 80)),      // Green
            new(Color.FromRgb(60, 240, 240)),     // Cyan
            new(Color.FromRgb(100, 180, 255)),    // Sky Blue
            new(Color.FromRgb(200, 100, 255)),    // Purple
            new(Color.FromRgb(255, 100, 220)),    // Pink
            new(Color.FromRgb(255, 255, 255)),    // White
            new(Color.FromRgb(120, 255, 200)),    // Mint
            new(Color.FromRgb(255, 200, 120)),    // Peach
        };
        foreach (var brush in _brightBrushes)
            brush.Freeze();
        
        _keyboardHook = new KeyboardHook();
        _keyboardHook.KeyPressed += OnKeyPressed;
        _keyboardHook.CtrlAltDeleteDetected += OnCtrlAltDeleteDetected;
        
        _mouseHook = new MouseHook();
        
        // Block ALL built-in keyboard handling — we do it ourselves
        TypeArea.PreviewKeyDown += (s, e) => e.Handled = true;
        TypeArea.PreviewKeyUp += (s, e) => e.Handled = true;
        TypeArea.PreviewTextInput += (s, e) => e.Handled = true;
        
        // No context menu; block middle and extra buttons
        TypeArea.ContextMenu = null;
        TypeArea.PreviewMouseDown += (s, e) => {
            if (e.ChangedButton != MouseButton.Left && e.ChangedButton != MouseButton.Right)
                e.Handled = true;
        };
        
        // Prevent double-click (word select) and triple-click (line select).
        // On multi-click, just move the caret to where they clicked instead.
        TypeArea.PreviewMouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount >= 2)
            {
                var pos = TypeArea.GetPositionFromPoint(e.GetPosition(TypeArea), true);
                if (pos != null)
                    TypeArea.CaretPosition = pos;
                e.Handled = true;
            }
        };
        
        // Prevent drag-and-drop: when the mouse moves with button held, mark as
        // handled to stop the RichTextBox from initiating a drag gesture.
        TypeArea.PreviewMouseMove += (s, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                e.Handled = true;
        };
        
        // Disable drag-and-drop within the RichTextBox.
        // Per Microsoft docs: handle the Preview drag events and mark as handled
        // to replace/disable the built-in drag-and-drop on TextBox/RichTextBox.
        DataObject.AddCopyingHandler(TypeArea, (s, e) => { if (e.IsDragDrop) e.CancelCommand(); });
        TypeArea.PreviewDragEnter += (s, e) => e.Handled = true;
        TypeArea.PreviewDragOver  += (s, e) => e.Handled = true;
        TypeArea.PreviewDrop      += (s, e) => e.Handled = true;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // DEBUG: Unique color dot each build — seed from exe timestamp so it changes every publish
        try
        {
            var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName;
            var buildTime = System.IO.File.GetLastWriteTime(exePath);
            var rng = new Random(buildTime.GetHashCode());
            Color[] debugColors = [Colors.Red, Colors.Orange, Colors.Yellow, Colors.Lime,
                                   Colors.Cyan, Colors.Magenta, Colors.White, Colors.HotPink];
            BuildIndicator.Background = new SolidColorBrush(debugColors[rng.Next(debugColors.Length)]);
            Logger.Log($"[App] Started (build: {buildTime:HH:mm:ss})");
        }
        catch { Logger.Log("[App] Started"); }

        AccessibilityHelper.DisableAccessibilityShortcuts();
        _lockScreenHelper.Enable();
        _keyboardHook.Install();
        _mouseHook.Install();
        TypeArea.Focus();
        
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        _keyboardHook.MainWindowHandle = hwnd;
        _mouseHook.MainWindowHandle = hwnd;

        // Right-click moves the caret, same as left-click.
        // RichTextBox only does this for left-click by default, so we handle it manually.
        // Dispatcher.BeginInvoke defers the assignment until after WPF's own mouse
        // event processing finishes, so our position doesn't get overwritten.
        TypeArea.PreviewMouseRightButtonDown += (s, ev) =>
        {
            var clickPoint = Mouse.GetPosition(TypeArea);
            Dispatcher.BeginInvoke(() =>
            {
                var pos = TypeArea.GetPositionFromPoint(clickPoint, true);
                if (pos != null)
                {
                    TypeArea.CaretPosition = pos;
                    TypeArea.Focus();
                }
            });
        };

        _scrollAnimator = new ScrollAnimator(OuterScroll);

        // Check for updates in background — won't block startup
        UpdateChecker.UpdateAvailable += version =>
        {
            UpdateText.Text = $"Update v{version} available — click to download";
            UpdateBanner.Visibility = System.Windows.Visibility.Visible;
            Logger.Log($"[Update] Banner shown for v{version}");
        };
        UpdateChecker.CheckInBackground(Dispatcher);
    }

    private void UpdateBanner_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        UpdateChecker.OpenReleasesPage();
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _keyboardHook.Dispose();
        _mouseHook.Dispose();
        _lockScreenHelper.Dispose();
        AccessibilityHelper.RestoreAccessibilityShortcuts();
    }

    private void OnCtrlAltDeleteDetected()
    {
        // Called from hook thread. Restore settings synchronously here — don't use
        // Dispatcher.BeginInvoke because the security screen may kill our message pump
        // before the dispatcher gets a chance to run.
        // Registry writes don't need the UI thread.
        _lockScreenHelper.Restore();
        AccessibilityHelper.RestoreAccessibilityShortcuts();
        Logger.Log("[App] Ctrl+Alt+Delete cleanup complete (sync)");
    }
    
    private void Window_Activated(object sender, EventArgs e)
    {
        Topmost = true;
        TypeArea.Focus();
        // Re-enable protections in case they were restored by Ctrl+Alt+Delete detection
        // but the user cancelled and came back to the app
        _lockScreenHelper.Enable();
        AccessibilityHelper.DisableAccessibilityShortcuts();
    }
    
    private void Window_Deactivated(object sender, EventArgs e)
    {
        // Let Ctrl+Alt+Del security screen show on top
        Topmost = false;
    }

    private void OnKeyPressed(KeyboardHook.KeyEventInfo keyInfo)
    {
        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                if (keyInfo.IsBackspace)
                    HandleBackspace();
                else if (keyInfo.IsDelete)
                    HandleDelete();
                else if (keyInfo.IsEnter)
                    InsertLineBreak();
                else if (keyInfo.Character != '\0' && keyInfo.Character != '\b' && keyInfo.Character != '\x7F' && keyInfo.Character != '\n')
                    InsertCharacter(keyInfo.Character);
                
                TypeArea.Focus();
                
                // Scroll after layout updates
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, ScrollToBottom);
            }
            catch (Exception ex)
            {
                Logger.Log($"[Key] EXCEPTION: {ex.GetType().Name}: {ex.Message}");
            }
        });
    }

    private void InsertCharacter(char ch)
    {
        var para = GetOrCreateParagraph();
        
        // Snapshot the caret position before insertion — used to find which inline
        // to insert before (not the insertion target itself)
        var caretAnchor = TypeArea.CaretPosition.GetInsertionPosition(LogicalDirection.Forward);
        
        // Create a Run with the color set BEFORE insertion (avoids white override)
        var run = new Run(ch.ToString())
        {
            Foreground = GetRandomBrightBrush()
        };
        
        Inline? inlineAfterCaret = GetInlineAfterCaret(para, caretAnchor);
        
        if (inlineAfterCaret == null)
            para.Inlines.Add(run);
        else
            para.Inlines.InsertBefore(inlineAfterCaret, run);
        
        // CRITICAL: explicitly move caret to end of the inserted Run
        // Programmatic insertions do NOT move the caret automatically
        TypeArea.CaretPosition = run.ContentEnd;
    }

    private void InsertLineBreak()
    {
        var para = GetOrCreateParagraph();
        var caretAnchor = TypeArea.CaretPosition.GetInsertionPosition(LogicalDirection.Forward);
        
        var lb = new LineBreak();
        
        Inline? inlineAfterCaret = GetInlineAfterCaret(para, caretAnchor);
        if (inlineAfterCaret == null)
            para.Inlines.Add(lb);
        else
            para.Inlines.InsertBefore(inlineAfterCaret, lb);
        
        TypeArea.CaretPosition = lb.ContentEnd;
    }

    private void HandleBackspace()
    {
        if (!TypeArea.Selection.IsEmpty)
        {
            TypeArea.Selection.Text = "";
            return;
        }
        
        var caret = TypeArea.CaretPosition;
        var prev = caret.GetNextInsertionPosition(LogicalDirection.Backward);
        if (prev != null)
        {
            new TextRange(prev, caret).Text = "";
        }
    }

    private void HandleDelete()
    {
        if (!TypeArea.Selection.IsEmpty)
        {
            TypeArea.Selection.Text = "";
            return;
        }
        
        var caret = TypeArea.CaretPosition;
        var next = caret.GetNextInsertionPosition(LogicalDirection.Forward);
        if (next != null)
        {
            new TextRange(caret, next).Text = "";
        }
    }

    // Returns the first Inline whose ContentStart is at or after the given TextPointer,
    // or null if the caret is past all inlines (i.e., at the end).
    private static Inline? GetInlineAfterCaret(Paragraph para, TextPointer caretPos)
    {
        foreach (Inline inline in para.Inlines)
        {
            // Compare positions: if the inline starts at or after the caret, insert before it
            var comparison = inline.ContentStart.CompareTo(caretPos);
            if (comparison >= 0)
                return inline;
        }
        return null;
    }

    private Paragraph GetOrCreateParagraph()
    {
        if (TypeArea.Document.Blocks.FirstBlock is Paragraph p)
            return p;
        
        var para = new Paragraph();
        TypeArea.Document.Blocks.Add(para);
        return para;
    }

    private SolidColorBrush GetRandomBrightBrush()
    {
        return _brightBrushes[_random.Next(_brightBrushes.Length)];
    }

    // ── Scroll logic ──────────────────────────────────────────────────────────

    private void ScrollToBottom()
    {
        if (_scrollAnimator == null) return;
        var target = OuterScroll.ScrollableHeight;
        if (target > OuterScroll.VerticalOffset)
            _scrollAnimator.ScrollTo(target);
    }

    protected override void OnKeyDown(KeyEventArgs e)        { e.Handled = true; }
    protected override void OnPreviewKeyDown(KeyEventArgs e) { e.Handled = true; }
}
