using System;
using DiceCraft.Core;
using UnityEngine;

namespace DiceCraft
{
    // v0.73 presentation only: real dice inside interface panels (shop counter, owned strip, dice library).
    public sealed partial class GameApp
    {
        /// <summary>Premultiplied material of the interface dice image. Bound by V073Setup so the shader ships with the player.</summary>
        public Material uiDiceImageMaterial073;
        private Art073DiceLayer uiDiceLayer073, modalDiceLayer114;
        /// <summary>The table that draws interface dice. Never rolls; never holds a hand.</summary>
        public DiceTable UiDice073 => UiDiceLayer073 != null ? UiDiceLayer073.Dice : null;
        public Art073DiceLayer UiDiceLayer073 => modal && modalDiceLayer114 != null ? modalDiceLayer114 : uiDiceLayer073;
        public Art073DiceLayer ScreenDiceLayer114 => uiDiceLayer073;


        private void InitializeUiDice073()
        {
            if (uiDiceLayer073 != null || table == null || table.viewCamera == null) return;
            uiDiceLayer073 = gameObject.AddComponent<Art073DiceLayer>();
            uiDiceLayer073.Configure(table, canvas, main, uiDiceImageMaterial073, false);
        }

        private DiceTable DiceOwner114(bool inModal)
        {
            if (!inModal) return uiDiceLayer073.Dice;
            if (modalDiceLayer114 == null)
            {
                modalDiceLayer114 = gameObject.AddComponent<Art073DiceLayer>();
                modalDiceLayer114.Configure(table, canvas, overlay, uiDiceImageMaterial073, true);
            }
            return modalDiceLayer114.Dice;
        }

        /// <summary>Three-quarter view with physical face 1 toward the viewer.</summary>
        private Quaternion DieRest073(int face = 0) => UiDice073.FaceToCamera073(face, -27f, 33f);

        /// <summary>
        /// A draggable real die centred in a rectangle of the given parent. <paramref name="inModal"/> says
        /// which layer owns it: screen dice hide while a modal is open, modal dice hide when it closes.
        /// </summary>
        private Art073DieView DieView073(Transform parent, string name, string slot, DieInstance die, float x, float y, float w, float h, float size,
            bool inModal = false, bool spin = false, Action click = null, Action<int> faceClick = null, RectTransform clip = null, int restFace = 0)
        {
            var rect = UiKit.Rect(parent, name, x, y, w, h);
            var view = UiKit.Component<Art073DieView>(rect.gameObject);
            var owner = DiceOwner114(inModal);
            view.Bind(owner, slot, die, size, owner.FaceToCamera073(die, restFace, -27f, 33f),
                () => inModal ? modal : !inMenu && !CoveredByGuide073(rect), clip, true, spin);
            view.clicked = click; view.faceClicked = faceClick; view.turned = null;
            return view;
        }

        /// <summary>
        /// Interface dice are drawn above the whole screen layer. The first-run guide paper lives in that
        /// layer, so a die it covers must step aside instead of showing through the paper.
        /// </summary>
        private bool CoveredByGuide073(RectTransform cell)
        {
            if (!guide07 && !guideDockTailHold07) return false;
            var paper = GuideElement07("FirstRunGuide"); if (paper == null) return false;
            return GuideBounds07(paper).Overlaps(GuideBounds07(cell));
        }

        /// <summary>Soft floor shadow under an interface die (the dice texture itself carries no shadow).</summary>
        private void DieShadow073(Transform parent, string name, float centreX, float baseY, float width)
        {
            var sprite = UiKit.Template("ui_die_shadow"); if (sprite == null) return;
            var shadow = UiKit.Box(parent, name, centreX - width * .5f, baseY - width * .25f, width, width * .5f, Color.white).GetComponent<UnityEngine.UI.Image>();
            shadow.sprite = sprite; shadow.type = UnityEngine.UI.Image.Type.Simple; shadow.raycastTarget = false;
        }
    }
}
