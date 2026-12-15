using System;
using RoR2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkyTrio
{
    // One meter per local HUD. Never modify the game's scrolling segments,
    // which contain duplicated labels that get rewritten on language changes.
    internal sealed class EndlessMeter
    {
        internal readonly GameObject Panel;
        private readonly DifficultyBarController bar;
        private readonly bool tower;
        private RectTransform root, fill;
        private TextMeshProUGUI current, next;
        private TextMeshProUGUI levelLabel;
        private float previousMinimum;
        private int displayedTier;

        internal EndlessMeter(GameObject panel, bool tower)
        {
            Panel = panel;
            this.tower = tower;
            bar = panel.GetComponentInChildren<DifficultyBarController>(true);
        }

        internal void Refresh(float level)
        {
            if (!bar || bar.segmentDefs == null) return;
            int count = bar.segmentDefs.Length;
            int tier = EndlessProgress.Tier(level, count, bar.levelsPerSegment, out float fraction);
            if (tier == 0)
            {
                if (root && root.gameObject.activeSelf) root.gameObject.SetActive(false);
                displayedTier = 0;
                return;
            }
            if (!root && !Create()) return;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            if (tier != displayedTier)
            {
                current.text = "ENDLESS " + tier;
                double threshold = 1d + ((double)count + tier) * bar.levelsPerSegment;
                next.text = threshold <= EndlessProgress.SafeLevel
                    ? "NEXT  <color=#FFDD99>Lv. " + (int)Math.Ceiling(threshold) + "</color>"
                    : "Lv. " + EndlessProgress.SafeLevel;
                displayedTier = tier;
            }
            if (fill.anchorMax.x != fraction) fill.anchorMax = new Vector2(fraction, 1f);
        }

        private bool Create()
        {
            // Tower keeps its difficulty bar inactive. Join the native vertical
            // layout below the wave counter, leaving space for objectives.
            Transform parent = tower ? Panel.transform.Find("RightInfoBar") : bar.viewPort;
            if (!parent) return false;
            var source = tower ? Panel.transform.Find("WavePanel/WaveText")?.GetComponent<TextMeshProUGUI>()
                : bar.labels != null && bar.labels.Length != 0 ? bar.labels[0] : null;
            if (!source || !source.font) return false;

            // Vanilla stops shrinking the level readout at five digits.
            var display = Panel.GetComponentInChildren<AmbientLevelDisplay>(true);
            if (display && display.text && display.text.enableAutoSizing)
            {
                levelLabel = display.text;
                previousMinimum = levelLabel.fontSizeMin;
                levelLabel.fontSizeMin = Mathf.Min(4f, previousMinimum);
            }

            Color accent = bar.segmentDefs[bar.segmentDefs.Length - 1].color;
            var dark = new Color32(48, 16, 36, 255);
            root = Plate(parent, "SkyTrio Endless", 0, 1, dark);
            if (tower)
            {
                root.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;
                root.SetAsFirstSibling();
            }
            Plate(root, "Tier background", 0, .5f, Color.Lerp(dark, accent, .58f));
            current = Label(root, "Tier", 0, .5f, source, 11.5f);
            next = Label(root, "Next level", .5f, 1f, source, 10f);
            var track = Plate(root, "Track", 0, 1, new Color32(27, 9, 21, 255));
            track.anchorMax = Vector2.right;
            track.offsetMax = Vector2.up * 2.5f;
            fill = Plate(track, "Progress", 0, 0, new Color32(255, 205, 106, 255));
            displayedTier = 0;
            return true;
        }

        private static RectTransform Rect(Transform parent, string name, float min, float max)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(min, 0f);
            rect.anchorMax = new Vector2(max, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform Plate(Transform parent, string name, float min, float max, Color color)
        {
            var rect = Rect(parent, name, min, max);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return rect;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, float min, float max,
            TextMeshProUGUI source, float size)
        {
            var rect = Rect(parent, name, min, max);
            rect.offsetMin = new Vector2(4f, 2.5f);
            rect.offsetMax = new Vector2(-4f, 0f);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.font = source.font;
            label.fontSharedMaterial = source.fontSharedMaterial;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 4f;
            label.fontSizeMax = size;
            return label;
        }

        internal void Remove()
        {
            if (levelLabel) levelLabel.fontSizeMin = previousMinimum;
            if (root) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
