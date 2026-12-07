namespace LampaXbox
{
    /// <summary>
    /// Local, per-build settings. No secrets here.
    /// </summary>
    internal static class AppConfig
    {
        /// <summary>
        /// If a prepared Lampa build exists in Web\lampa, load it instead of the public site.
        /// </summary>
        public const bool PreferLocalAssets = true;

        /// <summary>
        /// Public fallback. Change this to your own fork deployment when you host it.
        /// </summary>
        public const string RemoteUrl = "https://lampa.mx/";

        public const string LocalHost = "lampa.local";
        public const string LocalIndex = "index.html";

        /// <summary>
        /// Lampa detects "Windows NT" as a desktop browser and switches to mouse navigation.
        /// A TV user agent makes Platform.tvbox() true and keeps navigation_type=controll.
        /// Keep "Windows NT" out of this string.
        /// </summary>
        public const string UserAgent =
            "Mozilla/5.0 (Linux; Android 12; Xbox Series X) AppleWebKit/537.36 " +
            "(KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36 Android TV";

        /// <summary>
        /// Allow http:// requests from the https://lampa.local page (TorrServer on LAN).
        /// Also requires the app to be restarted. Security trade-off: keep false unless needed.
        /// </summary>
        public const bool AllowInsecureContent = false;

        /// <summary>
        /// Show a small build/diagnostic overlay for a few seconds after startup.
        /// </summary>
#if DEBUG
        public const bool ShowDebugOverlay = true;
#else
        public const bool ShowDebugOverlay = false;
#endif
    }
}
