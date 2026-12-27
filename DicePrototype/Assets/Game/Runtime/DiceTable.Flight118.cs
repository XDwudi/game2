using DiceCraft.Core;
using UnityEngine;

namespace DiceCraft
{
    // V1.1.8 (DEV_PLAN A3, B1): a die in the player's hand, or on its way between the pool and the tray, is drawn by the
    // interface dice table above the panels; the play table keeps its place and shows nothing there meanwhile.
    public sealed partial class DiceTable
    {
        /// <summary>
        /// Draws a die that is off the felt: centred on a design position, turned out of its resting pose by the given
        /// degrees about the view axis (<paramref name="roll"/>) and the screen's horizontal (<paramref name="pitch"/>).
        /// It shows the face the hand has thrown. No layout animation: the caller owns the path.
        /// </summary>
        public void DisplayAloft118(DieInstance die, DieHandState hand, Vector2 uiCenter, float size, float roll, float pitch)
        {
            DisplayInternal(die.dieId, die, hand, uiCenter, size, false, false, true);
            var visual = visuals[die.dieId]; var eye = viewCamera.transform;
            visual.pivot.localRotation = Quaternion.AngleAxis(roll, eye.forward) * Quaternion.AngleAxis(pitch, eye.right) * visual.target;
            UpdateFaceVisibility(visual);
        }

        /// <summary>Hides one die now (it is reclaimed at the end of the frame, like every die a redraw leaves out).</summary>
        public void HideOne118(string id)
        {
            if (visuals.TryGetValue(id, out var visual)) visual.root.SetActive(false);
        }

        /// <summary>Keeps a die's place, pose and hit but draws nothing there while another table draws the same die aloft.</summary>
        public void Veil118(string id, bool veiled)
        {
            if (!visuals.TryGetValue(id, out var visual) || visual.rollPivot == null) return;
            visual.rollPivot.gameObject.SetActive(!veiled);
            if (veiled) SettleOne118(visual);
        }

        /// <summary>A die that has just landed: it eases from slightly large to its size.</summary>
        public void Land118(string id, float peak, float seconds)
        {
            if (!visuals.TryGetValue(id, out var visual)) return;
            SettleOne118(visual);
            if (ReducedMotion || UiKit.ReducedMotion || seconds <= 0) return;
            visual.layoutFrom = visual.resting; visual.layoutScaleFrom = visual.layoutScaleTo * peak; visual.layoutRotationFrom = visual.target;
            visual.layoutElapsed = 0; visual.layoutDuration = seconds; visual.layoutMoving = true; visual.lockPunch = false;
            visual.root.transform.localScale = visual.layoutScaleFrom;
        }

        private void SettleOne118(Visual visual)
        {
            visual.layoutMoving = false; visual.root.transform.position = visual.resting;
            visual.root.transform.localScale = visual.layoutScaleTo; visual.pivot.localRotation = visual.target;
            UpdateFaceVisibility(visual);
        }
    }
}
