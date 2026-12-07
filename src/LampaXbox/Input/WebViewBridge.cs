using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;

namespace LampaXbox.Input
{
    /// <summary>
    /// Sends synthetic keyboard events into Lampa's existing keypad handler.
    ///
    /// Lampa reads legacy <c>keyCode</c>/<c>which</c> values; Chromium still accepts
    /// them on KeyboardEvent, but we also define them explicitly so the value cannot
    /// be lost. Arrow keys are handled on keydown, Enter on keyup, which is exactly
    /// what src/core/keypad.js expects.
    /// </summary>
    internal sealed class WebViewBridge
    {
        private readonly WebView2 _webView;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public WebViewBridge(WebView2 webView)
        {
            _webView = webView;
        }

        public async Task SendKeyAsync(int keyCode, bool isDown)
        {
            var core = _webView?.CoreWebView2;
            if (core == null) return;

            var type = isDown ? "keydown" : "keyup";
            var script =
                $"window.__lampaXboxKey&&window.__lampaXboxKey('{type}',{keyCode});";

            await ExecuteSerializedAsync(core, script, $"SendKey({keyCode}, {isDown})");
        }

        public async Task InvokeAsync(string script)
        {
            var core = _webView?.CoreWebView2;
            if (core == null || string.IsNullOrWhiteSpace(script)) return;

            await ExecuteSerializedAsync(core, script, "Invoke");
        }

        private async Task ExecuteSerializedAsync(
            Microsoft.Web.WebView2.Core.CoreWebView2 core,
            string script,
            string operation)
        {
            // Keydown/keyup must reach the page in order. Fire-and-forget calls
            // can otherwise overtake each other on a busy UI thread.
            await _gate.WaitAsync();

            try
            {
                await core.ExecuteScriptAsync(script);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"{operation} failed: {ex.Message}");
            }
            finally
            {
                _gate.Release();
            }
        }

        public const string InjectionScript = @"
(function () {
    if (window.__lampaXboxKey) return;

    var names = {
        37: 'ArrowLeft',
        38: 'ArrowUp',
        39: 'ArrowRight',
        40: 'ArrowDown',
        13: 'Enter',
        27: 'Escape',
        32: ' ',
        8: 'Backspace',
        176: 'MediaFastForward',
        177: 'MediaRewind',
        457: 'Info',
        10133: 'Settings'
    };

    window.__lampaXboxKey = function (type, code) {
        try {
            var event = new KeyboardEvent(type, {
                bubbles: true,
                cancelable: true,
                key: names[code] || 'Unidentified'
            });

            Object.defineProperty(event, 'keyCode', { get: function () { return code; } });
            Object.defineProperty(event, 'which', { get: function () { return code; } });
            Object.defineProperty(event, 'charCode', {
                get: function () { return code === 13 ? 13 : 0; }
            });

            window.dispatchEvent(event);
        } catch (e) {
            console.error('lampa-xbox key dispatch failed', e);
        }
    };
})();
";
    }
}
