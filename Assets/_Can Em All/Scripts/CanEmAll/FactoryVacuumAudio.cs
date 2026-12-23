using UnityEngine;

namespace CanEmAll
{
    // Separate motor and transient channels keep captures from interrupting suction.
    public sealed class FactoryVacuumAudio
    {
        readonly AudioSource motor, events;
        readonly AudioClip capture, eject;
        float power;
        public static bool SoundEnabled => SoundController.instance
            ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;

        public FactoryVacuumAudio(Transform parent, AudioClip loop, AudioClip capture, AudioClip eject)
        {
            this.capture = capture; this.eject = eject;
            motor = Source(parent, "Vacuum motor audio");
            events = Source(parent, "Vacuum action audio");
            motor.clip = loop; motor.loop = true; motor.volume = 0;
        }
        static AudioSource Source(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0; source.dopplerLevel = 0;
            source.ignoreListenerPause = false;
            return source;
        }
        public void Present(bool ready, bool sucking, float pitchScale = 1f)
        {
            if (!ready || !SoundEnabled || AudioListener.pause || Time.timeScale <= 0) { Stop(); return; }
            power = Mathf.MoveTowards(power, sucking ? 1 : 0, Time.deltaTime / (sucking ? .1f : .12f));
            motor.volume = power * .48f;
            motor.pitch = Mathf.Lerp(.72f, 1, power) * pitchScale;
            if (power > 0 && motor.clip && !motor.isPlaying) motor.Play();
            if (power == 0 && motor.isPlaying) motor.Stop();
        }
        public void Capture() => Play(capture, .65f);
        public void Eject() => Play(eject, .8f);
        void Play(AudioClip clip, float volume)
        {
            if (clip && SoundEnabled && !AudioListener.pause && Time.timeScale > 0)
                events.PlayOneShot(clip, volume);
        }
        public void Stop()
        {
            power = 0; motor.volume = 0; motor.Stop(); events.Stop();
        }
    }
}
