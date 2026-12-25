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
        // six faces of each die under it and the set's new-run rules. Right: the six sets (3 x 2) and the seed. Below: the
        // chosen set's own five-tier ladder and the start button. Choose the set first, then the tier.
        private const float NewRunPanelW116 = 1840, NewRunPanelH116 = 1032;
        // The dialog starts on a whole pixel at 1280x720 too (3 design units are 2 pixels): 39 rather than the centred 40, so the
        // edges of its controls are sharp there (V1.1.4 RES06 measures the start button's edge; the old dialog sat at 300).
        private const float NewRunPanelX114 = 39, NewRunPanelY115 = (1080 - NewRunPanelH116) / 2;
        private static readonly Rect NewRunTray114 = new Rect(24,144,640,248);
        private const float NewRunRim114 = 16;
        private const float NewRunRightX116 = 704, NewRunSetGap116 = 16;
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
            string keptSeed=!fresh&&seedField!=null?seedField.text:"";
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
            // v1.1.6 (W7d, M2_NOTES 6): the dice, rolls, submissions, gold and card slots of the chosen set's new run, as the
            // session makes it (they were the configuration's standard values).
            UiKit.Text(p,"InitialDiceLabel",start.DiceLine,24,96,640,48,20,UiKit.Ink);
            DrawNewRunFaces116(p,start.dice);
            ReceiptRule071(p,"StartRulesRule",24,484,640);
            UiKit.Text(p,"StartRules",NewRunView116.RulesText(start),24,494,640,150,24,UiKit.Ink);
            float setsBottom=DrawStartingSets116(p,NewRunRightX116,96,W-24-NewRunRightX116,setId);
            float sy=setsBottom+16,rightW=W-24-NewRunRightX116;
            var seedLabel=UiKit.Text(p,"SeedLabel","种子（可选）",NewRunRightX116,sy,520,40,20,UiKit.Ink);seedLabel.fontStyle=FontStyles.Bold;
            seedField=UiKit.Input(p,"SeedInput","留空则随机",keptSeed,NewRunRightX116,sy+44,456,64);
            seedField.placeholder.color=LabelOn11((RectTransform)seedField.transform,UiKit.Muted);
            // 72 units square as before (its bevel edge is one of the edges V1.1.4 RES06 reads on this page).
            var random=UiKit.Button(p,"RandomSeed","",NewRunRightX116+473,sy+40,72,72,()=>
            {
                var bytes=new byte[4];using(var rng=System.Security.Cryptography.RandomNumberGenerator.Create())rng.GetBytes(bytes);
                seedField.text=BitConverter.ToUInt32(bytes,0).ToString(System.Globalization.CultureInfo.InvariantCulture);
            });
            var icon=UiKit.Box(random.transform,"RandomIcon",20,18,32,32,UiKit.Ink).GetComponent<UnityEngine.UI.Image>();
            icon.sprite=UiKit.Template("ui_icon_refresh");icon.raycastTarget=false;
            UiKit.Text(p,"SeedHelp16","用同一种子并做相同选择，可重玩同一局",NewRunRightX116,sy+116,544,40,20,LabelOn11(p.Find("PaperBottom") as RectTransform,PaperMuted071));
            float detailsX=NewRunRightX116+560;
            var details=UiKit.Scroll(p,"NewRunDetails",detailsX,sy,NewRunRightX116+rightW-detailsX,156,156);
            FillNewRunDetails07(details,"");
            float ry=Mathf.Max(sy+164,656);
            ReceiptRule071(p,"DifficultyRule115",24,ry,W-48);
            DrawDifficultyRow115(p,24,ry+8);
            var startButton=Primary16(p,"StartNew",ViewState==null?"开始":"放弃当前进度并开始",W-24-544,H-80,544,64,()=>
            {
                string value=seedField.text;uint parsed;
                if(!string.IsNullOrWhiteSpace(value)&&!GameRng.TryParseSeed(value,out parsed))
                {
                    FillNewRunDetails07(details,SeedError16);
                    seedField.ActivateInputField();return;
                }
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
            StartCoroutine(NewRunPreview07(p,p.GetComponent<Art07PanelMotion>(),revealGroup,start.dice,generation));
        }

        /// <summary>
        /// v1.1.6 (W7d): the faces of every die of the chosen set, under the die in the tray, in two rows (1-3 above and 4-6
        /// below; V1.1.7 A2: 1-4 and 5-8 of an eight-sided die)
        /// (the shop's face tiles: pips in the face colour, a gold rim on gold faces, the texture written under a tile).
        /// </summary>
        private void DrawNewRunFaces116(RectTransform dialog,DieInstance[] dice)
        {
            var tray=NewRunTray114;float pitch=(tray.width-2*NewRunRim114)/dice.Length;
            const float gap=4;
            for(int i=0;i<dice.Length;i++)
            {
                int perRow=(dice[i].faces.Length+1)/2;float tile=Mathf.Min(34,Mathf.Floor((pitch-12-(perRow-1)*gap)/perRow));
                float w=perRow*tile+(perRow-1)*gap,h=2*tile+gap;
                float cx=tray.x+NewRunRim114+pitch*(i+.5f);
                var grid=UiKit.Rect(dialog,"NewRunFaces116_"+i,cx-w*.5f,tray.yMax+8,w,h);
                // A darker plate under the paper-coloured tiles so each face reads as a square on the paper.
                var plate=UiKit.Box(grid,"FacePlate116",-3,-3,w+6,h+6,Color.Lerp(UiKit.Paper,UiKit.Ink,.22f));plate.GetComponent<UnityEngine.UI.Image>().raycastTarget=false;
                for(int r=0;r<2;r++)
                {
                    var half=new DieInstance{dieId=dice[i].dieId,faces=dice[i].faces.Skip(perRow*r).Take(perRow).ToArray()};
                    var row=UiKit.Rect(grid,"Faces"+r,0,r*(tile+gap),w,tile);
                    FaceStrip14(row,half,0,0,tile,LabelOn11(dialog.Find("PaperBottom") as RectTransform,PaperMuted071),null,null,"Face116_",gap);
                }
            }
        }

        private void FillNewRunDetails07(RectTransform content,string error)
        {
            UiKit.Clear(content);float y=0;float width=content.sizeDelta.x>0?content.sizeDelta.x:526;
            AddNewRunText07(content,"SeedError",error,ref y,width,UiKit.Danger);
            // v1.1.6 (W7a): the main line's size through StageTable; the save's stage by its name ("无尽第 N 关" in endless mode).
            string rules=$"共 {StageTable.MainStageCount(Config)} 关（{StageTable.MainCycleCount(Config)} 章）。进度会自动保存。";
            string summary=ViewState==null?rules:
                $"开始会覆盖{StageLabel116(ViewState.stage.stageIndex)}的存档（{PlayerNumberFormat.Gold(ViewState.gold)} 金币）。关闭可保留";
            AddNewRunText07(content,"Overwrite",summary,ref y,width,UiKit.Ink);
            if(ViewState!=null)AddNewRunText07(content,"RulesSummary",rules,ref y,width,UiKit.Ink);
            var scroll=content.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            content.sizeDelta=new Vector2(content.sizeDelta.x,Mathf.Max(scroll.viewport.rect.height,y));
            scroll.StopMovement();
            scroll.verticalNormalizedPosition=1;content.anchoredPosition=Vector2.zero;
        }

        private static void AddNewRunText07(RectTransform parent,string id,string value,ref float y,float width,Color color)
        {
            var text=UiKit.Text(parent,id,value,0,y,width,64,20,color);
            if(string.IsNullOrEmpty(value)){text.gameObject.SetActive(false);return;}
            float height=Mathf.Ceil(text.GetPreferredValues(value,width,Mathf.Infinity).y)+8;
            text.rectTransform.sizeDelta=new Vector2(width,height);y+=height+12;
        }

        private IEnumerator NewRunPreview07(RectTransform panel,Art07PanelMotion motion,CanvasGroup reveal,DieInstance[] dice,int generation)
        {
            var tray=NewRunTray114;
            float pitch=(tray.width-2*NewRunRim114)/dice.Length;
            float targetHeight=.60f*(tray.height-2*NewRunRim114);
            var yaws=new float[]{-12,16,-6,12,-16};
            // An eight-sided die lies on a face with its numeral upright: the highest first, so the tray shows how far they go.
            Quaternion Pose(int i)=>table.ShapeOf117(dice[i]).Octahedral?table.RestingPose117(dice[i],dice[i].faces.Length-1-i%dice[i].faces.Length,yaws[i%yaws.Length]):Quaternion.Euler(0,yaws[i%yaws.Length],0);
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
