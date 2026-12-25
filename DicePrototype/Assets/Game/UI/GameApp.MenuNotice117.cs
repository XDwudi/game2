using TMPro;
using UnityEngine;

namespace DiceCraft
{
    // V1.1.7 (S2, F8; decision D8 in docs/specs/v117/DEV_PLAN.md): the run of an older version was removed at startup. The main
    // menu says so once: the deleted file cannot raise it again, closing it or starting a run ends it, and without such a run it
    // never shows. The formal records are kept in their own file and are not touched. A damaged save of this version keeps its
    // own page (ShowLoadIssue07).
    public sealed partial class GameApp
    {
        public const string VersionNoticeText117="版本已更新，上一局不能继续，记录保留。";
        private bool versionNotice117;
        private void DrawVersionNotice117(RectTransform menu)
        {
            const float w=544,h=86,close=60;
            var paper=UiKit.Frame(menu,"VersionNotice117",36,246,w,h,UiKit.Paper,UiKit.Ink);
            float textW=w-20-close-24;
            var text=UiKit.Text(paper,"VersionNoticeText117",VersionNoticeText117,20,0,textW,h-6,UiKit.ReadableSize114(23,17),LabelOn11(paper,UiKit.Ink),TextAlignmentOptions.MidlineLeft);
            text.fontStyle=FontStyles.Bold;text.text=WrapParagraph21(text,VersionNoticeText117,textW-8);
            UiKit.ActionButton(paper,"DismissVersionNotice117","×",w-close-12,(h-6-close)*.5f,close,close,()=>{versionNotice117=false;Refresh();},UiKit.Paper);
        }
    }
}
