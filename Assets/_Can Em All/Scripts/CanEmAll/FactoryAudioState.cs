using UnityEngine;
namespace CanEmAll
{
    public static class FactoryAudioState
    {
        public static bool SoundOn => SoundController.instance ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;
        public static bool GameplayOn => SoundOn && Time.timeScale > 0 && !AudioListener.pause;
    }
}
