# ToddlerType

A fullscreen typing app for toddlers. Let your little one bash on the keyboard and see colorful letters appear without accidentally closing apps, opening menus, or triggering system dialogs.

## Features

- **Fullscreen, topmost window** — covers everything, stays on top
- **Random bright colors** — each character appears in a vibrant color
- **Typewriter mode** — characters accumulate, text wraps naturally
- **Smooth scrolling** — when text reaches the bottom 1/3, it smoothly scrolls up
- **System key blocking** — Win key, Alt+Tab, Alt+F4, function keys, Ctrl combos all blocked
- **Accessibility shortcut blocking** — StickyKeys, FilterKeys, ToggleKeys popups disabled
- **Mouse protection** — only left-click works (for cursor positioning), right/middle click blocked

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

- Windows 10/11
- .NET 8 Runtime (or run the self-contained build)

## Building

```powershell
dotnet build --configuration Release
```

The executable will be at `ToddlerType\bin\Release\net8.0-windows\ToddlerType.exe`

## Technical Details

Uses low-level Windows hooks (`WH_KEYBOARD_LL` and `WH_MOUSE_LL`) to intercept input at the system level, ensuring keys like Win and Alt+Tab are blocked even when focused elsewhere. Built with WPF on .NET 8.

## License

Do whatever you want with it. Made for my toddler.
