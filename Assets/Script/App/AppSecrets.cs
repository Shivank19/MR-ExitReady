// Copyright (c) MR-ExitReady contributors.

using UnityEngine;

namespace MRExitReady.App
{
    /// <summary>
    /// API keys and endpoints, kept out of git. Create the asset once per machine with
    /// <b>Assets > Create > ExitReady > App Secrets</b>, save it as
    /// <c>Assets/Resources/AppSecrets.asset</c> (that path is in <c>.gitignore</c>) and paste the
    /// gateway key into it. Never put keys in serialized fields of scene objects: scenes are tracked.
    /// </summary>
    [CreateAssetMenu(menuName = "ExitReady/App Secrets", fileName = "AppSecrets")]
    public class AppSecrets : ScriptableObject
    {
        /// <summary>Path under a Resources folder, without the extension.</summary>
        public const string ResourcePath = "AppSecrets";

        [Tooltip("UMN AI Gateway base URL.")]
        [SerializeField] private string gatewayBaseUrl = "https://api.aigateway.umn.edu";

        [Tooltip("UMN AI Gateway key (starts with sk-). This asset is git-ignored; keep it that way.")]
        [SerializeField] private string gatewayKey = "";

        private static AppSecrets _cached;
        private static bool _loaded;

        public string GatewayBaseUrl => string.IsNullOrWhiteSpace(gatewayBaseUrl) ? null : gatewayBaseUrl.Trim();
        public string GatewayKey => string.IsNullOrWhiteSpace(gatewayKey) ? null : gatewayKey.Trim();

        /// <summary>The secrets asset, or null if this machine doesn't have one.</summary>
        public static AppSecrets Load()
        {
            if (!_loaded)
            {
                _cached = Resources.Load<AppSecrets>(ResourcePath);
                _loaded = true;
            }

            return _cached;
        }

        /// <summary>
        /// The gateway URL and key, or false with a message saying how to set them up.
        /// </summary>
        public static bool TryGetGateway(out string baseUrl, out string key, out string error)
        {
            var secrets = Load();
            baseUrl = secrets != null ? secrets.GatewayBaseUrl : null;
            key = secrets != null ? secrets.GatewayKey : null;

            if (secrets == null)
            {
                error = "No AppSecrets asset. Create one with Assets > Create > ExitReady > App Secrets " +
                        "and save it as Assets/Resources/AppSecrets.asset.";
                return false;
            }

            if (key == null || key.StartsWith("<"))
            {
                error = "AppSecrets has no gateway key. Paste it into Assets/Resources/AppSecrets.asset.";
                return false;
            }

            baseUrl ??= "https://api.aigateway.umn.edu";
            error = null;
            return true;
        }
    }
}
