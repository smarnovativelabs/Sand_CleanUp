using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using CandyCoded.HapticFeedback;

public class MainMenu : MonoBehaviour
{
    public Text CashText;
    public Text rvRewardText;
    public Text qltyInsText;
    public GameObject qualityPanel;
    public Toggle[] qltyToggles;
    [Header("Sound")]
    public AudioClip uiButtonSound;
    public GameObject rvResponseContianer;
    [Header("UI Animations")]
    public GameObject areaLeft;
    public GameObject playButton;
    public GameObject rvButton;
    public GameObject cashContainer;
    [Header("Levels")]
    [Tooltip("One LevelData per level, the scene of the one matching the saved current level is loaded by Play (build index 1 when empty)")]
    public List<LevelData> levels = new List<LevelData>();
    public static MainMenu instance;
    public GameObject launchInternetPanel;
    private void Awake()
    {
        instance = this;

    }
    void OnEnable() => StoreManager.PurchaseSucceeded += OnStorePurchase;
    void OnDisable() => StoreManager.PurchaseSucceeded -= OnStorePurchase;
    void OnStorePurchase(InAppProduct product)
    {
        if (PlayerDataManager.instance) RefreshCashText();
    }

    private IEnumerator Start()
    {
        if (!LaunchInternetGate.HasConnection)
        {
            if (!launchInternetPanel)
            {
                // Include inactive children: the offline panel normally starts hidden.
                var manager = GameManager.instance;
                if (manager)
                    foreach (var child in manager.GetComponentsInChildren<Transform>(true))
                        if (child.name == "No Internet Connection")
                        {
                            launchInternetPanel = child.gameObject;
                            break;
                        }
            }
            if (LaunchInternetGate.Instance)
                yield return new WaitUntil(() => LaunchInternetGate.HasConnection);
            else
            {
                var gate = new GameObject("Launch Internet Check", typeof(RectTransform)).AddComponent<LaunchInternetGate>();
                gate.Configure(launchInternetPanel);
                yield return gate.WaitForConnection();
            }
        }
        yield return GameManager.instance.InitializeGameData();
    }

    public void RefreshCashText()
    {
        if (CashText)
            CashText.text = PlayerDataManager.instance.playerData.playerCash.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }

    public void InitializeMenu()
    {
        RefreshCashText();
        rvResponseContianer.SetActive(false);
     //   rvRewardText.text = "+"+StoreManager.Instance.GetCashRVAmount().ToString();
        GameManager.instance.EnableLoadingScreen(false);
        qualityPanel.SetActive(false);
        if (!PlayerDataManager.instance.playerData.qualityPnlDisplayed)
        {
            DisplayInitialQualityPanel();
        }
        Invoke("AnimateUI", 0.3f);
        Invoke("AnimRVBtn", 0.6f);
        Invoke("CashCntrRV", 0.9f);
    }
    void CashCntrRV()
    {
        cashContainer.GetComponent<Animator>().enabled = true;
        if (areaLeft && areaLeft.TryGetComponent<Animator>(out var leftAnimator))
            leftAnimator.enabled = true;
    }
    void AnimRVBtn()
    {
        rvButton.GetComponent<Animator>().enabled = true;
    }
    void AnimateUI()
    {
        playButton.GetComponent<Animator>().enabled = true;
       
    }
    public void DisplayInitialQualityPanel()
    {
        int recommendation = SandstormCleanup.CityQuality.Recommended;
        int selected = SandstormCleanup.CityQuality.Level - 1;
        string tier = SandstormCleanup.CityQuality.Pick(recommendation, "Low", "Medium", "High");
        if (qltyInsText)
        {
            string hint = $"Recommended for your device: {tier}";
            if (qltyInsText.TryGetComponent<LocalizeText>(out var label) && LocalizationManager.instance)
                label.UpdateText(hint);
            else
                qltyInsText.text = hint;
        }
        qualityPanel.SetActive(true);
        // Select first so a ToggleGroup that requires a selection can release the old one.
        qltyToggles[selected].isOn = true;
        for (int i = 0; i < qltyToggles.Length; i++)
        {
            qltyToggles[i].isOn = i == selected;
        }
    }
    public void OnCloseQltyPnael()
    {
        qualityPanel.SetActive(false);
        var manager = PlayerDataManager.instance;
        manager.playerData.qualityPnlDisplayed = true;
        int _qltyIndex = SandstormCleanup.CityQuality.Level - 1;
        for (int i = 0; i < qltyToggles.Length; i++)
        {
           if(qltyToggles[i].isOn)
            {
                _qltyIndex = i;
                break;
            }
        }
        if ((_qltyIndex+1) == manager.playerData.selectedQualitySettings)
        {
            manager.SavePlayerData();
            return;
        }
        GameManager.instance.OnChangeQualityFromInitialPanel(_qltyIndex);
    }
    public void OnDiscordLinkPressed()
    {
        GameManager.instance.OnDiscordLinkPressed();
    }
    private bool isStartingGame; // by ss
    [Header("Gameplay Destination")]
    public string gameplayScene = "Sand_Miner";
    [Header("Level Select")]
    [Tooltip("The level selection panel of this scene, opened by Play. Without it Play loads the current level directly.")]
    public LevelSelectScreen levelScreen;

    /// <summary>Play enters the configured gameplay scene after the existing launch/ad flow.</summary>
    public void OnPressPlay()
    {
        if (isStartingGame || !LaunchInternetGate.HasConnection)
            return;

        isStartingGame = true;
        CanEmAll.FactoryUIAudio.Click();
        // GameManager.instance.EnableLoadingScreen(true,"Please Wait...");
        // SceneManager.LoadScene(1);
         GameManager.instance.CallFireBase("OnPlay", "Play", 1);
        //AdsMediation.AdsMediationManager.instance.ShowInterstitial();
        var adsManager = AdsMediation.AdsMediationManager.instance;
        if (adsManager != null && adsManager.CanShowInterstitial())
        {
            adsManager.InterstitialClosed = LoadGameScene;
            adsManager.ShowInterstitial();
        }
        else
        {
            LoadGameScene();
        }
    }

    private void LoadGameScene()
    {
        GameManager.instance?.EnableLoadingScreen(true, "Please Wait...");
        SceneManager.LoadScene(gameplayScene);
    }

    /// <summary>The scene of the player's current level (GameData.currentLevel, the first level when none matches), empty when no level has a scene.</summary>
    string GetCurrentLevelScene()
    {
        if (levels == null || levels.Count == 0)
            return "";
        var _saved = SerializationManager.LoadFile("_gameData") as GameData;
        int _current = _saved != null ? _saved.currentLevel : 1;
        LevelData _chosen = null;
        for (int i = 0; i < levels.Count; i++)
        {
            if (levels[i] != null && levels[i].level == _current)
            {
                _chosen = levels[i];
                break;
            }
        }
        if (_chosen == null)
        {
            _chosen = levels.Find(_level => _level != null);
        }
        return _chosen != null ? _chosen.SceneName : "";
    }
    /// <summary>Quit button: closes the game (stops play mode in the editor).</summary>
    public void OnPressQuit()
    {
        if (uiButtonSound != null && SoundController.instance != null)
            CanEmAll.FactoryUIAudio.Click();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    public void OnPressSettingBtn()
    {
        GameManager.instance.OnPressSettings();
    }
    public void OnPressRV()
    {
        CanEmAll.FactoryUIAudio.Click();
        AdsMediation.AdsMediationManager.instance.ShowRewardedVideo(OnAdSuccess, OnAdFailed);
        GameManager.instance.CallFireBase("MainScrn_RV", "MainScrn_Rv", 1);
    }
    void OnAdSuccess(string _msg)
    {
        PlayerDataManager.instance.UpdateCash(StoreManager.Instance.GetCashRVAmount());
        RefreshCashText();
        if (rvResponseContianer != null && rvResponseContianer.transform.childCount > 0)
        {
            rvResponseContianer.SetActive(true);

            Text text = rvResponseContianer.transform.GetChild(0).GetComponent<Text>();
            if (text != null)
            {
                rvResponseContianer.transform.GetChild(0).GetComponent<LocalizeText>().UpdateText(_msg);
                text.text = "Reward Granted";
            }
        }
       // rvResponseContianer.SetActive(true);
       // rvResponseContianer.transform.GetChild(0).GetComponent<LocalizeText>().UpdateText(_msg);
        //rvResponseContianer.transform.GetChild(0).GetComponent<Text>().text = "Reward Granted";
        Invoke("DisableRvResponseText", 2f);
        GameManager.instance.CallFireBase("successRVAd_main", "successRVAd", 1);
    }
    void OnAdFailed(string _msg)
    {
        if (rvResponseContianer != null && rvResponseContianer.transform.childCount > 0)
        {
            rvResponseContianer.SetActive(true);

            Text text = rvResponseContianer.transform.GetChild(0).GetComponent<Text>();
            if (text != null)
            {
                rvResponseContianer.transform.GetChild(0).GetComponent<LocalizeText>().UpdateText(_msg);
                text.text = _msg;
            }
        }
       // rvResponseContianer.SetActive(true);
       // rvResponseContianer.transform.GetChild(0).GetComponent<LocalizeText>().UpdateText(_msg);
       // rvResponseContianer.transform.GetChild(0).GetComponent<Text>().text = _msg;
        Invoke(nameof(DisableRvResponseText), 2f);
        GameManager.instance.CallFireBase("failRVAd_main", "failRVAd", 1);
    }
    public void DisplayResponseText(string _msg)
    {
        if (rvResponseContianer != null && rvResponseContianer.transform.childCount > 0)
        {
            rvResponseContianer.SetActive(true);

            Text text = rvResponseContianer.transform.GetChild(0).GetComponent<Text>();
            if (text != null)
            {
                rvResponseContianer.transform.GetChild(0).GetComponent<LocalizeText>().UpdateText(_msg);
                text.text = _msg;
            }
        }
       // rvResponseContianer.SetActive(true);
       // rvResponseContianer.transform.GetChild(0).GetComponent<LocalizeText>().UpdateText(_msg);
       // rvResponseContianer.transform.GetChild(0).GetComponent<Text>().text = _msg;
        Invoke("DisableRvResponseText", 2f);

    }
    void DisableRvResponseText()
    {
        if(this == null|| rvResponseContianer == null)
        {
            return;
        }
        if(instance!=null&&rvResponseContianer!=null)
        {
            rvResponseContianer.SetActive(false);
        }
    }

    public void LightVibration()
    {
        Debug.Log("Light Vibration");
        HapticFeedback.LightFeedback();
    }

    public void MediumVibration()
    {
        Debug.Log("Medium Vibration");
        HapticFeedback.MediumFeedback();
    }

    public void HardVibration()
    {
        Debug.Log("Hard Vibration");
        HapticFeedback.HeavyFeedback();
    }
    public void CrimeGameLink()
    {
        GameManager.instance.CallFireBase("CrimeAdClicked");
#if UNITY_EDITOR
        Application.OpenURL("https://play.google.com/store/apps/details?id=com.peri.games.crime.scene.evidence.cleaner");
#elif UNITY_ANDROID
        Application.OpenURL("https://play.google.com/store/apps/details?id=com.peri.games.crime.scene.evidence.cleaner");
#elif UNITY_IPHONE
        Application.OpenURL("https://apps.apple.com/us/app/crime-scene-cleaner-for-mafia/id6504433331");
#endif
    }
}
