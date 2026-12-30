using TMPro;
using UnityEngine;

namespace CanEmAll
{
    // Shared references to the game's existing UI artwork, including the menu replay button.
    public sealed class FactoryTutorialStyle : ScriptableObject
    {
        public Sprite panel, button, hand;
        public TMP_FontAsset font;
        public static FactoryTutorialStyle Load() => Resources.Load<FactoryTutorialStyle>("FactoryTutorialStyle");
    }
}
