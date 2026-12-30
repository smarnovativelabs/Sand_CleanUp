using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoundController : MonoBehaviour
{
    public static SoundController instance;

    public bool isSoundOn;

    public bool isMusicOn;
    public AudioSource inGameSoundSource;
    public AudioSource bgMusicPlayer;
    [Range(0, 1)] public float menuMusicVolume = .15f;
    public AudioSource interactionSoundPlayer;
    public AudioClip itemPlaceSound;
    public AudioClip farmDoorOpen;
    public AudioClip farmDoorClose;

    private void Awake()
    {
        InstanceCheck();
    }
    void InstanceCheck()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
            isSoundOn = PlayerPrefs.GetInt("Sound", 1) == 1;
            isMusicOn = PlayerPrefs.GetInt("Music", 1) == 1;
            if (bgMusicPlayer)
            {
                bgMusicPlayer.playOnAwake = false; bgMusicPlayer.loop = true;
                bgMusicPlayer.spatialBlend = 0; bgMusicPlayer.ignoreListenerPause = true;
                bgMusicPlayer.volume = 0;
            }
            SceneManager.sceneLoaded += OnMusicSceneLoaded;
            RefreshMenuMusic();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void OnSoundChanged(int _val)
    {
        PlayerPrefs.SetInt("Sound", _val);
        isSoundOn = _val == 1;
    }

    public void OnMusicChanged(int _val)
    {
        PlayerPrefs.SetInt("Music", _val);
        isMusicOn = _val == 1;
        RefreshMenuMusic();
    }
    void OnMusicSceneLoaded(Scene scene, LoadSceneMode mode) => RefreshMenuMusic();
    void RefreshMenuMusic()
    {
        if (!bgMusicPlayer) return;
        bool play = isMusicOn && SceneManager.GetActiveScene().name == "MainMenu";
        if (!play) { bgMusicPlayer.Stop(); bgMusicPlayer.volume = 0; }
        else if (bgMusicPlayer.clip && !bgMusicPlayer.isPlaying) { bgMusicPlayer.volume = 0; bgMusicPlayer.Play(); }
    }
    void Update()
    {
        if (!isSoundOn)
        {
            if (interactionSoundPlayer) interactionSoundPlayer.Stop();
            if (inGameSoundSource) inGameSoundSource.Stop();
        }
        if (bgMusicPlayer && bgMusicPlayer.isPlaying)
            bgMusicPlayer.volume = Mathf.MoveTowards(bgMusicPlayer.volume, menuMusicVolume, Time.unscaledDeltaTime * .35f);
    }
    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnMusicSceneLoaded;
        if (instance == this) instance = null;
    }
    public void OnPlayInteractionSound(AudioClip _clip)
    {
        if (isSoundOn && _clip && interactionSoundPlayer)
            interactionSoundPlayer.PlayOneShot(_clip);
    }
    public void PlayInGameSound(AudioClip _clip)
    {
        if (_clip == null)
        {
            return;
        }
        if (isSoundOn && inGameSoundSource)
            inGameSoundSource.PlayOneShot(_clip);
    }
}
