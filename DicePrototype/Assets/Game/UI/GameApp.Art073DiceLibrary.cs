using System;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DiceCraft
{
    // v0.73 dice library: the large die of the dice sheet keeps its pose, turns to a chosen face and
    // reports the face that looks at the player. Viewing never changes dice order, results or RNG.
    public sealed partial class GameApp
    {
        private const string WeightMarkHint114="右下角的小三角：这一面更容易掷出";
        private static readonly Quaternion SheetRest073=Quaternion.Euler(20,25,15);
        private DieInstance sheetDie073;
        private string sheetKey073;
        private Vector2 sheetCenter073;
        private Quaternion sheetRotation073=SheetRest073,sheetTurnFrom073,sheetTurnTo073;
        private float sheetTurn073=-1;
        private int[] sheetUnits073;
        private TextMeshProUGUI sheetFacing073;
        private int sheetFacingShown073=-2;
        /// <summary>Physical face (0 to 5, or 0 to 7) of the large dice-sheet die that currently looks at the player, or -1.</summary>
        public int SheetFacingFace073=>sheetDie073==null?-1:FacingOf073(sheetRotation073);
        public bool SheetTurning073=>sheetTurn073>=0;
        public Quaternion SheetRotation073=>sheetRotation073;

        private void BeginSheetDie073(DieInstance die,string key,Vector2 center,int[] probabilityUnits)
        {
            // Redrawing the same die (choosing a face, toggling the table) keeps the pose the player left.
            if(sheetKey073!=key){sheetRotation073=table.ShapeOf117(die).Octahedral?table.FaceToCamera073(die,0):SheetRest073;sheetTurn073=-1;}
            sheetDie073=die;sheetKey073=key;sheetCenter073=center;sheetUnits073=probabilityUnits;sheetFacingShown073=-2;
        }
        private void EndSheetDie073(){sheetDie073=null;sheetKey073=null;sheetTurn073=-1;sheetFacing073=null;}
        private int FacingOf073(Quaternion rotation)=>table.FacingFace117(sheetDie073,rotation);
        private void TurnSheetToFace073(string faceId)
        {
            sheetTurnTo073=table.FaceToCamera073(sheetDie073,DiceTable.FaceIndex(faceId));
            if(reduced||UiKit.ReducedMotion||instant07){sheetRotation073=sheetTurnTo073;sheetTurn073=-1;}
            else{sheetTurnFrom073=sheetRotation073;sheetTurn073=0;}
        }
        private void DragSheetDie073(PointerEventData e)
        {
            if(sheetDie073==null)return;
            var eye=table.viewCamera.transform;float k=Art073DieView.DragDegreesPerPixel*1080f/Mathf.Max(1,Screen.height);
            sheetRotation073=Quaternion.AngleAxis(-e.delta.x*k,eye.up)*Quaternion.AngleAxis(e.delta.y*k,eye.right)*sheetRotation073;sheetTurn073=-1;
            table.ShowPreview(sheetDie073,sheetCenter073,sheetRotation073,2.15f);UpdateSheetFacing073();
        }
        private void TickDiceSheet073()
        {
            if(!modal||!diceSheet07||sheetDie073==null||sheetTurn073<0)return;
            sheetTurn073+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(sheetTurn073/Art073DieView.TurnSeconds);
            sheetRotation073=Quaternion.Slerp(sheetTurnFrom073,sheetTurnTo073,t*t*(3-2*t));
            if(t>=1){sheetRotation073=sheetTurnTo073;sheetTurn073=-1;}
            table.ShowPreview(sheetDie073,sheetCenter073,sheetRotation073,2.15f);UpdateSheetFacing073();
        }
        private void UpdateSheetFacing073()
        {
            if(sheetFacing073==null||sheetDie073==null)return;
            int facing=FacingOf073(sheetRotation073);if(facing==sheetFacingShown073)return;sheetFacingShown073=facing;
            var face=sheetDie073.faces.First(f=>DiceTable.FaceIndex(f.faceId)==facing);int at=Array.IndexOf(sheetDie073.faces,face);
            // v1.1 (W09, text proposal 3): one decimal, the precision of the probability table.
            string chance=sheetUnits073!=null&&at>=0&&at<sheetUnits073.Length?"\n掷出概率 "+PlayerNumberFormat.Percent(sheetUnits073[at],10000):"";
            sheetFacing073.text="第 "+(facing+1)+" 面\n"+FaceSummary07(face)+(sheetDie073.isGlass?" · 玻璃骰":"")+chance;
            if(face.baseWeight>1) sheetFacing073.text+="\n"+WeightMarkHint114;
            var scroll=sheetFacing073.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            float height=FitHeight(sheetFacing073,scroll.viewport.rect.height);
            scroll.content.sizeDelta=new Vector2(scroll.content.sizeDelta.x,height);
            scroll.verticalNormalizedPosition=1;
        }
        /// <summary>
        /// One button per face in place of the flat face net. A press turns the real die to that face and,
        /// where a face can be chosen, chooses it. <paramref name="readOnly"/> is whole-die targeting.
        /// </summary>
        private void DrawFaceChips073(Transform parent,DieInstance die,string currentFace,string selectedFace,Action<string> select,bool readOnly)
        {
            UiKit.Text(parent,"FaceLegend",readOnly?"改造整颗骰子，不用选面":"点一面，骰子就转过去"+(string.IsNullOrEmpty(currentFace)?"":"；白点是这一手朝上的面"),848,108,600,40,UiKit.ReadableSize114(19.5f),UiKit.Muted);
            void FaceClicked(string id)
            {
                if(select!=null){select(id);return;}
                TurnSheetToFace073(id);
                if(reduced||UiKit.ReducedMotion||instant07)
                {
                    table.ShowPreview(sheetDie073,sheetCenter073,sheetRotation073,2.15f);
                    UpdateSheetFacing073();
                }
            }
            // Use the same actual face data, pip shapes, gold rims and texture captions as the shop.
            // V1.1.7 (A2): eight faces stand in the same row, a little smaller and closer; 60 units are 40 pixels in a small window.
            bool eight=die.faces.Length>6;float tile073=eight?60:64;
            var row=FaceStripRows117(parent,die,eight?854:876,154,tile073,UiKit.Muted,readOnly?null:(Action<string>)FaceClicked,selectedFace,"Face_",eight?16:32,null,null,die.faces.Length);
            if(!string.IsNullOrEmpty(currentFace))
            {
                var tile=row.Find("Face_"+currentFace);
                if(tile!=null)
                {
                    var back=UiKit.Box(tile,"CurrentFaceBack",tile073-15,2,14,14,UiKit.Ink).GetComponent<UnityEngine.UI.Image>();
                    back.sprite=UiKit.Template("ui_pip_dot");
                    var dot=UiKit.Box(tile,"CurrentFace",tile073-12,5,8,8,UiKit.Paper).GetComponent<UnityEngine.UI.Image>();
                    dot.sprite=back.sprite;
                }
            }
            const float insetHeight=132;
            UiKit.Inset(parent,"FacingInset073",848,248,600,insetHeight);
            var content=UiKit.Scroll(parent,"FacingSummary073",864,252,576,insetHeight-8,insetHeight-8);
            sheetFacing073=UiKit.Text(content,"FacingFace073","",4,0,550,insetHeight-8,22,UiKit.TextColor);sheetFacing073.lineSpacing=6;
            sheetFacingShown073=-2;UpdateSheetFacing073();
            int sides=die.faces.Length;
            UiKit.Text(parent,"FacingHint073",(EightSided117(die)?"八面骰 · ":"")+"相对的面："+string.Join("、",Enumerable.Range(1,sides/2).Select(n=>n+" 和 "+(sides+1-n))),848,386,600,40,UiKit.ReadableSize114(19.5f),UiKit.Muted);
            var legend=UiKit.FlatButton(parent,"StyleLegend073","骰子有哪几种",1248,432,200,60,ShowDiceStyleLegend073,!IsBusy);
            NoWrap11(legend.transform.Find("Label").GetComponent<TextMeshProUGUI>());
        }
        /// <summary>V1.1.7 (A2): whether a die is eight-sided. The rules answer.</summary>
        private bool EightSided117(DieInstance die)=>Config.KindOf(die.faces).id==GameConfig.EightSidedKindId;
        /// <summary>Stage screen: opens the dice library on the first die. Sixth cell of the item grid.</summary>
        private void DrawViewDiceButton073(float x,float y,float size)
        {
            bool any=ViewState.dice.Count>0;
            var button=UiKit.Button(main,"ViewDice","",x,y,size,size,()=>
            {
                var first=ViewState.dice.OrderBy(d=>d.createdSerial).FirstOrDefault();if(first!=null)ShowDie(first.dieId);
            },any&&!IsBusy);
            button.targetGraphic.color=any&&!IsBusy?UiKit.Blue:UiKit.PanelLight;
            var icon=UiKit.Box(button.transform,"ViewDiceIcon",(size-46)*.5f,4,46,46,any&&!IsBusy?Color.white:new Color(1,1,1,.5f)).GetComponent<UnityEngine.UI.Image>();
            icon.sprite=UiKit.Template("ui_icon_dice_view");icon.raycastTarget=false;icon.gameObject.SetActive(icon.sprite!=null);
            var label=button.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            label.text="查看骰子";label.fontSize=15;label.textWrappingMode=TextWrappingModes.NoWrap;
            label.rectTransform.anchoredPosition=new Vector2(2,-(size-36));label.rectTransform.sizeDelta=new Vector2(size-4,26);
            Art07AttachTooltip(button,"view-dice","查看骰子","看每颗骰子的每一面。","",null,content:"dice");
        }
    }
}
