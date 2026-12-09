using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CanEmAll.EditorTools
{
    /// <summary>Builds the pause button + pause screen as normal scene objects under the factory HUD canvas.</summary>
    public static class FactoryPauseBuilder
    {
        const string SheetPath = "Assets/_Can Em All/Art/UI/SpriteSheets/FactoryUI.png";
        static readonly Color Ink = new Color(.1f, .1f, .16f);

        [MenuItem("Tools/Can Em All/Build Pause UI")]
        public static void BuildMenu()
        {
            var hud = Object.FindFirstObjectByType<FactoryHUD>(FindObjectsInactive.Include);
            if (!hud) { Debug.LogWarning("Open the Can_Em_All scene first (no FactoryHUD found)."); return; }
            Build(hud);
            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        }

        public static void Build(FactoryHUD hud)
        {
            var root = hud.GetComponentInParent<Canvas>().rootCanvas.transform;
            var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            Sprite S(string n) => sprites.TryGetValue(n, out var s) ? s : null;
            var font = hud.money.font;

            // Rebuild from scratch so the menu item is safe to re-run.
            foreach (var old in root.GetComponentsInChildren<FactoryPause>(true).ToArray())
            {
                if (old.panel) Object.DestroyImmediate(old.panel);
                if (old.pauseButton) Object.DestroyImmediate(old.pauseButton);
                Object.DestroyImmediate(old.gameObject);
            }

            var ui = new GameObject("PauseUI", typeof(RectTransform), typeof(FactoryPause));
            ui.transform.SetParent(root, false);
            Stretch((RectTransform)ui.transform);
            var pause = ui.GetComponent<FactoryPause>();
            pause.session = hud.session;

            // HUD pause button (inside the safe area, top-right).
            var parent = hud.safeArea ? (Transform)hud.safeArea : root;
            var button = MakeButton("PauseButton", parent, "", font, 0, S("ButtonDark"), Color.white, new Vector2(110, 110));
            var brt = (RectTransform)button.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1, 1);
            brt.anchoredPosition = new Vector2(-30, -30);
            AddIcon(button.transform, S("IconPause"), Color.white, Vector2.zero, Vector2.zero, true);
            UnityEventTools.AddPersistentListener(button.GetComponent<Button>().onClick, pause.Pause);
            pause.pauseButton = button;

            // Pause panel.
            var panel = new GameObject("PausePanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(ui.transform, false);
            Stretch((RectTransform)panel.transform);
            panel.GetComponent<Image>().color = new Color(.49f, .26f, .78f, 1f);
            pause.panel = panel;

            // Pattern.
            var holder = new GameObject("Pattern", typeof(RectTransform));
            holder.transform.SetParent(panel.transform, false);
            Stretch((RectTransform)holder.transform);
            var patternNames = new[] { "IconCan", "IconBolt", "IconBat", "IconHand", "IconGear", "IconSun" };
            var rng = new System.Random(7);
            const int cols = 9, rows = 5;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    var sprite = S(patternNames[rng.Next(patternNames.Length)]);
                    var go = new GameObject("Doodle", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(holder.transform, false);
                    var img = go.GetComponent<Image>(); img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
                    img.color = new Color(.78f, .6f, 1f, .16f);
                    var rt = (RectTransform)go.transform;
                    float fx = (c + .5f + (r % 2) * .5f + (float)(rng.NextDouble() - .5) * .4f) / cols;
                    float fy = (r + .5f + (float)(rng.NextDouble() - .5) * .4f) / rows;
                    rt.anchorMin = rt.anchorMax = new Vector2(fx, fy);
                    rt.sizeDelta = Vector2.one * (110 + rng.Next(50));
                    rt.localRotation = Quaternion.Euler(0, 0, rng.Next(-35, 35));
                }

            // Title.
            var title = MakeText("Title", panel.transform, "PAUSED", font, 110, new Color(.97f, .93f, 1f));
            Place(title, new Vector2(0, 240), new Vector2(1000, 150));

            // Buttons.
            var size = new Vector2(430, 96);
            var resume = PanelButton("ResumeButton", panel.transform, "RESUME", font, S("ButtonTeal"), S("IconPlay"), size);
            Place(resume.transform, new Vector2(0, -20), size);
            UnityEventTools.AddPersistentListener(resume.GetComponent<Button>().onClick, pause.Resume);
            var settings = PanelButton("SettingsButton", panel.transform, "SETTINGS", font, S("ButtonCream"), S("IconGear"), size);
            Place(settings.transform, new Vector2(0, -135), size);
            UnityEventTools.AddPersistentListener(settings.GetComponent<Button>().onClick, pause.OpenSettings);
            var home = PanelButton("HomeButton", panel.transform, "HOME", font, S("ButtonCream"), S("IconBack"), size);
            Place(home.transform, new Vector2(0, -250), size);
            UnityEventTools.AddPersistentListener(home.GetComponent<Button>().onClick, pause.Home);

            panel.SetActive(false);
            EditorUtility.SetDirty(pause);
            Selection.activeGameObject = ui;
        }

        /// <summary>
        /// Uses a panel the designer already placed in the scene: connects it to FactoryPause, removes the generated panel,
        /// and adds Resume / Settings / Home buttons (wired) to it. Existing children of the panel are left untouched.
        /// </summary>
        public static string ConnectPanel(FactoryPause pause, GameObject userPanel, TMP_FontAsset font)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            Sprite S(string n) => sprites.TryGetValue(n, out var s) ? s : null;
            if (pause.panel && pause.panel != userPanel && pause.panel.transform.IsChildOf(pause.transform)) Object.DestroyImmediate(pause.panel);
            pause.panel = userPanel;

            var size = new Vector2(430, 96);
            var added = "";
            void Add(string name, string label, string bg, string icon, float y, UnityEngine.Events.UnityAction action)
            {
                if (userPanel.transform.Find(name)) return;
                var b = PanelButton(name, userPanel.transform, label, font, S(bg), S(icon), size);
                Place(b.transform, new Vector2(0, y), size);
                UnityEventTools.AddPersistentListener(b.GetComponent<Button>().onClick, action);
                added += name + " ";
            }
            Add("ResumeButton", "RESUME", "ButtonTeal", "IconPlay", -20, pause.Resume);
            Add("SettingsButton", "SETTINGS", "ButtonCream", "IconGear", -135, pause.OpenSettings);
            Add("HomeButton", "HOME", "ButtonCream", "IconBack", -250, pause.Home);
            userPanel.SetActive(false);
            EditorUtility.SetDirty(pause);
            return added;
        }

        static GameObject PanelButton(string name, Transform parent, string label, TMP_FontAsset font, Sprite bg, Sprite icon, Vector2 size)
        {
            var go = MakeButton(name, parent, label, font, 46, bg, Color.white, size);
            var text = go.GetComponentInChildren<TextMeshProUGUI>();
            text.color = Ink; text.alignment = TextAlignmentOptions.Left;
            ((RectTransform)text.transform).offsetMin = new Vector2(100, 0);
            AddIcon(go.transform, icon, Ink, new Vector2(56, 0), new Vector2(50, 50), false);
            return go;
        }

        static void AddIcon(Transform parent, Sprite sprite, Color color, Vector2 pos, Vector2 size, bool fill)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>(); img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false; img.color = color;
            var rt = (RectTransform)go.transform;
            if (fill) { Stretch(rt); rt.offsetMin = new Vector2(24, 24); rt.offsetMax = new Vector2(-24, -24); }
            else { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, .5f); rt.anchoredPosition = pos; rt.sizeDelta = size; }
        }

        static GameObject MakeButton(string name, Transform parent, string label, TMP_FontAsset font, float fontSize, Sprite sprite, Color color, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var image = go.GetComponent<Image>(); image.sprite = sprite; image.color = color;
            if (sprite) image.type = Image.Type.Sliced;
            go.GetComponent<Button>().targetGraphic = image;
            if (fontSize > 0)
            {
                var text = MakeText("Label", go.transform, label, font, fontSize, Ink);
                Stretch((RectTransform)text);
            }
            return go;
        }

        static Transform MakeText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text; t.font = font; t.fontSize = size; t.color = color;
            t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.fontStyle = FontStyles.Bold;
            return go.transform;
        }

        static void Place(Transform t, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)t;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
