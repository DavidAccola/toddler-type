# ToddlerType

A fullscreen typing app for toddlers. Let your little one bash on the keyboard and see colorful letters appear without accidentally closing apps, opening menus, or triggering system dialogs.

## Features

- **Fullscreen, topmost window** — covers everything, stays on top
- **Random bright colors** — each character appears in a vibrant color
- **Typewriter mode** — characters accumulate, text wraps naturally
- **Smooth scrolling** — animates smoothly when the text scrolls
- **System key blocking** — Win key, Alt+Tab, Alt+F4, function keys, Ctrl combos all blocked
- **Accessibility shortcut blocking** — StickyKeys, FilterKeys, ToggleKeys popups disabled
- **Mouse protection** — only the dominant (primary) click works for cursor positioning; non-dominant click, middle-click, and scroll wheel are blocked

## Allowed Keys

- Letters A-Z (with proper Shift/CapsLock handling)
- Numbers 0-9 (Shift gives symbols: !@#$%^&*())
- Punctuation: `` ~`!@#$%^&*()_+-=[]{}|;':",./<>? ``
- Space, Enter, Backspace, Delete

> **Note:** Key mapping is hardcoded for **US QWERTY** keyboards. On other layouts
> (AZERTY, QWERTZ, Dvorak, etc.) punctuation and some symbol keys will produce
> incorrect characters.

## Exit

Press **Ctrl+Shift+Delete** to close the app. This is the only way out!

## Requirements

- Windows 10/11 (64-bit)
- .NET 8 Runtime (or use the self-contained installer)

## Building

```powershell
dotnet build --configuration Release
```

The executable will be at `ToddlerType\bin\Release\net8.0-windows\ToddlerType.exe`

## Technical Details

Uses low-level Windows hooks (`WH_KEYBOARD_LL` and `WH_MOUSE_LL`) to intercept input at the system level, ensuring keys like Win and Alt+Tab are blocked only while ToddlerType is the foreground window. Built with WPF on .NET 8.

## License

MIT License

Copyright (c) 2026 David Accola

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
