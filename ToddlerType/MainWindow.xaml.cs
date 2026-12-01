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
        
        _mouseHook = new MouseHook();
        
        // Block ALL built-in keyboard handling — we do it ourselves
        TypeArea.PreviewKeyDown += (s, e) => e.Handled = true;
        TypeArea.PreviewKeyUp += (s, e) => e.Handled = true;
        TypeArea.PreviewTextInput += (s, e) => e.Handled = true;
        
        // Block context menu, and manually move caret on right-click.
        // RichTextBox doesn't move the caret on right-click by default.
        // We must use Dispatcher.BeginInvoke so our caret assignment runs AFTER
        // WPF finishes processing the full mouse event chain — otherwise it gets
        // overwritten by the control's own GotFocus/MouseDown handling.
        TypeArea.ContextMenu = null;
        TypeArea.PreviewMouseRightButtonDown += (s, e) =>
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
            e.Handled = true; // suppress context menu
        };
        // Block middle and extra buttons
        TypeArea.PreviewMouseDown += (s, e) => {
            if (e.ChangedButton != MouseButton.Left && e.ChangedButton != MouseButton.Right)
                e.Handled = true;
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        AccessibilityHelper.DisableAccessibilityShortcuts();
        _keyboardHook.Install();
        _mouseHook.Install();
        TypeArea.Focus();
        
        // Give both hooks the HWND so they only block input when we're the foreground window
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        _keyboardHook.MainWindowHandle = hwnd;
        _mouseHook.MainWindowHandle = hwnd;
        
        // Use the outer ScrollViewer directly — it supports pixel-level scrolling
        // (CanContentScroll="False"), unlike the RichTextBox's internal one which
        // only snaps to whole line heights.
        _scrollAnimator = new ScrollAnimator(OuterScroll);
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _keyboardHook.Dispose();
        _mouseHook.Dispose();
        AccessibilityHelper.RestoreAccessibilityShortcuts();
    }
    
    private void Window_Activated(object sender, EventArgs e)
    {
        Topmost = true;
        TypeArea.Focus();
    }
    
    private void Window_Deactivated(object sender, EventArgs e)
    {
        // Let Task Manager / Ctrl+Alt+Del show on top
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
                System.Diagnostics.Debug.WriteLine($"Key error: {ex.Message}");
            }
        });
    }

    private void InsertCharacter(char ch)
    {
        // Get the current paragraph (create one if needed)
        var para = GetOrCreateParagraph();
        
        // Snapshot the caret TextPointer with Forward gravity so we can relocate after insert
        var insertAt = TypeArea.CaretPosition.GetInsertionPosition(LogicalDirection.Forward);
        
        // Create a Run with the color set BEFORE insertion (avoids white override)
        var run = new Run(ch.ToString())
        {
            Foreground = GetRandomBrightBrush()
        };
        
        // Find whether we're inserting mid-paragraph or at the end
        // We do this by walking the Inlines and finding where the caret sits
        Inline? inlineAfterCaret = GetInlineAfterCaret(para, insertAt);
        
        if (inlineAfterCaret == null)
        {
            // Caret is at end — just append
            para.Inlines.Add(run);
        }
        else
        {
            // Caret is mid-paragraph — insert before that inline
            para.Inlines.InsertBefore(inlineAfterCaret, run);
        }
        
        // CRITICAL: explicitly move caret to end of the inserted Run
        // This is what fixes the "typing backwards" bug —
        // programmatic insertions do NOT move the caret automatically
        TypeArea.CaretPosition = run.ContentEnd;
    }

    private void InsertLineBreak()
    {
        var para = GetOrCreateParagraph();
        var insertAt = TypeArea.CaretPosition.GetInsertionPosition(LogicalDirection.Forward);
        
        var lb = new LineBreak();
        
        Inline? inlineAfterCaret = GetInlineAfterCaret(para, insertAt);
        if (inlineAfterCaret == null)
            para.Inlines.Add(lb);
        else
            para.Inlines.InsertBefore(inlineAfterCaret, lb);
        
        // Move caret after the line break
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
