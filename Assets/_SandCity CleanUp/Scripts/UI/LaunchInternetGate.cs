using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public sealed class LaunchInternetGate : MonoBehaviour
{
    public static bool HasConnection { get; private set; }
    public static LaunchInternetGate Instance { get; private set; }
    public static bool IsBlocking => Instance && Instance.blocking;
    public string[] checkUrls = { "https://www.google.com/generate_204", "https://cp.cloudflare.com/generate_204" };
    GameObject panel;
    UnityEngine.UI.Button retryButton;
    UnityEngine.UI.Button.ButtonClickedEvent originalRetry;
    bool retryRequested;
    bool blocking;
    float savedTimeScale;
    bool savedInputBlocked;
    CanEmAll.FactorySession blockedSession;
    CursorLockMode savedCursorLock;
    bool savedCursorVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetConnection() { HasConnection = false; Instance = null; }

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void Configure(GameObject existingPanel)
    {
        panel = existingPanel;
        if (!panel) return;
        retryButton = panel.GetComponentInChildren<UnityEngine.UI.Button>(true);
        if (retryButton)
        {
            originalRetry = retryButton.onClick;
            // The original button dismisses a localization error; launch must recheck instead.
            retryButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            retryButton.onClick.AddListener(Retry);
        }
        panel.transform.SetAsLastSibling();
        var canvas = panel.GetComponent<Canvas>();
        if (!canvas) canvas = panel.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 32760;
        if (!panel.GetComponent<UnityEngine.UI.GraphicRaycaster>())
            panel.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        panel.SetActive(false);
    }

    public IEnumerator WaitForConnection()
    {
        HasConnection = false;
        GameManager.instance.EnableLoadingScreen(true, "Checking internet connection...");
        while (!HasConnection)
        {
            if (retryButton) retryButton.interactable = false;
            retryRequested = false;
            if (Application.internetReachability != NetworkReachability.NotReachable)
            {
                foreach (string url in checkUrls)
                {
                    using (var request = UnityWebRequest.Get(url))
                    {
                        request.timeout = 5;
                        request.redirectLimit = 0;
                        yield return request.SendWebRequest();
                        if (request.result == UnityWebRequest.Result.Success && request.responseCode == 204)
                        {
                            HasConnection = true;
                            break;
                        }
                    }
                }
            }
            if (HasConnection) break;
            if (panel)
            {
                GameManager.instance.EnableLoadingScreen(false);
                panel.SetActive(true);
            }
            else
                GameManager.instance.EnableLoadingScreen(true, "No internet. Turn on Wi-Fi or mobile data to continue. Retrying...");
            if (retryButton) retryButton.interactable = true;
            float retryAt = Time.realtimeSinceStartup + 5f;
            while (!retryRequested && Time.realtimeSinceStartup < retryAt)
                yield return null;
        }
        if (panel) panel.SetActive(false);
        StartCoroutine(MonitorConnection());
    }

    IEnumerator MonitorConnection()
    {
        while (true)
        {
            float nextCheck = Time.realtimeSinceStartup + 5f;
            while (!retryRequested && Time.realtimeSinceStartup < nextCheck &&
                   (blocking || Application.internetReachability != NetworkReachability.NotReachable))
                yield return null;
            retryRequested = false;
            if (retryButton) retryButton.interactable = false;
            bool connected = false;
            if (Application.internetReachability != NetworkReachability.NotReachable)
                foreach (string url in checkUrls)
                {
                    using (var request = UnityWebRequest.Get(url))
                    {
                        request.timeout = 5;
                        request.redirectLimit = 0;
                        yield return request.SendWebRequest();
                        if (request.result == UnityWebRequest.Result.Success && request.responseCode == 204)
                        { connected = true; break; }
                    }
                }
            HasConnection = connected;
            if (connected) ReleaseBlock();
            else ShowBlock();
            if (retryButton) retryButton.interactable = !connected;
        }
    }

    void ShowBlock()
    {
        if (!blocking)
        {
            blocking = true;
            savedTimeScale = Time.timeScale;
            savedCursorLock = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            blockedSession = FindFirstObjectByType<CanEmAll.FactorySession>();
            if (blockedSession)
            {
                savedInputBlocked = blockedSession.player.input.Blocked;
                blockedSession.player.input.Blocked = true;
                blockedSession.player.input.ResetTouch();
            }
        }
        if (panel) panel.SetActive(true);
        else if (GameManager.instance)
            GameManager.instance.EnableLoadingScreen(true, "No internet. Turn on Wi-Fi or mobile data to continue. Retrying...");
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void LateUpdate() { if (blocking) ShowBlock(); }

    void ReleaseBlock()
    {
        if (!blocking) return;
        blocking = false;
        if (panel) panel.SetActive(false);
        else if (GameManager.instance) GameManager.instance.EnableLoadingScreen(false);
        Time.timeScale = savedTimeScale;
        Cursor.lockState = savedCursorLock;
        Cursor.visible = savedCursorVisible;
        if (blockedSession)
        {
            blockedSession.player.input.Blocked = savedInputBlocked || blockedSession.InputLocked;
            blockedSession.player.input.ResetTouch();
        }
    }

    public void Retry() => retryRequested = true;
    void OnApplicationFocus(bool focused) { if (focused) Retry(); }
    void RestoreRetry()
    {
        if (!retryButton || originalRetry == null) return;
        retryButton.onClick = originalRetry;
        retryButton.interactable = true;
        originalRetry = null;
    }
    void OnDestroy()
    {
        if (Instance != this) return;
        ReleaseBlock(); RestoreRetry();
        if (panel) panel.SetActive(false);
        Instance = null;
    }
}
