using UnityEngine;

namespace SandstormCleanup
{
    [DisallowMultipleComponent]
    public sealed class CityMusic : MonoBehaviour
    {
        const float Volume = .18f;
        AudioSource source;
        bool musicPreference;
        bool started;
        bool paused;

        void Awake()
        {
            musicPreference = PlayerPrefs.GetInt("Music", 1) == 1;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0;
            source.volume = 0;
            source.clip = Resources.Load<AudioClip>("CityAfterTheStorm");
            if (!source.clip)
            {
                Debug.LogError("Missing city music clip CityAfterTheStorm", this);
                enabled = false;
            }
        }

        public void SetMusicPreference(bool on) => musicPreference=on;

        void Update()
        {
            var sound = SoundController.instance;
            bool musicOn = sound ? sound.isMusicOn : musicPreference;
            bool shouldPause = !musicOn || Time.timeScale == 0 || AudioListener.pause;
            if (shouldPause)
            {
                if (started && !paused) source.Pause();
                paused = true;
                source.volume = 0;
                return;
            }

            if (!started) source.Play();
            else if (paused) source.UnPause();
            started = true;
            paused = false;
            source.volume = Mathf.MoveTowards(source.volume, Volume, Time.unscaledDeltaTime * .12f);
        }

        void OnDisable()
        {
            source.Stop();
            started = false;
            source.volume = 0;
        }
    }
}
