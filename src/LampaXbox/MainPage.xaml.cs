using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using LampaXbox.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace LampaXbox
{
    public sealed partial class MainPage : Page
    {
        private WebViewBridge _bridge;
        private GamepadRouter _gamepad;
        private bool _isError;
        private bool _localMappingSet;

        public MainPage()
        {
            InitializeComponent();

            NavigationCacheMode = NavigationCacheMode.Required;

            Loaded += MainPage_Loaded;
            Unloaded += MainPage_Unloaded;

            HidePointer();
        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            HidePointer();

            if (_gamepad != null) return;

            try
            {
                await Browser.EnsureCoreWebView2Async();

                await ConfigureWebViewAsync();

                _bridge = new WebViewBridge(Browser);
                _gamepad = new GamepadRouter(
                    _bridge,
                    () => _isError,
                    Retry);
                _gamepad.Start();

                Window.Current.Activated += Window_Activated;

                NavigateHome();
            }
            catch (Exception ex)
            {
                ShowError("WebView2 не инициализировался: " + ex.Message);
            }
        }

        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            Window.Current.Activated -= Window_Activated;

            if (_gamepad != null)
            {
                _gamepad.Dispose();
                _gamepad = null;
            }

            _bridge = null;
            _localMappingSet = false;
        }

        private void Window_Activated(object sender, WindowActivatedEventArgs e)
        {
            if (e.WindowActivationState == CoreWindowActivationState.Deactivated)
            {
                _gamepad?.Reset();
            }
            else
            {
                Browser.Focus(FocusState.Programmatic);
            }
        }

        private async Task ConfigureWebViewAsync()
        {
            var core = Browser.CoreWebView2;
            if (core == null) return;

            var settings = core.Settings;
            settings.AreDefaultContextMenusEnabled = false;
#if DEBUG
            settings.AreDevToolsEnabled = true;
#else
            settings.AreDevToolsEnabled = false;
#endif
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = false;
            settings.IsSwipeNavigationEnabled = false;
            settings.UserAgent = AppConfig.UserAgent;

            core.NewWindowRequested += Core_NewWindowRequested;
            core.ProcessFailed += Core_ProcessFailed;

            await core.AddScriptToExecuteOnDocumentCreatedAsync(WebViewBridge.InjectionScript);
        }

        private void Core_NewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;

            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) &&
                (uri.Scheme == "http" || uri.Scheme == "https"))
            {
                Browser.CoreWebView2?.Navigate(uri.AbsoluteUri);
            }
        }

        private void Core_ProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            _localMappingSet = false;
            ShowError("Процесс WebView2 завершился: " + e.ProcessFailedKind);
        }

        private void NavigateHome()
        {
            var core = Browser.CoreWebView2;
            if (core == null) return;

            _isError = false;
            ErrorPanel.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Visible;
            LoadingText.Text = "Загрузка…";

            try
            {
                var localRoot = Path.Combine(
                    Package.Current.InstalledLocation.Path,
                    "Web",
                    "lampa");

                var localIndex = Path.Combine(localRoot, "index.html");

                if (AppConfig.PreferLocalAssets && File.Exists(localIndex))
                {
                    try
                    {
                        if (!_localMappingSet)
                        {
                            core.SetVirtualHostNameToFolderMapping(
                                AppConfig.LocalHost,
                                localRoot,
                                CoreWebView2HostResourceAccessKind.Allow);

                            _localMappingSet = true;
                        }

                        core.Navigate(
                            $"https://{AppConfig.LocalHost}/{AppConfig.LocalIndex}");

                        Debug.WriteLine("Lampa: local assets " + localRoot);
                        _ = ShowDebugInfo($"local: {localRoot}");
                    }
                    catch (Exception ex)
                    {
                        // Mapping can fail on some OS builds; the remote site is a safe fallback.
                        Debug.WriteLine("Local asset mapping failed: " + ex.Message);
                        core.Navigate(AppConfig.RemoteUrl);
                    }
                }
                else
                {
                    core.Navigate(AppConfig.RemoteUrl);

                    Debug.WriteLine("Lampa: remote " + AppConfig.RemoteUrl);
                    _ = ShowDebugInfo("remote: " + AppConfig.RemoteUrl);
                }
            }
            catch (Exception ex)
            {
                ShowError("Не удалось открыть Lampa: " + ex.Message);
            }
        }

        private void Browser_Loaded(object sender, RoutedEventArgs e)
        {
            Browser.Focus(FocusState.Programmatic);
        }

        private void Browser_NavigationCompleted(
            WebView2 sender,
            CoreWebView2NavigationCompletedEventArgs args)
        {
            if (args.IsSuccess)
            {
                _isError = false;
                LoadingPanel.Visibility = Visibility.Collapsed;
                ErrorPanel.Visibility = Visibility.Collapsed;
                Browser.Focus(FocusState.Programmatic);
            }
            else
            {
                ShowError("Ошибка навигации: " + args.WebErrorStatus);
            }
        }

        private void Retry()
        {
            if (_isError)
            {
                NavigateHome();
            }
        }

        private void ShowError(string message)
        {
            _isError = true;
            LoadingPanel.Visibility = Visibility.Collapsed;
            ErrorText.Text = message;
            ErrorPanel.Visibility = Visibility.Visible;
        }

        private void HidePointer()
        {
            try
            {
                var window = Window.Current;
                if (window?.CoreWindow != null)
                {
                    window.CoreWindow.PointerCursor = null;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("HidePointer failed: " + ex.Message);
            }
        }

        private async Task ShowDebugInfo(string prefix)
        {
            if (!AppConfig.ShowDebugOverlay) return;

            try
            {
                var core = Browser.CoreWebView2;
                var runtime = core?.Environment?.BrowserVersionString ?? "unknown";

                DebugText.Text =
                    $"Lampa Xbox\n" +
                    $"{prefix}\n" +
                    $"WebView2: {runtime}\n" +
                    $"UA: {AppConfig.UserAgent}";

                DebugPanel.Visibility = Visibility.Visible;

                await Task.Delay(6000);

                DebugPanel.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("ShowDebugInfo failed: " + ex.Message);
            }
        }
    }
}
