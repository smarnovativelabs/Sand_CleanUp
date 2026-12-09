using UnityEngine;
using UnityEngine.UI;

// Presents the existing quality dropdown as three buttons without changing its save logic.
public sealed class SettingsQualityTabs : MonoBehaviour
{
    public Dropdown source;
    public Image[] backgrounds;
    public Text[] labels;
    public Sprite normalSprite;
    public Sprite selectedSprite;
    public GameObject[] selectedPlates;

    private void OnEnable()
    {
        if (source == null) return;
        source.onValueChanged.AddListener(Refresh);
        Refresh(source.value);
    }

    private void OnDisable()
    {
        if (source != null) source.onValueChanged.RemoveListener(Refresh);
    }

    public void Select(int index)
    {
        if (source == null || index < 0 || index >= source.options.Count) return;
        source.value = index;
        Refresh(source.value);
    }

    public void Refresh(int index)
    {
        for (int i = 0; i < backgrounds.Length; i++)
        {
            bool selected = i == index;
            if (selectedPlates != null && i < selectedPlates.Length && selectedPlates[i] != null)
                selectedPlates[i].SetActive(selected);
            else if (backgrounds[i] != null)
                backgrounds[i].sprite = selected ? selectedSprite : normalSprite;
            if (i < labels.Length && labels[i] != null)
            {
                labels[i].color = selected ? new Color(0.04f, 0.06f, 0.12f) : Color.white;
                var shadow = labels[i].GetComponent<Shadow>();
                if (shadow != null) shadow.enabled = !selected;
            }
        }
    }
}
