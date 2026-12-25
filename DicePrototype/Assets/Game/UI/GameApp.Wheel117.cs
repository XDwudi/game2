using System;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    // V1.1.7 (S2, F1; v116/KNOWN_ISSUES KI-01): the outcome wheel of 错乱乘积. It stops by the drawn position, so each of its
    // nine wedges prints the multiplier that position really has for the card that owns the draw (one star and diamond read
    // their own factorUnits2), and the result stands in the hub. Every colour is the active palette's; a number takes the
    // palette colour that reads best on its wedge.
    public sealed partial class GameApp
    {
        /// <summary>Wheel units (the prefab's) to design units: a number is then 23 units high, 15 pixels at 720p.</summary>
        public const float WheelScale117 = 1.3f;
        private const float WheelRadius117 = 62, WheelHub117 = 30, WheelNumbers117 = 44.5f, WheelPointer117 = 9;
        private static readonly Vector2 WheelCentre117 = new Vector2(96, 72);

        /// <summary>The factors of C53 by drawn position, in halves, for the star of the card that owns the draw.</summary>
        private int[] WheelUnits117(string ownerId)
        {
            var owner = lastPresentationAfter07?.lastSubmission?.snapshot?.equippedControllers?.FirstOrDefault(c => c.instanceId == ownerId);
            return Config.Controller("C53").ParametersFor(owner?.star ?? 1).factorUnits2;
        }

        /// <summary>Top left of the wheel's effect rectangle so that the disc is centred on the owner's card and stays in the row.</summary>
        private static Vector2 WheelPoint117(Vector2 centre, Rect row)
        {
            float radius = WheelRadius117 * WheelScale117;
            centre.x = Mathf.Clamp(centre.x, row.xMin + radius, row.xMax - radius);
            centre.y = Mathf.Clamp(centre.y, row.yMin + radius + WheelPointer117 * WheelScale117, row.yMax - radius);
            return centre - WheelCentre117 * WheelScale117;
        }

        /// <summary>The first of the given palette colours on which some palette text colour reads (4.95:1).</summary>
        private static Color WheelFill117(params Color[] fills)
        {
            foreach (var fill in fills)
            {
                BestLabel11(fill, out float ratio);
                if (ratio >= PickContrast11) return fill;
            }
            return UiKit.Ink;
        }

        private static void DressWheel117(Art07PrefabView view, int[] units2)
        {
            var wheel = view.icon.rectTransform;
            view.icon.enabled = false;
            var disc = view.visualRoot.Find("WheelDisc117")?.GetComponent<WheelDisc117>();
            if (disc == null)
            {
                foreach (Transform child in wheel) if (child.name.StartsWith("OutcomeSpoke", StringComparison.Ordinal)) child.gameObject.SetActive(false);
                view.visualRoot.Find("OutcomePointer")?.gameObject.SetActive(false);
                var root = UiKit.Rect(view.visualRoot, "WheelDisc117", WheelCentre117.x - WheelRadius117, WheelCentre117.y - WheelRadius117, 2 * WheelRadius117, 2 * WheelRadius117);
                root.SetAsFirstSibling();
                disc = UiKit.Component<WheelDisc117>(root.gameObject);
            }
            Color even = WheelFill117(UiKit.Panel, UiKit.Background), odd = WheelFill117(UiKit.PanelLight, UiKit.Ink);
            Color lit = WheelFill117(UiKit.Gold, UiKit.Reward, UiKit.Paper), hub = WheelFill117(UiKit.Paper, UiKit.Ink);
            var labels = view.uprightWheelLabels;
            for (int i = 0; i < labels.Length; i++)
            {
                float angle = (90 + i * 360f / labels.Length) * Mathf.Deg2Rad;
                var label = labels[i].GetComponent<TextMeshProUGUI>();
                labels[i].anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * WheelNumbers117;
                labels[i].sizeDelta = new Vector2(36, 24);
                label.text = i < units2.Length ? PlayerNumberFormat.Ratio(units2[i], 2) : "";
                label.fontSize = 18;
                label.fontStyle = FontStyles.Bold;
                label.alignment = TextAlignmentOptions.MidlineGeoAligned;
                NoWrap11(label);
            }
            disc.LitChanged = _ => { for (int i = 0; i < labels.Length; i++) labels[i].GetComponent<TextMeshProUGUI>().color = BestLabel11(disc.Fill(i), out float unused); };
            disc.Configure(wheel, Enumerable.Range(0, labels.Length).Select(i => i % 2 == 0 ? even : odd).ToArray(), lit, hub, UiKit.Gold, UiKit.Ink, WheelHub117);
            var result = (TextMeshProUGUI)view.value;
            var box = result.rectTransform;
            box.anchoredPosition = new Vector2(WheelCentre117.x - WheelHub117, -(WheelCentre117.y - 16));
            box.sizeDelta = new Vector2(2 * WheelHub117, 32);
            result.fontSize = 21;
            result.fontStyle = FontStyles.Bold;
            result.alignment = TextAlignmentOptions.MidlineGeoAligned;
            result.color = BestLabel11(hub, out float ratio);
            NoWrap11(result);
        }
    }
}
