using System;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    // Page composition only. All actions keep the existing session and save paths.
    public sealed partial class GameApp
    {
        private static readonly int[] DefaultCoverDrawOrder114 = { 0, 3, 1, 2 };

        private void Menu071()
        {
            ShowMenuTray17(true);
            DrawMenuWordmark16(true);
            float[] cardX={164,374,602,824},cardY={484,450,460,490},angles={12,5,-5,-12};
            var floor = MenuFloor114();
            float cardW = 218, cardH = 280;
            Vector2 rearCenter = Vector2.zero, front = Vector2.zero;
            if (floor != null)
            {
                rearCenter = (floor.corners[0] + floor.corners[1]) * .5f;
                front = (floor.corners[2] + floor.corners[3]) * .5f;
                float mid = (rearCenter.x + front.x) * .5f + 22;
                // Shorter floors still need room for the front row of real dice.
                float cardBaseline = Mathf.Min(rearCenter.y, front.y - 360);
                cardW = 200; cardH = 256;
                cardX = new[] { mid - 238, mid - 111, mid + 111, mid + 238 };
                cardY = new[] { cardBaseline + 64, cardBaseline + 58, cardBaseline + 58, cardBaseline + 64 };
                angles = new[] { 9f, 3f, -3f, -9f };
            }
            for (int order = 0; order < 4; order++)
            {
                int i = floor != null ? DefaultCoverDrawOrder114[order] : order;
                RectTransform card;
                if(i==1||i==2)
                {
                    var face=new CardFace13{contentId=i==1?"C48":"C29",menuCover=true};
                    var printed=DrawCard13(main,"MenuCardBack"+i,cardX[i],cardY[i],cardW,cardH,face,CardSize13.Table,null,false);
                    card=(RectTransform)printed.transform;
                    foreach(var graphic in printed.GetComponentsInChildren<UnityEngine.UI.Graphic>())graphic.raycastTarget=false;
                }
                else
                {
                    card=UiKit.PaperFrame(main,"MenuCardBack"+i,cardX[i],cardY[i],cardW,cardH,UiKit.Paper);
                    card.GetComponent<UnityEngine.UI.Image>().sprite=UiKit.Template("ui_card_controller");
                    var back=UiKit.Box(card,"PrintedCardBack",4,4,cardW-8,cardH-8,Color.white).GetComponent<UnityEngine.UI.Image>();
                    back.sprite=UiKit.Template("ui_card_back");back.preserveAspect=true;
                }
                if (floor != null)
                {
                    card.pivot = new Vector2(.5f, .5f);
                    card.anchoredPosition = new Vector2(cardX[i], -cardY[i]);
                }
                card.localRotation=Quaternion.Euler(0,0,angles[i]);
            }
            var centers=new[]{new Vector2(332,880),new Vector2(640,894),new Vector2(976,882)};
            if (floor != null)
                centers = new[] { front + new Vector2(-133,-88), front + new Vector2(21,-80), front + new Vector2(181,-92) };
            for(int i=0;i<3;i++)
            {
                var die=DiceFactory.CreateStandard(Config,i+1);die.dieId="$menu"+i;
                var face=die.faces.First(f=>f.permanentPip==i*2+1);
                var shown = new DieHandState{dieId=die.dieId,currentFaceId=face.faceId,currentPip=face.permanentPip,currentColor=face.baseColor,hasRolled=true,isLocked=true};
                if (floor != null) table.DisplayResting114(die, shown, centers[i], 1.05f, i == 0 ? 12 : i == 1 ? 38 : -20);
                else table.Display(die, shown, centers[i], 1.65f);
            }
            var p=UiKit.PaperFrame(main,"MenuPanel",1216,76,616,928,UiKit.Paper);
            var heading=UiKit.Text(p,"MenuLabel","一桌新的可能",32,24,552,68,30,UiKit.Ink,TextAlignmentOptions.Center);
            heading.fontStyle=FontStyles.Bold;
            UiKit.Box(p,"MenuRule",40,108,536,2,Color.Lerp(UiKit.Paper,UiKit.Ink,.6f));
            bool hasSave=ViewState!=null;
            if(hasSave)
            {
                Primary16(p,"ContinueRun","继续对局",36,148,544,88,ContinueRun07);
                UiKit.Button(p,"NewRun","开始新的一局",36,342,544,80,ShowNewRun07);
            }
            else Primary16(p,"NewRun","开始新的一局",36,148,544,88,ShowNewRun07);
            foreach (string action in new[] { "NewRun", "ContinueRun" })
            {
                var text = p.Find(action + "/Label")?.GetComponent<TextMeshProUGUI>();
                if (text == null) continue;
                if (action == (hasSave ? "ContinueRun" : "NewRun"))
                {
                    // Let the primary button retain its authored physical font and weight.
                    text.fontSize = UiKit.ReadableSize114(Mathf.Max(30, text.fontSize), 28);
                    if (ThemeId11 == "deco")
                    {
                        // The Regular title's thin horizontal stroke needs the darker lacquer at menu size.
                        var face = text.transform.parent.GetComponent<UnityEngine.UI.Button>().targetGraphic;
                        for (int step = 0; step < 3; step++) face.color = Color.Lerp(face.color, Color.black, .05f);
                    }
                }
                else
                {
                    text.fontSize = UiKit.ReadableSize114(text.fontSize, 22);
                    text.fontStyle |= FontStyles.Bold;
                }
            }
            string saved=hasSave?$"{StageLabel116(ViewState.stage.stageIndex)} · {PlayerNumberFormat.Gold(ViewState.gold)} 金币":""; // V1.1.8 (D5): without a save nothing is said about it; v1.1.6 (W7a): "无尽第 N 关" in endless mode
            if(hasSave&&ViewState.debugWorkspace)saved+=(IsPracticeRun11?"\n练习模式 · 种子 ":"\n调试对局 · 种子 ")+ViewState.seed;
            if(versionNotice117&&!hasSave)DrawVersionNotice117(p); // V1.1.7 (S2, F8): in the place of "暂无存档 · 开始你的第一局"
            else if(hasSave)UiKit.Text(p,"SavedSeed",saved,48,236,520,96,UiKit.ReadableSize114(23,20),LabelOn11(p,UiKit.Ink),TextAlignmentOptions.Center).fontStyle=FontStyles.Bold;
            float first=hasSave?442:versionNotice117?342:256;
            UiKit.Button(p,"MenuHandbook","手册",36,first,544,80,ShowMenuHandbook07);
            UiKit.Button(p,"MenuSettings","设置",36,first+100,544,80,ShowSettings07);
            UiKit.Button(p,"Quit","退出游戏",36,first+200,544,80,ConfirmQuit07);
            DrawMenuRecord111(p,first+304); // v1.1.1 (W7b): the formal all-time highest hand
            var version=UiKit.FlatButton(main,"BuildVersion","关于",1264,908,520,64,ShowBuildVersion);
            version.GetComponentInChildren<TextMeshProUGUI>().color=LabelOn11(p,UiKit.Ink);
            version.targetGraphic.color=PaperMuted071;
            DrawNotice07();
            var veil=UiKit.Box(main,"MenuEntranceVeil",0,0,1920,1080,UiKit.Background).GetComponent<UnityEngine.UI.Image>();veil.transform.SetAsLastSibling();
            UiKit.Component<Art07MenuReveal>(main.gameObject).Bind("menu:"+(ViewState?.runId??"new")+":"+(ViewState?.actionSequence??0),p,veil,
                new[]{"ContinueRun","NewRun","MenuHandbook","MenuSettings","Quit"}.Select(id=>p.Find(id) as RectTransform).Where(t=>t!=null&&t.gameObject.activeSelf).ToArray());
        }

        private static void ReceiptRule071(Transform parent,string name,float x,float y,float width)
        {
            // One quiet printed line keeps the receipt readable without per-row card frames.
            // v1.1.5 (review round 6): a hairline, so it is drawn in a 1280x720 window too.
            UiKit.Box(parent,name,x,y,width,UiKit.Hairline115,Color.Lerp(UiKit.Ink,UiKit.Paper,.72f));
        }
    }
}
