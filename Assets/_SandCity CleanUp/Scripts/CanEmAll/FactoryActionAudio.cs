using UnityEngine;

namespace CanEmAll
{
    /// <summary>Short creature-style feedback, triggered only after successful gameplay actions.</summary>
    public sealed class FactoryActionAudio : MonoBehaviour
    {
        AudioSource handling, sale, impact, equipment;
        AudioClip swingClip, equipClip;
        int equipFrame = -1;
        public int SwingCount { get; private set; }
        public int EquipmentCount { get; private set; }
        AudioClip pickClip, dropClip, throwClip, saleClip, punchClip;
        float nextSale;
        public int PickCount { get; private set; }
        public int DropCount { get; private set; }
        public int ThrowCount { get; private set; }
        public int SaleCount { get; private set; }
        public int PunchCount { get; private set; }
        bool SoundEnabled => SoundController.instance ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;
        bool CanPlay => isActiveAndEnabled && SoundEnabled && Time.timeScale > 0 && !AudioListener.pause;

        void Awake()
        {
            handling = Source("Item handling audio", false);
            sale = Source("Can sale audio", false);
            impact = Source("Punch hit audio", true);
            equipment = Source("Equipment audio", false);
            swingClip = Load("Melee Swing"); equipClip = Load("Equipment Switch");
            pickClip = Load("Item Pick"); dropClip = Load("Item Drop");
            throwClip = Load("Item Throw"); saleClip = Load("Can Sell"); punchClip = Load("Punch Hit");
        }
        static AudioClip Load(string name) => Resources.Load<AudioClip>("FactoryAudio/" + name);
        AudioSource Source(string label, bool spatial)
        {
            var child = new GameObject(label); child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>(); source.playOnAwake = false;
            source.spatialBlend = spatial ? 1 : 0; source.dopplerLevel = 0;
            source.minDistance = 3; source.maxDistance = 18;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }
        bool Play(AudioSource source, AudioClip clip, float volume)
        {
            if (!CanPlay || !clip) return false;
            source.clip = clip; source.volume = volume; source.pitch = Random.Range(.96f, 1.04f);
            source.Play(); return true;
        }
        public void Picked() { if (Play(handling, pickClip, .32f)) PickCount++; }
        public void Swing(bool bat) { if (Play(equipment, swingClip, bat ? .26f : .12f)) SwingCount++; }
        public void EquipmentChanged()
        {
            if (equipFrame == Time.frameCount) return;
            if (Play(equipment, equipClip, .22f)) { EquipmentCount++; equipFrame = Time.frameCount; }
        }
        public void Dropped() { if (Play(handling, dropClip, .3f)) DropCount++; }
        public void Thrown() { if (Play(handling, throwClip, .34f)) ThrowCount++; }
        public void Sold()
        {
            // Bulk deliveries still sell every can; cap the chime rate and concurrent voices.
            if (Time.unscaledTime < nextSale) return;
            if (Play(sale, saleClip, .34f)) { SaleCount++; nextSale = Time.unscaledTime + .12f; }
        }
        public void PunchHit(Vector3 position)
        {
            impact.transform.position = position;
            if (Play(impact, punchClip, .48f)) PunchCount++;
        }
        void Update()
        {
            // These short cues should not resume as stale actions when leaving a pause/menu.
            if (!CanPlay) Stop();
        }
        void Stop() { if (handling) handling.Stop(); if (sale) sale.Stop(); if (impact) impact.Stop(); if (equipment) equipment.Stop(); }
        void OnDisable() => Stop();
    }
}
