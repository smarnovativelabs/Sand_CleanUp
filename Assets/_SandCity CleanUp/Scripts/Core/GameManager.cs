using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
public class GameManager : MonoBehaviour
{
    public static GameManager instance;

    
    public bool isDataLoaded = false;

    [Header("Setting Panel")]
    public GameObject SettingPanel;
    public GameObject languageLoadingTxt;
    public GameObject noInternetPanel;
    public GameObject selectLanguagePanel;
    public GameObject languageBtnCntnr;
    public GameObject languageBtnRef;

    public Dropdown availableLanguages;
    public Dropdown avlQualityStngs;

    public Sprite[] soundBtnSprites;
    public Sprite[] musicBtnSprites;
    public Sprite[] initialLnguageBtnImgs;
    public Color[] lngugBtnColors;
    public Image soundBtn;
    public Image musicBtn;
    public Slider sensitivitySlider;
    public Text versionText;

    [Header("Loading Objects")]
    public Sprite[] loadingImages;
    public string[] gameTips;
    public Image loadingPanel;
    public Text loadingIns;

    [Header("Sound")]
    public AudioClip uiButtonSound;

    public int soundCounter = 0;
    public int musicCounter = 0;
    public int selectedDeliveryMode = 0;
    public float inGameAdsTimer = 105f;
    public bool welcomeBackRewardDisplayed;
    /// <summary>
    public int minimumTheftAmount=50;
    public int theftPercent = 5;
    /// </summary>
    private void Awake()
    {
        InstanceCheck();
    
     
    }

    private void Start()
    {
        Debug.Log(Application.persistentDataPath);
        versionText.text = "v " + Application.version.ToString();
        SettingPanel.SetActive(false);
        soundCounter = PlayerPrefs.GetInt("Sound", 1);
        SetAudioSwitch(soundBtn, soundBtnSprites, soundCounter);
        musicCounter = PlayerPrefs.GetInt("Music", 1);
        sensitivitySlider.value = PlayerPrefs.GetFloat("Sensitivity", 8);
        SetAudioSwitch(musicBtn, musicBtnSprites, musicCounter);
        SoundController.instance.OnMusicChanged(musicCounter);
        SoundController.instance.OnSoundChanged(soundCounter);
    }
    public IEnumerator InitializeGameData()
    {
      
            instance.EnableLoadingScreen(true);
            // Startup must keep progressing when a background transition pauses gameplay.
            yield return new WaitForSecondsRealtime(0.1f);

            if (!isDataLoaded)
            {
                EnableLoadingScreen(true, "Loading Files");
                PlayerDataManager.instance.LoadPlayerData();
                isDataLoaded = true;
                yield return null;
                var data = PlayerDataManager.instance.playerData;
                if (data.selectedQualitySettings < 1 || data.selectedQualitySettings > 3)
                {
                    data.selectedQualitySettings = SandstormCleanup.CityQuality.Recommended;
                    PlayerDataManager.instance.SavePlayerData();
                    CallFireBase("AutoQlty_" + PlayerDataManager.instance.playerData.selectedQualitySettings.ToString());
                }
                SetGameQuality(PlayerDataManager.instance.playerData.selectedQualitySettings);
                avlQualityStngs.SetValueWithoutNotify(PlayerDataManager.instance.playerData.selectedQualitySettings - 1);
                LocalizationManager.instance.RegisterUIUpdateCallback(SetLocalizationDropdown);
                LocalizationManager.instance.RegisterFailedCallback(OnLanguageFetchingFailed);
            }
            EnableLoadingScreen(true, "Loading Store Data");

            StoreManager.Instance.InitializeStore();
        yield return new WaitForSecondsRealtime(0.75f);

        var ads = AdsMediation.AdsMediationManager.instance;
        if (ads && !ads.IsAdsInitialized())
        {
            EnableLoadingScreen(true, "Loading Game Ads..");
            ads.InitializeMediationAds(0);
            yield return new WaitForSecondsRealtime(1f);
        }
        if (FirebaseManager.instance && !FirebaseManager.instance.isInitialized)
        {
            EnableLoadingScreen(true, "Connecting With Remote..");
            FirebaseManager.instance.InitializeFirebase();
            yield return new WaitForSecondsRealtime(0.5f);
        }
        if (!LocalizationManager.instance.IsLocalizationDataFethced())
            {
                LocalizationManager.instance.InitializeLocalization();
            }
            else
            {
                yield return null;
                SetLocalizationDropdown();
            }
            yield return null;
            Welcomebackreward.instance.CheckForRewardPanel();
            yield return null;
            MainMenu.instance.InitializeMenu();

        
        
    }
    public void OnChangeQualityFromInitialPanel(int _val)
    {
        UpdateQualitySettings(_val);
        avlQualityStngs.SetValueWithoutNotify(_val);
    }
    public void UpdateQualitySettings(int _val)
    {
        if (_val < 0 || _val > 2) return;
        PlayerDataManager.instance.playerData.selectedQualitySettings = _val + 1;
        SetGameQuality(_val + 1);
        PlayerDataManager.instance.SavePlayerData();
        CallFireBase("PlyrQlty_" + (_val + 1).ToString());
    }
    void SetGameQuality(int _val)
    {
        SandstormCleanup.CityQuality.ApplyRendering(_val);
        if (GameController.instance != null)
        {
            GameController.instance.UpdateGameQualitySettings(_val);
        }
    }
    void InstanceCheck()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
            loadingPanel.gameObject.SetActive(false);
        }
        else
        {
            AdsMediation.AdsMediationManager.instance.ShowInterstitial();
            Destroy(gameObject);
        }
    }

    #region Localization Implementation

    void SetLocalizationDropdown()
    {
        languageLoadingTxt.SetActive(false);
        availableLanguages.gameObject.SetActive(true);
        List<string> _languages = LocalizationManager.instance.GetLanguagesList();
        availableLanguages.options.Clear();
        availableLanguages.AddOptions(_languages);
        int _selectedLangug = PlayerDataManager.instance.playerData.selectedLanguage;
        _selectedLangug = _selectedLangug >= _languages.Count ? 0 : _selectedLangug;
        availableLanguages.value = _selectedLangug;
        availableLanguages.captionText.GetComponent<ArabicFix>().FixText(availableLanguages.options[_selectedLangug].text);
        PlayerDataManager.instance.playerData.selectedLanguage = _selectedLangug;

        SetLocalization(true);
        if (!PlayerDataManager.instance.playerData.initialLocalizationSet)
        {
            PlayerDataManager.instance.playerData.initialLocalizationSet = true;
            SetInitialLanguageSelectPanel(_languages);
        }
    }
    public void OnLanguageFetchingFailed()
    {
        noInternetPanel.SetActive(true);
    }
    public void OnContinueFailedFetching()
    {
        noInternetPanel.SetActive(false);
        CallFireBase("Lclztn_FlPnl");
    }
    public void OnContinueInitialLanguagePanel()
    {
        selectLanguagePanel.SetActive(false);
        SetLocalization(false);

        availableLanguages.value = PlayerDataManager.instance.playerData.selectedLanguage;
        Invoke("OnChangeLocalizationLanguage", 0.5f);
    }
    public void OnChangeLanguage(int _val)
    {
        if (_val == PlayerDataManager.instance.playerData.selectedLanguage)
            return;
        PlayerDataManager.instance.playerData.selectedLanguage = _val;
        SetLocalization(false);
        availableLanguages.captionText.GetComponent<ArabicFix>().FixText(availableLanguages.options[_val].text);
    }
    void SetLocalization(bool _sceneUpdated)
    {
        LocalizationManager.instance.OnUpdateLocalization(PlayerDataManager.instance.playerData.selectedLanguage, _sceneUpdated);
    }

    void SetInitialLanguageSelectPanel(List<string> _languages)
    {
        selectLanguagePanel.SetActive(true);
        for (int i = 0; i < _languages.Count; i++)
        {
            int _temp = i;
            
            GameObject _btn = Instantiate(languageBtnRef);
            _btn.transform.parent = languageBtnCntnr.transform;
            _btn.transform.GetChild(0).gameObject.GetComponent<LocalizeText>().UpdateText(_languages[i]);
            _btn.transform.localScale = new Vector3(1, 1, 1);
            _btn.GetComponent<Button>().onClick.AddListener(() =>
            {
                for (int i = 0; i < languageBtnCntnr.transform.childCount; i++)
                {
                    languageBtnCntnr.transform.GetChild(i).transform.GetChild(0).GetComponent<Text>().color = lngugBtnColors[0];
                    languageBtnCntnr.transform.GetChild(i).GetComponent<Image>().sprite = initialLnguageBtnImgs[0];
                }
                CanEmAll.FactoryUIAudio.Click();
                PlayerDataManager.instance.playerData.selectedLanguage = _temp;
                languageBtnCntnr.transform.GetChild(_temp).transform.GetChild(0).GetComponent<Text>().color = lngugBtnColors[1];
                languageBtnCntnr.transform.GetChild(_temp).GetComponent<Image>().sprite = initialLnguageBtnImgs[1];
                //continue btn interactable
                selectLanguagePanel.transform.GetChild(0).transform.GetChild(3).GetComponent<Button>().interactable = true;
            });
            if (_temp == 0)
            {
                languageBtnCntnr.transform.GetChild(_temp).transform.GetChild(0).GetComponent<Text>().color = lngugBtnColors[1];
                languageBtnCntnr.transform.GetChild(_temp).GetComponent<Image>().sprite = initialLnguageBtnImgs[1];
                selectLanguagePanel.transform.GetChild(0).transform.GetChild(3).GetComponent<Button>().interactable = true;
            }
        }

        int _totalRows = Mathf.CeilToInt(((float)_languages.Count) / 3);
        int _containerSize = (int)(languageBtnCntnr.GetComponent<GridLayoutGroup>().cellSize.y + languageBtnCntnr.GetComponent<GridLayoutGroup>().spacing.y);
        _containerSize = _containerSize * _totalRows;
        _containerSize += (languageBtnCntnr.GetComponent<GridLayoutGroup>().padding.top);
        languageBtnCntnr.GetComponent<RectTransform>().sizeDelta = new Vector2(languageBtnCntnr.GetComponent<RectTransform>().sizeDelta.x, _containerSize);
    }

    public void OnChangeLocalizationLanguage()
    {
        if (LocalizationManager.instance.IsLocalizationDataFethced())
        {
            availableLanguages.captionText.GetComponent<ArabicFix>().FixText(availableLanguages.options[PlayerDataManager.instance.playerData.selectedLanguage].text);
        }        
    }

    #endregion
    #region Settings Panel Implemenatation
    /// <summary>
    /// Setting Panel is here because this panel is used in both scenes
    /// </summary>
    public void OnPressSettings()
    {
        versionText.text = "v " + Application.version.ToString();
        SettingPanel.gameObject.SetActive(true);
        CanEmAll.FactoryUIAudio.Click();

        CallFireBase("OnSettingPrs", "Setting", 1);
        if (AdsMediation.AdsMediationManager.instance.CanShowInterstitial())
        {
            if (GameController.instance != null)
            {
                GameController.instance.ResetAdsTimer();
            }
            AdsMediation.AdsMediationManager.instance.ShowInterstitial();
        }
       
        Invoke("OnChangeLocalizationLanguage", 0.1f);

    }
    public void OnPrivacyPress()
    {
        Application.OpenURL("http://perigames.com/privacy");
        CanEmAll.FactoryUIAudio.Click();
    }

    //Button Refrence
    public void OnCloseSetting()
    {
        SettingPanel.gameObject.SetActive(false);
        CanEmAll.FactoryUIAudio.Click();
        if (AdsMediation.AdsMediationManager.instance.CanShowInterstitial())
        {
            if (GameController.instance != null)
            {
                GameController.instance.ResetAdsTimer();
            }
        }
        AdsMediation.AdsMediationManager.instance.ShowInterstitial();

    }
    public void OnUpdateSlider()
    {
        PlayerPrefs.SetFloat("Sensitivity", sensitivitySlider.value);
        if (GameController.instance != null)
        {
            GameController.instance.UpdatePlayerSensitivity(sensitivitySlider.value);
        }
    }
    //Button Refrence
    private static void SetAudioSwitch(Image track, Sprite[] states, int value)
    {
        track.sprite = states[value];
        if (track.transform.Find("Knob") is RectTransform knob)
        {
            var pos = knob.anchoredPosition;
            pos.x = Mathf.Abs(pos.x) * (value == 1 ? 1 : -1);
            knob.anchoredPosition = pos;
        }
    }

    public void OnChangeSound()
    {
        soundCounter++;
        soundCounter = soundCounter % 2;
        SetAudioSwitch(soundBtn, soundBtnSprites, soundCounter);
        SoundController.instance.OnSoundChanged(soundCounter);
        CanEmAll.FactoryUIAudio.Switch(soundCounter == 1);
        if(GamePlaySound.instance!=null)
            GamePlaySound.instance.OnChangeMusicGamePlay();
    }

    //Button Refrence
    public void OnChangeMusic()
    {
        musicCounter++;
        musicCounter = musicCounter % 2;
        SetAudioSwitch(musicBtn, musicBtnSprites, musicCounter);
        SoundController.instance.OnMusicChanged(musicCounter);
        CanEmAll.FactoryUIAudio.Switch(musicCounter == 1);
        if (GamePlaySound.instance != null)
            GamePlaySound.instance.OnChangeMusicGamePlay();
    }
    public void OnRestorePressed()
    {
        if (StoreManager.Instance != null)
        {
            StoreManager.Instance.OnRequestRestore();
        }
    }
    #endregion

    public void EnableLoadingScreen(bool _enable,string _msg="")
    {
        loadingPanel.sprite = loadingImages[Random.Range(0, loadingImages.Length)];
        //loadingIns.gameObject.GetComponent<Text>().text = (_msg);
        loadingIns.gameObject.GetComponent<LocalizeText>().UpdateText(_msg);
        loadingPanel.gameObject.SetActive(_enable);
    }
    public void CallFireBase(string eventName, string paramName = "", int val = 1)
    {
        if (FirebaseManager.instance != null)
            FirebaseManager.instance.CallFirebasEvent(eventName);
    }
    public void UpdateInGameAdsTimer(long _val)
    {
        inGameAdsTimer = (float)_val;
    }
    public void UpdateDeliveryModeVal(long _val)
    {
      //  selectedDeliveryMode = (int)_val;
    }
    public void OnDiscordLinkPressed()
    {
        Application.OpenURL("https://discord.gg/z6VPXVrph3");
    }

}
[System.Serializable]
public enum PluginInitializationStatus
{
    Loading,
    Loaded,
    Failed
}
