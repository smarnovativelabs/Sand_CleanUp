using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerDataManager : MonoBehaviour
{
    public static PlayerDataManager instance;

    public PlayerData playerData;
    bool isDataInitialized=false;
    public static PlayerDataManager EnsureLoaded()
    {
        if (!instance) new GameObject("Player Data Manager").AddComponent<PlayerDataManager>();
        instance.LoadPlayerData();
        return instance;
    }

    [System.Serializable] class LegacyFactoryWallet { public int money; }
    // The marker lives alongside the balance in Player.meta, so they are saved together.
    public static bool MigrateFactoryWallet(PlayerData data, string factoryJson)
    {
        if (data.sharedWalletVersion >= 1) return false;
        int balance = 0;
        if (!string.IsNullOrEmpty(factoryJson))
        {
            var legacy = JsonUtility.FromJson<LegacyFactoryWallet>(factoryJson);
            if (legacy == null) throw new System.InvalidOperationException("Invalid factory wallet save");
            balance = Mathf.Max(0, legacy.money);
        }
        data.playerCash = balance;
        data.sharedWalletVersion = 1;
        return true;
    }
    private void Awake()
    {
        if(instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    #region Currancy
    public void UpdateCash(int _val)
    {
        LoadPlayerData();
        ApplyCash(_val);
        SavePlayerData();
    }
    void ApplyCash(int _val)
    {
        playerData.playerCash = (int)System.Math.Clamp((long)playerData.playerCash + _val, 0L, int.MaxValue);
        if (_val < 0)
        {
            UpdatePlayerSpending(Mathf.Abs(_val));
        }
    }

    // Sand deliveries arrive in small ticks. Persist with the city checkpoint, not per tick.
    public void ApplySandCash(float delta)
    {
        if (!float.IsFinite(delta)) return;
        double total = playerData.sandCashRemainder + delta;
        double whole = System.Math.Floor(total);
        playerData.sandCashRemainder = total - whole;
        if (whole != 0) ApplyCash((int)System.Math.Clamp(whole, -int.MaxValue, int.MaxValue));
    }

    public void ImportSandCash(float legacyCoins)
    {
        if (playerData.sandCashImported) return;
        if (legacyCoins > 0) ApplySandCash(legacyCoins);
        playerData.sandCashImported = true;
        SavePlayerData();
    }
    public void UpdatePlayerSpending(int _val)
    {
        if (playerData.playerTotalSpending > -1)
        {
            playerData.playerTotalSpending += _val;

            if (playerData.playerTotalSpending >= 500)
            {
              playerData.playerTotalSpending = -1;
             // StartCoroutine(MonetizationManager.instance.StartDroneDelivery());
            }
        }
    }
    public void UpdateBlitz(int _val)
    {
        playerData.playerBlitz += _val;
    }
    public void UpdateXP(int _val)
    {
        playerData.playerXP += _val;

    }

    public void UpdatePlayerCountry(int _index)
    {
        playerData.countryIndex = _index;
    }
    public void UpdateHealth(int _val)
    {
        print("Healthhhh   "+_val);
        int health = playerData.playerHealth;
        if(playerData.playerHealth <= 0&&_val<0)
        {
            playerData.playerHealth = 0;
            return;
        }
        if(playerData.playerHealth > 100)
        {
            playerData.playerHealth = 100;
            return;
        }
        if(health + _val>=100)
        {
            print("This iiiiiii");
            playerData.playerHealth = 100;
            return ;
        }
        playerData.playerHealth += _val;
    }
    public void UpdateLevel(int _val)
    {
        playerData.playerLevel += _val;
    }
    #endregion
    public void LoadPlayerData()
    {
        if (isDataInitialized) return;
        playerData = (PlayerData)SerializationManager.LoadFile("Player");

        if (playerData == null)
        {
            playerData = (PlayerData)SerializationManager.Load("Player");
            if (playerData == null)
            {
                playerData = new PlayerData();
            }
        }

        // For existing users without health data
        if (!PlayerPrefs.HasKey("HealthSystemInitialized"))
        {
            if (playerData.playerHealth <= 0 || playerData.maxHealth <= 0)
            {
                playerData.playerHealth = 100;
                playerData.maxHealth = 100;
            }

            PlayerPrefs.SetInt("HealthSystemInitialized", 1);
            PlayerPrefs.Save();
        }


        if (!PlayerPrefs.HasKey("PlayerCountry"))
        {
            playerData.countryIndex = -1;
        }
        // for existing user defaults
        if (playerData.playerLevel <= 0) playerData.playerLevel = 1;
        if (playerData.playerBlitz < 0) playerData.playerBlitz = 100;
        if (playerData.playerXP <= 0) playerData.playerXP = 0;

        bool migrated = MigrateFactoryWallet(playerData, PlayerPrefs.GetString("CanEmAll.Factory.v1", ""));
        // Save before considering initialization complete; failed writes can be retried.
        if (migrated) SerializationManager.Save(playerData, "Player");
        isDataInitialized = true;
    }

    public void SavePlayerData()
    {
        if (isDataInitialized)
        {
            SerializationManager.Save(playerData, "Player");
           // CanteenCounterUI.instance.SaveCart();
        }
    }
    private void OnApplicationPause(bool pause)
    {
        if (pause)
        {
            if (GameController.instance == null)
            {
                SavePlayerData();
            }
        }
    }

    private void OnApplicationQuit()
    {
        if (GameController.instance == null)
        {
            SavePlayerData();
        }
    }
}

[System.Serializable]
public class PlayerData
{
    public string playerName = "Enter Name";
    public int playerCash;
    [System.Runtime.Serialization.OptionalField]
    public int sharedWalletVersion;
    [System.Runtime.Serialization.OptionalField]
    public bool sandCashImported;
    [System.Runtime.Serialization.OptionalField]
    public double sandCashRemainder;
    [System.Runtime.Serialization.OptionalField] public string[] restorationReceipts;
    [System.Runtime.Serialization.OptionalField] public double sandDirectKg;
    [System.Runtime.Serialization.OptionalField] public double sandTruckKg;
    [System.Runtime.Serialization.OptionalField] public string sandArmory;
    public int playerBlitz;
    public int playerXP;
    public int playerHealth;
    public int maxHealth;
    public int playerLevel;
    public int playerOrderRecieveCount;
    public int playerRewardGivenState;  //Used Only To Identify Users before new env
    public int selectedQualitySettings;
    public int selectedLanguage;
    public int playerTotalSpending;
    public bool qualityPnlDisplayed;
    public bool initialLocalizationSet;
    public Vector3 playerPosition;
    public Quaternion playerRotation;
    public string utcforwelcomebackreward;
    public int countryIndex;

    public PlayerData()
    {
  ///revised cash according to the document
        playerCash = 0;
        playerBlitz = 100;
        playerXP = 0;
        playerHealth = 100;
        maxHealth = 100;
        playerLevel = 1;
        selectedLanguage = 0;
        playerRewardGivenState = 1;
        playerOrderRecieveCount = 0;
        selectedQualitySettings = 0;
        qualityPnlDisplayed = false;
        initialLocalizationSet = true;
        playerPosition = new Vector3(0, 0, 0);
        playerRotation = Quaternion.identity;
        countryIndex = -1;
    }
}
