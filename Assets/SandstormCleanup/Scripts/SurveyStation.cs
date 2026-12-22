using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    // Wall display shares the live coverage texture with the handheld survey.
    public sealed class SurveyStation : MonoBehaviour
    {
        public RawImage coverage;
        public RectTransform player, playerTag, truck, machine;
        public TMP_Text progress;
    }
}
