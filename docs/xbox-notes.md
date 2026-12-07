# Xbox / WebView2 notes

## Why WebView2

The older UWP `WebView` (EdgeHTML) is still usable, but WebView2 is the current
runtime on Xbox and supports modern JS, workers and service workers. Microsoft
announced Xbox support in November 2023. Some Learn pages still say "WebView2 is
not yet supported on Xbox" — those pages are stale.

Known good UWP combination:

- Windows 11 SDK 10.0.22621
- `Microsoft.UI.Xaml` 2.8.x (brings the XAML `WebView2` control)
- `Microsoft.Web.WebView2` 1.0.2210.x or newer

## Local assets

`CoreWebView2.SetVirtualHostNameToFolderMapping` maps a host name to a package
folder. We use:

- host: `lampa.local`
- folder: `<installed location>\Web\lampa`
- URL: `https://lampa.local/index.html`

This gives a secure context and keeps relative URLs working. If `index.html` is
missing, the app falls back to `AppConfig.RemoteUrl`.

## Platform detection

Lampa's `src/core/platform.js` checks the UA. A stock WebView2 UA contains
`Windows NT`, which makes Lampa choose `platform = browser` and then
`navigation_type = mouse`. Gamepad navigation still "works" partially, but focus
and hover behaviour are wrong for a TV.

Using a UA without `Windows NT` and with `Android TV`:

- `Platform.get()` returns `''` (unknown platform, no Android-specific code)
- `Platform.tvbox()` returns `true` because of the `android tv` match
- `Platform.tv()` returns `true`
- `Platform.mouse()` returns `false`
- default `navigation_type` becomes `controll`

Do not use `lampa_client` in the UA: that selects the Android platform and may
enable Android-only code paths.

## Key codes used by Lampa

From `src/core/keypad.js`:

| Action | keyCode |
|---|---|
| Left | 37 |
| Up | 38 |
| Right | 39 |
| Down | 40 |
| Enter | 13 (handled on keyup) |
| Back | 27 (also 8, 461, 10009, 88) |
| Play/pause | 32 |
| Rewind | 177 |
| Fast forward | 176 |
| Info | 457 |
| Settings | 10133 |

The bridge dispatches a `KeyboardEvent` on `window` and defines `keyCode`,
`which` and `charCode` via `Object.defineProperty`. Lampa reads the legacy
values, so this is required.

## Focus and input

- The gamepad is polled with `Windows.Gaming.Input.Gamepad` every 33 ms.
- Directional input is edge-triggered and repeated while held (350 ms initial
  delay, then 120 ms).
- A/B/View keyups are sent on release; A long press relies on Lampa's own
  800 ms timer.
- `MainPage` releases all synthetic keys when the app is deactivated.
- `RequiresPointer="Never"` and a null `PointerCursor` keep the Xbox mouse
  pointer out of the way; a physical mouse still works if the user wants it.

## Debugging on Xbox

1. Enable Dev Mode and open Dev Home to get the console IP and PIN.
2. Deploy from Visual Studio with "Remote Machine" and "Universal" auth.
3. For WebView2 DevTools, set before creating the WebView:

   ```
   WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--enable-features=msEdgeDevToolsWdpRemoteDebugging
   ```

4. Open `edge://inspect` on a PC and connect to `https://<xbox-ip>:11443`.
