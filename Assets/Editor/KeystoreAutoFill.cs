#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Security.Cryptography;
using System.Text;

[InitializeOnLoad]
public class KeystoreAutoFill
{
    [System.Serializable]
    private class CredentialsData
    {
        public string password = "";
        public string alias = "";
        public string aliasPassword = "";
    }

    // Legacy global keys (cleaned up so other projects don't read them)
    private const string LEGACY_PASSWORD_KEY = "KeystoreAutoFill_Password";
    private const string LEGACY_ALIAS_KEY = "KeystoreAutoFill_Alias";
    private const string LEGACY_ALIAS_PASS_KEY = "KeystoreAutoFill_AliasPass";

    // Track the last known keystore path
    private static string lastKeystorePath;

    static KeystoreAutoFill()
    {
        EditorApplication.delayCall += Initialize;
    }

    private static void Initialize()
    {
        lastKeystorePath = PlayerSettings.Android.keystoreName;

        EditorApplication.update += DelayedKeystoreCheck;
        AutoFillNow(); // Fill immediately if keystore exists
    }

    private static void DelayedKeystoreCheck()
    {
        var currentKeystore = PlayerSettings.Android.keystoreName;

        if (currentKeystore != lastKeystorePath)
        {
            lastKeystorePath = currentKeystore;
            AutoFillNow();
        }
    }

    public static void AutoFillNow()
    {
        if (string.IsNullOrEmpty(PlayerSettings.Android.keystoreName))
            return;

        // Verify keystore file existence (handling both absolute and project-relative paths)
        string keystorePath = PlayerSettings.Android.keystoreName;
        bool exists = File.Exists(keystorePath) || 
                      File.Exists(Path.Combine(Directory.GetCurrentDirectory(), keystorePath));

        if (!exists)
            return;

        CredentialsData creds = LoadCredentials();

        bool appliedAny = false;

        if (!string.IsNullOrEmpty(creds.password))
        {
            PlayerSettings.Android.keystorePass = creds.password;
            appliedAny = true;
        }

        if (!string.IsNullOrEmpty(creds.alias))
        {
            PlayerSettings.Android.keyaliasName = creds.alias;
            appliedAny = true;
        }

        if (!string.IsNullOrEmpty(creds.aliasPassword))
        {
            PlayerSettings.Android.keyaliasPass = creds.aliasPassword;
            appliedAny = true;
        }

        if (appliedAny)
        {
            Debug.Log($"[KeystoreAutoFill] Keystore credentials auto-applied for project: {Application.productName}");
        }
    }

    private static string SettingsFilePath
    {
        get
        {
            // Project root / UserSettings / KeystoreAutoFill.json
            // UserSettings is ignored by git and local to this specific project
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.Combine(projectRoot, "UserSettings", "KeystoreAutoFill.json");
        }
    }

    private static string GetProjectPrefKey(string key)
    {
        // Unique hash per project directory to prevent cross-project key collisions in EditorPrefs
        string projectPath = Application.dataPath.ToLowerInvariant();
        using (var md5 = MD5.Create())
        {
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(projectPath));
            string hashStr = System.BitConverter.ToString(hash).Replace("-", "").Substring(0, 12).ToLowerInvariant();
            return $"KeystoreAutoFill_{hashStr}_{key}";
        }
    }

    private static CredentialsData LoadCredentials()
    {
        CredentialsData data = new CredentialsData();
        string filePath = SettingsFilePath;

        // 1. Try loading from project-local UserSettings file
        if (File.Exists(filePath))
        {
            try
            {
                string json = File.ReadAllText(filePath);
                if (!string.IsNullOrEmpty(json))
                {
                    data = JsonUtility.FromJson<CredentialsData>(json) ?? new CredentialsData();
                    return data;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[KeystoreAutoFill] Error loading local credentials file: " + ex.Message);
            }
        }

        // 2. Fallback to project-scoped EditorPrefs
        data.password = EditorPrefs.GetString(GetProjectPrefKey("Password"), "");
        data.alias = EditorPrefs.GetString(GetProjectPrefKey("Alias"), "");
        data.aliasPassword = EditorPrefs.GetString(GetProjectPrefKey("AliasPass"), "");

        return data;
    }

    private static void SaveCredentials(CredentialsData data)
    {
        // 1. Save to project UserSettings folder
        try
        {
            string filePath = SettingsFilePath;
            string dir = Path.GetDirectoryName(filePath);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(filePath, json);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[KeystoreAutoFill] Failed to save credentials file: " + ex.Message);
        }

        // 2. Save to project-scoped EditorPrefs
        EditorPrefs.SetString(GetProjectPrefKey("Password"), data.password ?? "");
        EditorPrefs.SetString(GetProjectPrefKey("Alias"), data.alias ?? "");
        EditorPrefs.SetString(GetProjectPrefKey("AliasPass"), data.aliasPassword ?? "");

        // 3. Clean up old global EditorPrefs keys so other projects don't accidentally read them
        if (EditorPrefs.HasKey(LEGACY_PASSWORD_KEY)) EditorPrefs.DeleteKey(LEGACY_PASSWORD_KEY);
        if (EditorPrefs.HasKey(LEGACY_ALIAS_KEY)) EditorPrefs.DeleteKey(LEGACY_ALIAS_KEY);
        if (EditorPrefs.HasKey(LEGACY_ALIAS_PASS_KEY)) EditorPrefs.DeleteKey(LEGACY_ALIAS_PASS_KEY);
    }

    private static void ClearCredentials()
    {
        try
        {
            string filePath = SettingsFilePath;
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[KeystoreAutoFill] Failed to delete credentials file: " + ex.Message);
        }

        EditorPrefs.DeleteKey(GetProjectPrefKey("Password"));
        EditorPrefs.DeleteKey(GetProjectPrefKey("Alias"));
        EditorPrefs.DeleteKey(GetProjectPrefKey("AliasPass"));

        PlayerSettings.Android.keystorePass = "";
        PlayerSettings.Android.keyaliasName = "";
        PlayerSettings.Android.keyaliasPass = "";
    }

    [MenuItem("Tools/Keystore/Configure Credentials")]
    public static void ShowSettingsWindow()
    {
        var window = EditorWindow.GetWindow<KeystoreSettingsWindow>(true, "Keystore Settings");
        window.minSize = new Vector2(380, 240);
        window.Show();
    }

    private class KeystoreSettingsWindow : EditorWindow
    {
        private string password = "";
        private string alias = "";
        private string aliasPassword = "";

        void OnEnable()
        {
            CredentialsData creds = LoadCredentials();
            password = creds.password;
            alias = creds.alias;
            aliasPassword = creds.aliasPassword;
        }

        void OnGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Auto-Fill Keystore Credentials", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox($"Credentials are saved separately for this project only.\nLocation: UserSettings/KeystoreAutoFill.json\nProject: {Application.productName}", MessageType.Info);

            EditorGUILayout.Space();
            password = EditorGUILayout.PasswordField("Keystore Password", password);
            alias = EditorGUILayout.TextField("Key Alias", alias);
            aliasPassword = EditorGUILayout.PasswordField("Alias Password", aliasPassword);

            EditorGUILayout.Space();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Save Credentials", GUILayout.Height(28)))
            {
                CredentialsData creds = new CredentialsData
                {
                    password = password,
                    alias = alias,
                    aliasPassword = aliasPassword
                };

                SaveCredentials(creds);

                // Immediately apply to current settings
                if (!string.IsNullOrEmpty(PlayerSettings.Android.keystoreName))
                {
                    PlayerSettings.Android.keystorePass = password;
                    PlayerSettings.Android.keyaliasName = alias;
                    PlayerSettings.Android.keyaliasPass = aliasPassword;
                }

                Debug.Log($"[KeystoreAutoFill] Keystore credentials saved for project: {Application.productName}");
                this.Close();
            }

            if (GUILayout.Button("Clear", GUILayout.Width(70), GUILayout.Height(28)))
            {
                if (EditorUtility.DisplayDialog("Clear Credentials", 
                    "Are you sure you want to remove the saved keystore credentials for this project?", "Yes", "Cancel"))
                {
                    ClearCredentials();
                    password = "";
                    alias = "";
                    aliasPassword = "";
                    Debug.Log($"[KeystoreAutoFill] Credentials cleared for project: {Application.productName}");
                    this.Close();
                }
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
#endif
