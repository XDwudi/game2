using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        private int newRunPreviewGeneration07;
        // v1.1.6 (W7d, DEV_PLAN 5, 9.4): the dialog spans the window. Left: the chosen starting set's dice in the tray, the
        // faces of each die under it and the set's words. Right: the seven sets (4 + 3). Below: the chosen set's own five-tier
        // ladder, "更多选项" (the seed) and the start button. Choose the set first, then the tier. V1.1.7 N1-C: GameApp.NewRun117.cs.
        private const float NewRunPanelW116 = 1840, NewRunPanelH116 = 1032;
        // The dialog starts on a whole pixel at 1280x720 too (3 design units are 2 pixels): 39 rather than the centred 40, so the
        // edges of its controls are sharp there (V1.1.4 RES06 measures the start button's edge; the old dialog sat at 300).
        private const float NewRunPanelX114 = 39, NewRunPanelY115 = (1080 - NewRunPanelH116) / 2;
        private static readonly Rect NewRunTray114 = new Rect(24,144,640,248);
        private const float NewRunRim114 = 16;
        private const float NewRunRightX116 = 704, NewRunSetGap116 = 12, NewRunBottomY117 = NewRunPanelH116 - 80;
        private readonly Dictionary<string,NewRunView116.StartView> newRunStarts116 = new Dictionary<string,NewRunView116.StartView>();

        /// <summary>The session's own new run of a set (dice, start cards, budgets, slots), asked once per set.</summary>
        private NewRunView116.StartView NewRunStart116(string setId)
        {
            if(!newRunStarts116.TryGetValue(setId,out var start))newRunStarts116[setId]=start=NewRunView116.Preview(Config,setId);
            return start;
        }

        // S02 owns only a view of freshly made starting dice. No current result or Session is created.
        private void OpenNewRunPanel07()
        {
            bool fresh=PrepareModalMotion07("new-run07");
            ShowMenuTray17(false);
            // A redraw after choosing a set keeps the seed typed so far.
            string keptSeed=!fresh?NewRunSeed117:"";
            if(fresh)newRunMore117=false;
            int generation=++newRunPreviewGeneration07;
            modal=true;diceSheet07=true;UiKit.Clear(overlay);table.Hide();main.gameObject.SetActive(false);
            const float W=NewRunPanelW116,H=NewRunPanelH116;
            var p=UiKit.Rect(overlay,"Dialog",NewRunPanelX114,NewRunPanelY115,W,H);
            if(fresh){newRunSet116=DefaultNewRunSet116;newRunDifficulty115=DefaultNewRunDifficulty115;}
            string setId=SelectedNewRunSet116;
            var start=NewRunStart116(setId);
            var scrim=new Color(.015f,.03f,.035f,.35f);
            // The paper, aperture and scrim travel together during the 16px entrance.
            // Extra outside extent prevents a moving edge exposing an undimmed screen strip.
            var tray=NewRunTray114;
            WindowScrim114(p, scrim, tray, overscan: 16);
            UiKit.Box(p,"PaperTop",0,0,W,tray.y,UiKit.Paper,true);
            UiKit.Box(p,"PaperBottom",0,tray.yMax,W,H-tray.yMax,UiKit.Paper,true);
            UiKit.Box(p,"PaperLeft",0,tray.y,tray.x,tray.height,UiKit.Paper,true);
            UiKit.Box(p,"PaperRight",tray.xMax,tray.y,W-tray.xMax,tray.height,UiKit.Paper,true);
            UiKit.Outline(p,"PaperFrame",0,0,W,H,UiKit.Ink,2);
            var frame=UiKit.Box(p,"DiceTrayFrame",tray.x,tray.y,tray.width,tray.height,Color.white).GetComponent<UnityEngine.UI.Image>();
            frame.sprite=UiKit.Template("ui_dice_tray");
            frame.type=UnityEngine.UI.Image.Type.Sliced;frame.fillCenter=false;frame.raycastTarget=false;
            if(frame.sprite!=null)
            {
                var border=frame.sprite.border;
                float largest=Mathf.Max(Mathf.Max(border.x,border.z),Mathf.Max(border.y,border.w));
                frame.pixelsPerUnitMultiplier=largest>0?largest/(frame.pixelsPerUnit*NewRunRim114):1;
            }
            else
            {
                frame.color=Color.clear;
                UiKit.Outline(frame.transform,"Rim",0,0,tray.width,tray.height,UiKit.Ink,NewRunRim114);
            }
            UiKit.Box(p,"DiceTrayRaycast",tray.x,tray.y,tray.width,tray.height,Color.clear,true);
            var title=UiKit.Text(p,"DialogTitle","新的一局",24,4,1160,88,40,UiKit.Ink);title.fontStyle=FontStyles.Bold;UiKit.Role(title,TextRole.ScreenTitle);
            ReceiptRule071(p,"HeadingRule",24,92,W-48);
            var close=UiKit.FlatButton(p,"CloseDialog","×",W-88,12,64,64,CloseModal);
            close.GetComponentInChildren<TextMeshProUGUI>().color=UiKit.Ink;
            // V1.1.7 N1-C: the chosen set's name and its one line, its dice in the tray and every face of each under it, then its
            // trait, its cost and the rules of its new run, as the session makes it (v1.1.6, M2_NOTES 6).
            var chosen=NewRunView116.Set(Config,FormalRecords111,setId,setId);
            var setTitle=NoWrap11(UiKit.Text(p,"NewRunSetTitle117",chosen.name,24,96,240,44,28,UiKit.Ink,TextAlignmentOptions.MidlineLeft));setTitle.fontStyle=FontStyles.Bold;
            float setX=24+(GlyphBox11(setTitle,out var setInk)?setInk.xMax:240)+16,setSize=UiKit.ReadableSize114(18,LabelEm115);
            var setText=NoWrap11(UiKit.Text(p,"NewRunSetText117",chosen.text,setX,100,664-setX,40,setSize,UiKit.Ink,TextAlignmentOptions.MidlineLeft));Condense117(setText,664-setX);
            DrawNewRunFaces116(p,start.dice);
            ReceiptRule071(p,"StartRulesRule",24,484,640);
            DrawStartWords117(p,start,24,494,640);
            DrawStartingSets116(p,NewRunRightX116,94,W-24-NewRunRightX116,setId);
            const float ry=656;
            ReceiptRule071(p,"DifficultyRule115",24,ry,W-48);
            DrawDifficultyRow115(p,24,ry+8);
            DrawNewRunNotices117(p,ry+8+40+DifficultyCardHeight116+6);
            DrawMoreOptions117(p,keptSeed,NewRunBottomY117);
            var startButton=Primary16(p,"StartNew",ViewState==null?"开始":"放弃当前进度并开始",W-24-544,NewRunBottomY117,544,64,()=>
            {
                string value=NewRunSeed117;uint parsed;
                if(!string.IsNullOrWhiteSpace(value)&&!GameRng.TryParseSeed(value,out parsed)){ShowSeedError117(p,NewRunBottomY117);return;}
                if(Session?.HasPendingSave==true){SaveFailure();return;}
                // The panel offers open sets and tiers only; the record decides (a set or tier that closed meanwhile falls back).
                string set=SelectedNewRunSet116;
                if(!FormalRecords111.IsStartingSetUnlocked(set))set=GameConfig.StandardSetId;
                string difficulty=SelectedNewRunDifficulty115;
                if(!DifficultyUnlocked116(set,difficulty))difficulty=GameConfig.DefaultDifficultyId;
                CloseModal();StartNew(value,difficulty,set);
            });
            if(ThemeId11=="sancai")
            {
                var label=startButton.transform.Find("Label").GetComponent<TextMeshProUGUI>();
                label.fontSize=UiKit.ReadableSize114(label.fontSize,18);
            }
            FadeModal07(p,fresh,.18f,.10f);
            var reveal=UiKit.Box(p,"InitialDiceReveal",tray.x,tray.y,tray.width,tray.height,UiKit.Felt).GetComponent<UnityEngine.UI.Image>();
            var revealGroup=UiKit.Component<CanvasGroup>(reveal.gameObject);
            revealGroup.ignoreParentGroups=true;revealGroup.blocksRaycasts=false;revealGroup.interactable=false;
            if(!fresh)revealGroup.alpha=0;
            StartCoroutine(NewRunPreview07(p,p.GetComponent<Art07PanelMotion>(),revealGroup,start.dice,chosen.faces,generation));
        }

        /// <summary>
        /// v1.1.6 (W7d): every face of every die of the chosen set, under the die in the tray, in two rows: faces 1-3 above and
        /// 4-6 below (the shop's face tiles: pips in the face colour, a gold rim on gold faces, the texture written under a tile).
        /// V1.1.7 N1-C: four and four for an eight-sided die.
        /// </summary>
        private void DrawNewRunFaces116(RectTransform dialog,DieInstance[] dice)
        {
            var tray=NewRunTray114;float pitch=(tray.width-2*NewRunRim114)/dice.Length;
            const float gap=4;
            for(int i=0;i<dice.Length;i++)
            {
                int perRow=Mathf.CeilToInt(dice[i].faces.Length/2f);bool cut=Config.KindOf(dice[i].faces).id==GameConfig.EightSidedKindId;
                float tile=Mathf.Min(34,Mathf.Floor((pitch-12-(perRow-1)*gap)/perRow)),w=perRow*tile+(perRow-1)*gap,h=2*tile+gap;
                float cx=tray.x+NewRunRim114+pitch*(i+.5f);
                var grid=UiKit.Rect(dialog,"NewRunFaces116_"+i,cx-w*.5f,tray.yMax+8+(72-h)*.5f,w,h);
                // A darker plate under the paper-coloured tiles so each face reads as a square on the paper; a cut face has its own line.
                if(!cut){var plate=UiKit.Box(grid,"FacePlate116",-3,-3,w+6,h+6,Color.Lerp(UiKit.Paper,UiKit.Ink,.22f));plate.GetComponent<UnityEngine.UI.Image>().raycastTarget=false;}
                for(int r=0;r<2;r++)
                {
                    var half=new DieInstance{dieId=dice[i].dieId,faces=dice[i].faces.Skip(perRow*r).Take(perRow).ToArray()};
                    var row=UiKit.Rect(grid,"Faces"+r,0,r*(tile+gap),w,tile);
                    FaceStrip14(row,half,0,0,tile,LabelOn11(dialog.Find("PaperBottom") as RectTransform,PaperMuted071),null,null,"Face116_",gap);
                }
            }
        }

        private IEnumerator NewRunPreview07(RectTransform panel,Art07PanelMotion motion,CanvasGroup reveal,DieInstance[] dice,FaceState[][] telling,int generation)
        {
            var tray=NewRunTray114;
            float pitch=(tray.width-2*NewRunRim114)/dice.Length;
            float targetHeight=.60f*(tray.height-2*NewRunRim114);
            var yaws=new float[]{-12,16,-6,12,-16};
            // V1.1.7 (A2): an eight-sided die lies with the face its set's cell shows for it on top, the numeral upright.
            int Top(int i)=>Mathf.Max(0,Array.FindIndex(dice[i].faces,f=>i<telling.Length&&f.faceId==telling[i][0].faceId));
            Quaternion Pose(int i)=>table.ShapeOf117(dice[i]).Octahedral?table.RestingPose117(dice[i],Top(i),yaws[i%yaws.Length]):Quaternion.Euler(0,yaws[i%yaws.Length],0);
            // v1.1.6 (W7d): a set with fewer dice than the one shown before leaves no die of the old set in the tray.
            for(int i=dice.Length;i<Config.debug.maxDice;i++)table.HideStaticPreview073("new-run-"+i);
            var priorMatrix=Matrix4x4.zero;float priorOffset=float.NaN;
            while(modal&&modalIdentity07=="new-run07"&&generation==newRunPreviewGeneration07&&panel!=null&&panel.gameObject.activeInHierarchy)
            {
                float offset=reduced?0:16*(1-motion.Alpha);
                panel.anchoredPosition=new Vector2(NewRunPanelX114,-NewRunPanelY115-offset);if(reveal.alpha>0||motion.Alpha<1)reveal.alpha=1-motion.Alpha;
                var matrix=panel.localToWorldMatrix;
                var first=table.GetFaceOrientation("$static-preview:new-run-0");
                if(offset!=priorOffset||matrix!=priorMatrix||first==null||!first.gameObject.activeInHierarchy)
                {
                    for(int i=0;i<dice.Length;i++)
                    {
                        var center=new Vector2(tray.x+NewRunRim114+pitch*(i+.5f),tray.center.y+(i%2==0?-6:6));
                        Vector3 local=table.designRoot.InverseTransformPoint(panel.TransformPoint(new Vector3(center.x,-center.y,0)));
                        PlaceNewRunDie07("new-run-"+i,dice[i],new Vector2(local.x,-local.y),Pose(i),pitch-12,targetHeight);
                    }
                    priorOffset=offset;priorMatrix=matrix;
                }
                yield return null;
            }
        }

        private void PlaceNewRunDie07(string slot,DieInstance die,Vector2 desired,Quaternion rotation,float maxWidth,float targetHeight)
        {
            // Fit the projected real mesh, then center it. A fixed plane intercept alone shifts
            // tall geometry toward the top of the aperture. This never changes face data/rotation.
            float size=1.2f;Vector2 center=desired;
            for(int pass=0;pass<3;pass++)
            {
                table.ShowStaticPreview07(slot,die,center,rotation,size);
                Transform pivot=table.GetFaceOrientation("$static-preview:"+slot);
                var low=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
                var high=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
                if(table.TryOctahedronScreenBounds117("$static-preview:"+slot,out var near,out var far))
                {
                    // The box around an eight-sided body is far larger than the body itself.
                    near=ScreenToDesign(near);far=ScreenToDesign(far);low=Vector2.Min(near,far);high=Vector2.Max(near,far);
                }
                else foreach(var mesh in pivot.GetComponentsInChildren<MeshFilter>(false))
                {
                    if(mesh.sharedMesh==null)continue;Bounds b=mesh.sharedMesh.bounds;
                    for(int corner=0;corner<8;corner++)
                    {
                        Vector3 v=b.center+Vector3.Scale(b.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                        Vector2 point=ScreenToDesign(table.viewCamera.WorldToScreenPoint(mesh.transform.TransformPoint(v)));
                        low=Vector2.Min(low,point);high=Vector2.Max(high,point);
                    }
                }
                Vector2 span=high-low;// The mesh's axis-aligned source bounds conservatively include the rounded-away corners.
                float fit=Mathf.Min(maxWidth/Mathf.Max(1,span.x),targetHeight*1.05f/Mathf.Max(1,span.y));
                size*=fit;center+=desired-(low+high)*.5f;
            }
            table.ShowStaticPreview07(slot,die,center,rotation,size);
        }
    }
}
