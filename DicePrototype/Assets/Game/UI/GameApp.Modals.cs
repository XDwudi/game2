using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DiceCraft.Core;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        private bool diceSheet07,faceProbabilityExpanded07,saveErrorExpanded07;
        private string modalIdentity07;
        private Art07PanelMotion modalTail07;
        private readonly RectTransform[] windowScrimParts114 = new RectTransform[4];
        private RectTransform windowScrimParent114;
        private Rect? windowScrimOpening114;
        private float windowScrimOverscan114;

        private void WindowScrim114(RectTransform parent, Color tint, Rect? opening = null, float overscan = 0, string name = "Scrim")
        {
            windowScrimParent114 = parent;
            windowScrimOpening114 = opening;
            windowScrimOverscan114 = overscan;
            if (opening.HasValue)
            {
                windowScrimParts114[0] = UiKit.Box(parent, "ScrimTop", 0, 0, 0, 0, tint, true);
                windowScrimParts114[1] = UiKit.Box(parent, "ScrimBottom", 0, 0, 0, 0, tint, true);
                windowScrimParts114[2] = UiKit.Box(parent, "ScrimLeft", 0, 0, 0, 0, tint, true);
                windowScrimParts114[3] = UiKit.Box(parent, "ScrimRight", 0, 0, 0, 0, tint, true);
            }
            else windowScrimParts114[0] = UiKit.Box(parent, name, 0, 0, 0, 0, tint, true);
            FitWindowScrim114();
        }

        private void FitWindowScrim114()
        {
            if (!modal || windowScrimParent114 == null || windowScrimParts114[0] == null || !windowScrimParts114[0].gameObject.activeInHierarchy) return;
            // The interactive design stays inside the safe area. The dimmer extends to the physical window.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(windowScrimParent114, Vector2.zero, null, out var lowerLeft);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(windowScrimParent114, new Vector2(Screen.width, Screen.height), null, out var upperRight);
            float left = lowerLeft.x - windowScrimOverscan114, right = upperRight.x + windowScrimOverscan114;
            float top = -upperRight.y - windowScrimOverscan114, bottom = -lowerLeft.y + windowScrimOverscan114;
            void Fit(int index, float x0, float y0, float x1, float y1)
            {
                var part = windowScrimParts114[index];
                part.anchoredPosition = new Vector2(x0, -y0);
                part.sizeDelta = new Vector2(x1 - x0, y1 - y0);
            }
            if (!windowScrimOpening114.HasValue) { Fit(0, left, top, right, bottom); return; }
            var hole = windowScrimOpening114.Value;
            float xMin = Mathf.Clamp(hole.xMin, left, right), xMax = Mathf.Clamp(hole.xMax, left, right);
            float yMin = Mathf.Clamp(hole.yMin, top, bottom), yMax = Mathf.Clamp(hole.yMax, top, bottom);
            Fit(0, left, top, right, yMin);
            Fit(1, left, yMax, right, bottom);
            Fit(2, left, yMin, xMin, yMax);
            Fit(3, xMax, yMin, right, yMax);
        }
        private bool PrepareModalMotion07(string identity)
        {
            bool fresh=!modal||modalIdentity07!=identity;modalIdentity07=identity;
            if(modalTail07==null)
            {
                var go=new GameObject("ModalFadeTail07",typeof(RectTransform),typeof(CanvasGroup),typeof(Art07PanelMotion));
                var rect=(RectTransform)go.transform;rect.SetParent(canvas.transform,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(1920,1080);
                modalTail07=go.GetComponent<Art07PanelMotion>();go.GetComponent<CanvasGroup>().blocksRaycasts=false;go.GetComponent<CanvasGroup>().interactable=false;go.SetActive(false);
            }
            modalTail07.CancelTail();return fresh;
        }
        private void FadeModal07(RectTransform panel,bool fresh,float enter=.16f,float exit=.12f)
        {UiKit.Component<Art07PanelMotion>(panel.gameObject).Enter(enter,exit,fresh,reduced);}
        private RectTransform OpenModal(string title,bool dicePreview=false,string id=null)
        {
            bool fresh=PrepareModalMotion07(id??title);
            modal=true;UiKit.Clear(overlay);table.HidePreview();
            // Screen-space UI would otherwise occlude the main-camera preview aperture.
            main.gameObject.SetActive(!dicePreview);
            var scrim=new Color(.015f,.03f,.035f,.35f);
            RectTransform p;
            if(!dicePreview){WindowScrim114(overlay, scrim);p=UiKit.Box(overlay,"Dialog",160,145,1600,790,UiKit.Panel,true);}
            else
            {
                // Leave one aperture for a permanent-data preview rendered by the main camera.
                WindowScrim114(overlay, scrim, new Rect(1460, 660, 280, 220));
                p=UiKit.Rect(overlay,"Dialog",160,145,1600,790);
                UiKit.Box(p,"PanelTop",0,0,1600,515,UiKit.Panel,true);UiKit.Box(p,"PanelBottom",0,735,1600,55,UiKit.Panel,true);
                UiKit.Box(p,"PanelLeft",0,515,1300,220,UiKit.Panel,true);UiKit.Box(p,"PanelRight",1580,515,20,220,UiKit.Panel,true);
            }
            UiKit.Role(UiKit.Text(p,"DialogTitle",title,40,24,1390,62,37),TextRole.ScreenTitle);
            UiKit.Button(p,"CloseDialog","×",1490,24,70,60,CloseModal);
            bool error=id=="save-failure16"||id=="load-issue16",manual=id=="handbook16";
            FadeModal07(p,fresh,error?.12f:manual?.14f:.16f,error||manual||id=="pause16"?.10f:.12f);
            return p;
        }
        private void CloseModal()
        {
            if(DisplayPreferences!=null&&DisplayPreferences.IsPending){DisplayPreferences.Revert();return;}
            // The tail has only renderer meshes. Logical close, input, save and dice restoration stay synchronous.
            if(modal&&modalTail07!=null)
            {
                for(int i=0;i<overlay.childCount;i++)
                {
                    var panel=overlay.GetChild(i) as RectTransform;if(panel==null||panel.name!="Dialog"||!panel.gameObject.activeInHierarchy)continue;
                    var motion=panel.GetComponent<Art07PanelMotion>();modalTail07.CaptureExit(panel,motion!=null?motion.ExitDuration:.1f,reduced);break;
                }
            }
            bool restoreDice=diceSheet07||controllerOrderPanel||pageBack119!=null;diceSheet07=false;pageBack119=null;CancelControllerDrag();displayPanel=false;debugPanel=false;controllerOrderPanel=false;modal=false;modalIdentity07=null;detailDieId=null;handbookBack119=null;EndSheetDie073();table.HidePreview();main.gameObject.SetActive(true);UiKit.Clear(overlay);if(restoreDice)Refresh();else SyncLockedGripsAfterModal07();
        }
        private void SaveFailure()
        {
            var p=Art07Modal("本次结果尚未保存",480,180,960,720,"save-failure16");
            var list=UiKit.Scroll(p,"SaveFailureDetails",24,100,912,392,392);float y=0;
            ModalSection16(list,p,"Message","可以采取的操作","这一步还未保存。请检查磁盘空间和写入权限。重试保留这次结果，放弃则回到上次存档",ref y,880);
            if(saveErrorExpanded07)ModalSection16(list,p,"Error","保存错误",notice,ref y,880);list.sizeDelta=new Vector2(list.sizeDelta.x,y+16);
            CenterButtonLabel16(UiKit.Button(p,"ExpandSaveError",saveErrorExpanded07?"收起错误详情":"展开错误详情",24,508,448,60,()=>{saveErrorExpanded07=!saveErrorExpanded07;SaveFailure();}));
            CenterButtonLabel16(UiKit.Button(p,"CopySaveError","复制错误详情",488,508,448,60,()=>{GUIUtility.systemCopyBuffer=notice??"";}));
            Primary16(p,"RetrySave","重试保存",24,580,912,60,()=>
            {
                if(!Session.HasPendingSave)return;
                var r=Session.RetrySave();
                if(r.accepted)
                {
                    if(r.receipt!=null)
                    {
                        PrepareTransactionVisual07(r.receipt.command);
                        PrepareSettlementBackdrop07(r.receipt.command);ResolveSettlementBackdrop07(r.receipt.command,r);
                    }
                    CloseModal();if(r.receipt!=null)PresentCommitted(r.receipt.command,r);else Refresh();
                }
                else{notice=r.error;SaveFailure();}
            });
            UiKit.Button(p,"AbandonPendingSave","放弃这一步，回到上次保存",24,648,912,60,()=>
            {
                if(!Session.HasPendingSave)return;
                var r=Session.AbandonPendingSave();
                if(!r.accepted){notice=r.error;SaveFailure();return;}
                DiscardPreparedDiceInteraction07();CloseModal();notice="已回到上次存档";Refresh();
            });
        }
        private void ShowLoadIssue07(string detail,bool recoveredBackup)
        { DrawLoadIssue07(detail,recoveredBackup); }
        private void LegacyPause()
        {
            if(IsBusy)SkipVisual();
            displayPanel=false;debugPanel=false;controllerOrderPanel=false;
            var p=OpenModal("暂停与设置");
            UiKit.Text(p,"Info","规则结果已自动保存。暂停、快动画或跳过表现不会重新投掷。",40,100,1500,65,25,UiKit.Muted);
            UiKit.Button(p,"Fast","快动画："+(fast?"开":"关"),40,180,720,58,()=>{fast=!fast;PlayerPrefs.SetInt("fast",fast?1:0);Pause();});
            UiKit.Button(p,"Reduced","减少动态："+(reduced?"开":"关"),820,180,720,58,()=>{reduced=!reduced;PlayerPrefs.SetInt("reduced",reduced?1:0);Pause();});
            UiKit.Text(p,"VolumeLabel","音量",40,265,1500,40,25);
            var sliderRoot=UiKit.Box(p,"Volume",40,315,1500,28,UiKit.PanelLight,true);
            var slider=UiKit.Component<UnityEngine.UI.Slider>(sliderRoot.gameObject);slider.onValueChanged.RemoveAllListeners();slider.fillRect=null;slider.minValue=0;slider.maxValue=1;slider.value=volume;
            var fill=UiKit.Box(sliderRoot,"Fill",0,0,1500,28,UiKit.Gold);fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;fill.offsetMin=fill.offsetMax=Vector2.zero;slider.fillRect=fill;
            slider.onValueChanged.AddListener(v=>{volume=v;audioSource.volume=v;PlayerPrefs.SetFloat("volume",v);});
            UiKit.Button(p,"Resume","返回游戏",40,625,720,60,CloseModal,true,true);
            UiKit.Button(p,"MainMenu","保存并返回主菜单",820,625,720,60,ReturnMenu);
            UiKit.Button(p,"DisplaySettings","显示与分辨率",40,380,720,58,ShowDisplaySettings);
            UiKit.Button(p,"PauseHandbook","手册 [H]",820,380,720,58,ShowHandbook,ViewState!=null&&!Session.HasPendingSave);
            if(DebugAccess117.Available)DebugAccess(p);
            UiKit.Text(p,"SavePath","存档："+saves.SavePath,40,690,1500,60,18,UiKit.Muted);
        }
        private void ShowDie(string id)
        {
            if(IsBusy)return;
            DrawDiceSheet07(id,null,null,1);
        }
        private RectTransform OpenDiceSheet07(string title)
        {
            bool fresh=PrepareModalMotion07("dice-sheet");
            sheetDie073=null;sheetFacing073=null;
            modal=true;diceSheet07=true;UiKit.Clear(overlay);table.HidePreview();table.Hide();main.gameObject.SetActive(false);
            // The real 3D preview uses an aperture; opaque screen-space panels cover all other areas.
            var scrim=new Color(.015f,.03f,.035f,.35f);
            WindowScrim114(overlay, scrim, new Rect(576, 208, 456, 400));
            var p=UiKit.Rect(overlay,"Dialog",208,96,1504,888);
            UiKit.Box(p,"PanelTop",0,0,1504,112,UiKit.Panel,true);UiKit.Box(p,"PanelBottom",0,512,1504,376,UiKit.Panel,true);
            UiKit.Box(p,"PanelLeft",0,112,368,400,UiKit.Panel,true);UiKit.Box(p,"PanelRight",824,112,680,400,UiKit.Panel,true);
            UiKit.Outline(p,"Frame",0,0,1504,888,UiKit.Paper,3);
            UiKit.Role(UiKit.Text(p,"DialogTitle",title,24,16,1360,56,32,UiKit.Paper),TextRole.ScreenTitle);
            UiKit.Button(p,"CloseDialog","×",1416,12,64,64,CloseModal);
            FadeModal07(p,fresh,.16f,.10f);
            // A stationary veil reveals the world-space preview through the stationary aperture.
            // Moving/fading the whole aperture would expose a misaligned die outside its opening.
            var veil=UiKit.Box(overlay,"PreviewReveal07",576,208,456,400,UiKit.Panel,false);
            var veilGroup=UiKit.Component<CanvasGroup>(veil.gameObject);
            p.GetComponent<Art07PanelMotion>().SetPreviewReveal(veilGroup,.06f,.10f,fresh,reduced);
            return p;
        }
        private void DrawDiceSheet07(string selectedDie,ShopOffer offer,string selectedFace,float scrollPosition)
        {
            var candidates=ViewState.dice.Where(d=>offer==null||d.lifetime=="permanent").ToArray();
            var die=candidates.FirstOrDefault(d=>d.dieId==selectedDie);
            bool whole=offer!=null&&(offer.contentId=="U05"||offer.contentId=="O04");
            var p=OpenDiceSheet07(offer==null?"你的骰子":NameOf(offer.contentId)+(whole?" · 选择一颗骰子":" · 选择要改造的面"));detailDieId=selectedDie;
            if(offer!=null)UiKit.Text(p,"Source",(string.IsNullOrEmpty(offer.groupId)?Session.GetOfferPrice(offer)+" 金币":"免费改造")+" · "+(whole?"改整颗骰子":"只改选中的这一面"),24,76,1424,34,19.5f,UiKit.Muted);
            var targets=UiKit.Scroll(p,"ShopTargetList",24,120,320,640,Math.Max(640,candidates.Length*104));
            var scroll=targets.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            for(int i=0;i<candidates.Length;i++)
            {
                var d=candidates[i];string id=d.dieId;
                var button=UiKit.Button(targets,"Target_"+id,"",0,i*104,296,96,()=>DrawDiceSheet07(id,offer,null,scroll.verticalNormalizedPosition),true,id==selectedDie);
                // v0.73: the list shows the real die (drag turns it, a click picks it), not one flat face.
                DieView073(button.transform,"DieThumbnail","sheet-"+id,d,6,4,84,82,.56f,true,false,()=>DrawDiceSheet07(id,offer,null,scroll.verticalNormalizedPosition),null,scroll.viewport);
                UiKit.Text(button.transform,"Identity",DieName11(id)+(EightSided117(d)?" · 八面骰":""),98,6,194,40,21,UiKit.Ink);
                UiKit.Text(button.transform,"Lifetime",(d.lifetime=="permanent"?"永久":"临时（本关）")+(d.isGlass?" · 玻璃":""),98,48,186,40,UiKit.ReadableSize114(18),id==selectedDie?UiKit.Ink:PaperMuted071);
            }
            scroll.verticalNormalizedPosition=scrollPosition;
            // v1.1 (W09): no face ids; the opposite faces are already listed under the face buttons.
            UiKit.Text(p,"DieCount","共 "+ViewState.dice.Count+" 颗"+(ViewState.dice.All(d=>d.lifetime=="permanent")?"":"，其中临时 "+ViewState.dice.Count(d=>d.lifetime!="permanent")+" 颗"),24,772,336,96,UiKit.ReadableSize114(18),UiKit.Muted);
            if(die==null)
            {
                UiKit.Text(p,"TargetHelp","先在左边选一颗骰子。\n选择和取消都不花钱。",400,192,400,160,27,UiKit.Paper);
                UiKit.Button(p,"ConfirmPurchase","请选择目标",1000,800,456,64,null,false);return;
            }
            var current=ViewState.hand?.currentResults.FirstOrDefault(r=>r.dieId==die.dieId);
            bool rolled=current!=null&&current.hasRolled;
            var before=offer==null?Session.ProbabilityUnits(die.dieId):FaceProbability(die);
            var afterDie=die.Clone();int highest=Config.MaxPip(die);
            if(offer!=null&&whole&&offer.contentId=="U05")afterDie.isGlass=true;
            var afterFace=afterDie.faces.FirstOrDefault(f=>f.faceId==selectedFace);
            if(offer!=null&&afterFace!=null)
            {
                switch(offer.contentId)
                {
                    case "U01":afterFace.texture="smooth";break;case "U02":afterFace.texture="rough";break;
                    case "U03":afterFace.baseColor="red";break;case "U04":afterFace.baseColor="blue";break;case "U06":afterFace.isGold=true;afterFace.baseWeight=Math.Min(Config.maxFaceWeight,afterFace.baseWeight+Config.gildedFaceWeightDelta);break; // p1.1.1: a newly gilded face gains weight
                    // p1.0.0: carve, plane, weight and mirror are deterministic, so they can be previewed.
                    case "U08":afterFace.permanentPip=Math.Min(highest,afterFace.permanentPip+1);break;case "U09":afterFace.permanentPip=Math.Max(Config.minPipValue,afterFace.permanentPip-1);break;
                    case "U10":afterFace.baseWeight=Math.Min(Config.maxFaceWeight,afterFace.baseWeight+1);break;
                    case "U11":{var opposite=afterDie.faces.First(f=>f.faceId==Config.Opposite(afterFace.faceId));opposite.permanentPip=afterFace.permanentPip;opposite.baseColor=afterFace.baseColor;break;}
                    // U07 has no deterministic candidate: never consume RNG in an inspection screen.
                }
            }
            var after=offer==null?before:FaceProbability(afterDie);
            // v0.73: choosing a face turns the real die to it; the flat cross of face tiles is gone.
            Action<string> select=face=>{TurnSheetToFace073(face);DrawDiceSheet07(die.dieId,offer,face,scroll.verticalNormalizedPosition);};
            BeginSheetDie073(die,(offer?.offerId??"view")+"|"+die.dieId,new Vector2(804,408),before);
            DrawFaceChips073(p,die,rolled?current.currentFaceId:null,selectedFace,select,whole);
            table.ShowPreview(die,sheetCenter073,sheetRotation073,2.15f);
            var hit=UiKit.Component<DiePointer>(UiKit.Box(p,"RotatePreview",368,112,456,400,Color.clear,true).gameObject);
            hit.dragStart=null;hit.dragEnd=null;hit.dragged=DragSheetDie073;
            hit.clicked=whole?(Action<UnityEngine.EventSystems.PointerEventData>)null:e=>{if(table.TryPickPreviewFace073(e.position,out int picked))select(die.faces.First(f=>DiceTable.FaceIndex(f.faceId)==picked).faceId);};
            if(whole)UiKit.Outline(p,"WholeDieTarget",370,114,452,396,UiKit.Gold,3);
            UiKit.Text(p,"PreviewHint",whole||offer==null?"拖动可以转骰子":"拖动可以转骰子，点一面选中它",368,520,456,40,20,UiKit.Muted,TextAlignmentOptions.Center);
            var layers=UiKit.Scroll(p,"DieLayers",368,568,456,208,208);float ly=0;
            var snapshot=Session.PreviewSelectionSnapshot();var score=Session.PreviewSelectionRange()?.minimum;
            int at=snapshot==null?-1:Array.FindIndex(snapshot.dice,d=>d.dieId==die.dieId);
            bool scoring=at>=0&&score!=null;
            string layersText=rolled?DiceLayers16(die.faces.First(f=>f.faceId==current.currentFaceId),
                current.currentPip,current.currentColor,scoring?(int?)score.effectivePips[at]:null,
                scoring?score.effectiveColors[at]:null):"还没掷";
            var chosen=die.faces.FirstOrDefault(f=>f.faceId==selectedFace);
            if(offer!=null)
            {
                string change=offer.contentId=="U07"&&chosen!=null?"改造后这一面随机变成 "+string.Join("、",Enumerable.Range(Config.minPipValue,highest-Config.minPipValue+1).Where(n=>n!=chosen.permanentPip))+" 之一（颜色、纹理、黄金不变）。":
                    whole?offer.contentId=="O04"?"删除这颗骰子（连同改造），提交栏格数不变。至少要留 1 颗。":"整颗变成玻璃骰（计分 ×"+Config.glassContributionMultiplier+"）。"+GlassRiskText111+"；留在骰池里不会碎。":
                    afterFace==null?"请在右边选一个面。":offer.contentId=="U11"?"对面（"+FaceName11(Config.Opposite(chosen.faceId))+"）现在："+FaceSummary07(die.faces.First(f=>f.faceId==Config.Opposite(chosen.faceId)))+"\n改造后："+FaceSummary07(afterDie.faces.First(f=>f.faceId==Config.Opposite(chosen.faceId))):"现在："+FaceSummary07(chosen)+"\n改造后："+FaceSummary07(afterFace);
                Art07DetailSection(layers,"PurchasePreview","改造预览",change,ref ly,424);
            }
            if(offer==null)Art07DetailSection(layers,"Layers","这一手的点数",layersText,ref ly,424);
            // V1.1.8: on the page of your dice the face turned to is told beside the face buttons already.
            if(chosen!=null&&offer!=null)Art07DetailSection(layers,"SelectedFace",FaceName11(chosen.faceId),FaceSummary07(chosen)+(die.isGlass?" · 玻璃":""),ref ly,424);
            if(offer==null)
            {
                var odds=new List<string>();
                if(die.faces.Any(f=>f.baseWeight!=die.faces[0].baseWeight))odds.Add("骰面的权重");
                if(die.faces.Any(f=>f.texture=="smooth"||f.texture=="rough"))odds.Add("光滑或粗糙的面");
                if(ViewState.hand?.largeBuff==true&&die.faces.Any(f=>f.permanentPip==highest))odds.Add(NameOf("I04"));
                if(ViewState.hand?.smallBuff==true&&die.faces.Any(f=>f.permanentPip==Config.minPipValue))odds.Add(NameOf("I05"));
                int bias=ViewSources.Count(c=>c.abilityId=="C34")-ViewSources.Count(c=>c.abilityId=="C35");
                if(bias!=0)
                {
                    string source=bias>0?"C34":"C35";var biasedPips=Config.Controller(source).parameters.targetPips;
                    if(die.faces.Any(f=>biasedPips.Contains(f.permanentPip))&&die.faces.Any(f=>!biasedPips.Contains(f.permanentPip)))odds.Add(NameOf(source));
                }
                // V1.1.8: named only when something makes the faces unequal.
                if(odds.Count>0)Art07DetailSection(layers,"ProbabilitySources","影响概率的有",string.Join("、",odds)+"。右边的概率已经算上。",ref ly,424);
                var valueSources=new List<string>();
                if(rolled&&current.remoteOverride)valueSources.Add("遥控骰子指定了点数（骰面本身不变）");
                if(scoring)
                {
                    // v1.1.2 (RULES_DELTA 4.8, W7 U9): PipFlip turns the face-up pip over before any card changes it.
                    bool flip=ControllerRules.ModifierHas(Config,snapshot.modifierId,"PipFlip");int read=flip?FlippedPip112(current):current.currentPip;
                    if(flip)valueSources.Add(NameOf(snapshot.modifierId)+"：按 "+read+" 计（骰面不变）");
                    if(score.effectivePips[at]!=read&&ViewSources.Any(source=>source.abilityId=="C12"))valueSources.Add(NameOf("C12")+"："+ShortText11("C12"));
                    string intermediate=current.currentColor;
                    if(at==Config.Controller("C03").parameters.index && intermediate!="red" && ViewSources.Any(source=>source.abilityId=="C03"))
                    {
                        valueSources.Add(NameOf("C03")+"："+ShortText11("C03"));
                        intermediate="red";
                    }
                    if(snapshot.redWave && intermediate!="red")valueSources.Add(NameOf("I01")+"："+ShortText11("I01"));
                    if(snapshot.blueWave && intermediate!="blue")valueSources.Add(NameOf("I10")+"："+ShortText11("I10"));
                    var trace=ScoreExplanation.Build(snapshot,score,Config);
                    Art07DetailSection(layers,"EffectiveSources","计分来源",string.Join("\n",trace.dice[at].steps.Select(step=>ScoreStepText(step,snapshot))),ref ly,424);
                }
                if(valueSources.Count>0)Art07DetailSection(layers,"ValueSources","这次被改动",string.Join("\n",valueSources),ref ly,424);
            }
            layers.sizeDelta=new Vector2(layers.sizeDelta.x,ly+12);
            UiKit.Button(p,"ProbabilityGroups",ProbabilityGroupLabel117(die),848,504,600,60,()=>{faceProbabilityExpanded07=!faceProbabilityExpanded07;DrawDiceSheet07(die.dieId,offer,selectedFace,scroll.verticalNormalizedPosition);});
            DrawProbability07(p,die,afterDie,before,after,offer!=null&&selectedFace!=null&&offer.contentId!="U07");
            if(offer==null)UiKit.Button(p,"DoneDiceDetail","关闭",848,800,600,64,CloseModal);
            else
            {
                bool targetReady=whole||selectedFace!=null;
                string error=targetReady?PlayerShopReason16(Session.PurchaseError(offer.offerId,die.dieId,whole?null:selectedFace),offer,die.dieId,whole?null:selectedFace):"请选一个面。";
                bool same=targetReady&&offer.category=="die_upgrade"&&!Session.IsUpgradeTargetLegal(offer.contentId,die.dieId,whole?null:selectedFace);
                string label=same?"这个目标不能再改造":!targetReady?"请选一个面。":offer.contentId=="O04"?"花 "+Session.GetOfferPrice(offer)+" 金币删除":!string.IsNullOrEmpty(offer.groupId)?"免费改造":"花 "+Session.GetOfferPrice(offer)+" 金币改造";
                var reason=UiKit.Scroll(p,"TargetPurchaseReason",368,792,456,72,72);
                var reasonText=UiKit.Text(reason,"PurchaseUnavailable",error??"金币 "+PlayerNumberFormat.Gold(ViewState.gold)+" → "+PlayerNumberFormat.Integer((System.Numerics.BigInteger)ViewState.gold-Session.GetOfferPrice(offer),PlayerNumberFormat.Unlimited),0,0,420,64,19,CueOn11(p.Find("PanelBottom") as RectTransform,error==null?UiKit.Muted:UiKit.Gold)); // the sheet itself has no surface: it is built of panels round the preview
                reason.sizeDelta=new Vector2(reason.sizeDelta.x,FitHeight(reasonText,64));
                UiKit.ActionButton(p,"ConfirmPurchase",label,848,800,600,64,()=>{CloseModal();Send(new SessionCommand{kind=CommandKind.Buy,offerId=offer.offerId,targetDieId=die.dieId,targetFaceId=whole?null:selectedFace});},UiKit.Gold,error==null&&!IsBusy);
                if(offer.contentId=="O04")UiKit.Outline(p,"RemoveDieWarning",848,800,600,64,UiKit.Red,3);
            }
        }
        private void ShowNewDieOffer07(ShopOffer offer)
        {
            var die=offer.die;bool gift=!string.IsNullOrEmpty(offer.groupId);var p=OpenDiceSheet07(gift?"领取骰子":"购买骰子");
            // v1.1.3 (RULES_DELTA 4): with the permanent dice full the die replaces one of yours (chosen on the table).
            bool replaces=NewDieReplaces113(offer);int owned=ViewState.dice.Count(d=>d.lifetime=="permanent");
            // The limit reached: the permanent dice, or (a restored state with temporary dice) all dice.
            int limit=owned>=Config.maxPermanentDice?Config.maxPermanentDice:Config.maxActiveDice;
            UiKit.Text(p,"Source",replaces?"骰子已满 "+limit+" 颗："+(gift?"领取":"买下")+"时选一颗替换，换下的骰子不退金币":(gift?"领取后：":"买下后：")+"骰子 "+owned+" → "+(owned+1)+" 颗（提交栏仍是 "+Session.EffectiveCapacity+" 格）",24,76,1424,34,19.5f,UiKit.Muted);
            var attributes=UiKit.Scroll(p,"CandidateFaces",24,120,320,640,640);float y=0;
            // V1.1.9 (C): a face a row, drawn, with what it is beside it.
            var sheetGround=p.Find("PanelBottom").GetComponent<UnityEngine.UI.Image>(); // the sheet is built of panels round the preview
            foreach(var face in die.faces)
            {
                const float tile=52;float em=UiKit.ReadableSize114(22,16),small=UiKit.ReadableSize114(19.5f,16),wide=302-tile-18;SmallFace117(attributes,face,"CandidateFace119_"+face.faceId,2,y+2,tile,LabelOn11(sheetGround,UiKit.Ink));
                var words=UiKit.Text(attributes,face.faceId+"Body",FaceSummary07(face),tile+18,y,wide,1,em,LabelOn11(sheetGround,UiKit.TextColor));float h=FitHeight(words,1);
                NoWrap11(UiKit.Text(attributes,face.faceId+"Title",FaceName11(face.faceId),tile+18,y+h,wide,Line11(small),small,LabelOn11(sheetGround,UiKit.Muted)));
                y+=Mathf.Max(tile+4,h+Line11(small))+12;
            }
            if(offer.priceReasons!=null&&offer.priceReasons.Length>0)Art07DetailSection(attributes,"PriceReasons","价格构成",string.Join(" · ",offer.priceReasons),ref y,288);
            attributes.sizeDelta=new Vector2(attributes.sizeDelta.x,y+16);
            BeginSheetDie073(die,"candidate|"+offer.offerId,new Vector2(804,408),FaceProbability(die));
            DrawFaceChips073(p,die,null,null,null,false);DrawProbability07(p,die,die,FaceProbability(die),FaceProbability(die),false);
            UiKit.Button(p,"ProbabilityGroups",ProbabilityGroupLabel117(die),848,504,600,60,()=>{faceProbabilityExpanded07=!faceProbabilityExpanded07;ShowNewDieOffer07(offer);});
            table.ShowPreview(die,sheetCenter073,sheetRotation073,2.15f);
            var hit=UiKit.Component<DiePointer>(UiKit.Box(p,"RotatePreview",368,112,456,400,Color.clear,true).gameObject);
            hit.clicked=null;hit.dragStart=null;hit.dragEnd=null;hit.dragged=DragSheetDie073;
            var notice=UiKit.Text(p,"CandidateNotice","拖动旋转查看"+CountWords14[die.faces.Length]+"个面",368,528,456,208,23,UiKit.Muted);
            if(!gift)
            {
                // Keep the gesture hint at its original coordinates. Normal shop candidates additionally
                // explain O03; reward dice have a different source and keep their own acquisition flow.
                float hintHeight=FitHeight(notice,0);
                float viewHeight=208-hintHeight-8;
                var content=UiKit.Scroll(p,"CandidateRulesScroll",368,528+hintHeight+8,456,viewHeight,viewHeight);
                float rulesHeight=IconLines119(content,"CandidateRules","Rules",PlayerRules11("O03").Split('\n'),0,0,428,20,sheetGround,null,false);
                content.sizeDelta=new Vector2(content.sizeDelta.x,Mathf.Max(viewHeight,rulesHeight));
            }
            string error=replaces?null:PlayerShopReason16(Session.PurchaseError(offer.offerId),offer);int price=Session.GetOfferPrice(offer);
            var reason=UiKit.Scroll(p,"CandidatePurchaseReason",368,760,456,104,104);
            var reasonText=UiKit.Text(reason,"PurchaseUnavailable",error??(gift?"免费领取":"金币 "+PlayerNumberFormat.Gold(ViewState.gold)+" → "+PlayerNumberFormat.Integer((System.Numerics.BigInteger)ViewState.gold-price,PlayerNumberFormat.Unlimited)),0,0,424,100,21,CueOn11(sheetGround,error==null?UiKit.Gold:UiKit.Muted));reason.sizeDelta=new Vector2(reason.sizeDelta.x,FitHeight(reasonText,100));
            bool afford=gift||price<=ViewState.gold;
            if(replaces)
            {
                // Full: the one way is to choose the die it replaces (the face-pick flow's whole-die step).
                UiKit.ActionButton(p,"ConfirmPurchase","选一颗骰子替换",848,800,600,64,()=>BeginFacePick14(offer),UiKit.Gold,afford&&!IsBusy&&!Session.HasPendingSave);
                return;
            }
            // Room left: 加入 is the main button; 换掉一颗 (for a smaller build) opens the same whole-die pick.
            UiKit.Button(p,"ReplaceInstead113","换掉一颗",848,800,220,64,()=>BeginFacePick14(offer),error==null&&!IsBusy&&!Session.HasPendingSave);
            UiKit.ActionButton(p,"ConfirmPurchase",gift?"免费领取":"花 "+price+" 金币购买",1080,800,368,64,()=>{CloseModal();Send(new SessionCommand{kind=CommandKind.Buy,offerId=offer.offerId});},UiKit.Gold,error==null&&!IsBusy);
        }
        // v1.1 (W09): the colour name only; the English initials R/B are gone (colour-assist symbols stay on the dice).
        private static string ColorName07(string color)=>color=="red"?"红":"蓝";
        private static string FaceSummary07(FaceState f)=>f.permanentPip+" 点 · "+ColorName07(f.baseColor)+(f.texture=="smooth"?" · 光滑":f.texture=="rough"?" · 粗糙":"")+(f.isGold?" · 黄金面":"")+(f.baseWeight>1?" · 权重 "+f.baseWeight:"")+(f.cultivated?" · 被养成卡改写过":""); // p1.1.1 (RULES_DELTA 6): the faces a cultivation card really rewrote are marked
        private string ProbabilityGroupLabel117(DieInstance die)=>faceProbabilityExpanded07?"把点数相同的面合起来看":"把"+CountWords14[die.faces.Length]+"个面分开看";
        private void DrawProbability07(Transform parent,DieInstance die,DieInstance afterDie,int[] before,int[] after,bool comparison)
        {
            // Six single-line rows stay fully visible at either probability grouping; the eight of an eight-sided die stand in
            // two columns of four, so they do too (V1.1.7 A2).
            bool columns=die.faces.Length>6;float rowHeight=columns?46:32,width=columns?268:568,nameW=columns?76:120;
            var list=UiKit.Scroll(parent,"FaceProbabilities",848,576,600,200,(columns?4:6)*rowHeight);int row=0;
            Action<string,int,int> entry=(label,oldUnits,newUnits)=>
            {
                float x=columns?row/4*(width+32):0,y=(columns?row%4:row)*rowHeight;row++;
                var name=UiKit.Text(list,"ProbabilityLabel"+row,label,x,y,nameW,rowHeight,UiKit.ReadableSize114(19),UiKit.Paper);
                // v1.1 (W09, text proposal 3): probabilities with one decimal, the same precision everywhere.
                string value=PlayerNumberFormat.Percent(oldUnits,10000)+(comparison?" → "+PlayerNumberFormat.Percent(newUnits,10000):"");
                var number=UiKit.Text(list,"ProbabilityValue"+row,value,x+nameW+4,y,width-nameW-4,rowHeight,UiKit.ReadableSize114(19,19),UiKit.Paper,TextAlignmentOptions.TopRight);
                // Centre the actual ink above the track so a fractional pixel cannot
                // put the bar through the decimal point or the bottom of a digit.
                CenterLabelInk24(name,y+1,y+26);
                CenterLabelInk24(number,y+1,y+26);
                UiKit.Box(list,"EmptyBar"+row,x,y+27,width,4,UiKit.Ink);
                UiKit.Box(list,"ProbabilityBar"+row,x,y+27,width*newUnits/Config.probabilityUnits,4,UiKit.Teal);
            };
            if(faceProbabilityExpanded07)for(int i=0;i<die.faces.Length;i++)entry(FaceName11(die.faces[i].faceId),before[i],after[i]);
            else for(int n=1;n<=Config.MaxPip(die);n++)entry(n+" 点",die.faces.Select((f,i)=>f.permanentPip==n?before[i]:0).Sum(),afterDie.faces.Select((f,i)=>f.permanentPip==n?after[i]:0).Sum());
            list.sizeDelta=new Vector2(list.sizeDelta.x,(columns?4:row)*rowHeight);
        }
        private void ShowBreakdownComplete07(SubmissionSnapshot snapshot,ScoreBreakdown b)
        {
            if(snapshot==null||b==null)return;
            var p=OpenModal("逐步明细");
            bool historical=ViewState.lastSubmission!=null&&snapshot.handId==ViewState.lastSubmission.snapshot.handId;
            if(historical&&HasCommittedPresentationDetails07(snapshot.handId))UiKit.Button(p,"ReplayReceipt","重播动画",1130,24,320,58,()=>{CloseModal();ReplayLastPresentation07();},!IsBusy);
            if(historical&&HasCommittedPresentationDetails07(snapshot.handId))UiKit.Button(p,"ReceiptEffectsDetails","计分记录",760,24,350,60,ShowCommittedPresentationDetails07,!IsBusy);
            string effects=ScoreEffects16(snapshot,historical);
            var trace=ScoreExplanation.Build(snapshot,b,Config);
            float diceHeight=trace.dice.Sum(d=>86+d.steps.Length*34);
            float globalHeight=58+trace.global.Length*46;
            var list=UiKit.Scroll(p,"ScoreDetail",40,110,1500,560,Math.Max(620,110+diceHeight+globalHeight+280));
            var formula=UiKit.Text(list,"Formula",ScoreFormula07(b),12,6,1440,80,29,UiKit.Gold);FitExact116(formula,ScoreFormula07(b,true)); // v1.1.6 (W7d, Q12)
            float cursor=6+FitHeight(formula,80)+20;
            for(int i=0;i<snapshot.dice.Length;i++)
            {
                var d=snapshot.dice[i];var f=d.permanentFacesCopy.First(x=>x.faceId==d.faceId);
                // v1.1 (W09): "骰子 1 的第 3 面" instead of D001/F03; colours without the R/B letters.
                var dieLine=UiKit.Text(list,"DieLine"+i,$"{i+1}. {DieFaceName11(d.dieId,d.faceId)}  {DiceLayers16(f,d.currentPip,d.currentColor,b.effectivePips[i],b.effectiveColors[i])}\n{SidesWord117(d.permanentFacesCopy.Length)}合计 {d.permanentSixFaceSum}  ·  {ScoreContribution16(b,i)}",12,cursor,1440,70,25);
                // Both source lines use the current font's real preferred height, including accessibility scaling.
                cursor+=FitHeight(dieLine,70)+2;
                for(int j=0;j<trace.dice[i].steps.Length;j++)
                {
                    var line=UiKit.Text(list,"DieStep"+i+"_"+j,ScoreStepText(trace.dice[i].steps[j],snapshot,b),40,cursor,1410,33,23,UiKit.Muted);FitExact116(line,ScoreStepText(trace.dice[i].steps[j],snapshot,b,true));cursor+=FitHeight(line,33)+4;
                }
                cursor+=14;
            }
            var globalTitle=UiKit.Text(list,"GlobalTitle","整手计算",12,cursor,1440,48,28,UiKit.Gold);cursor+=FitHeight(globalTitle,48)+10;
            for(int i=0;i<trace.global.Length;i++)
            {
                var line=UiKit.Text(list,"GlobalStep"+i,ScoreStepText(trace.global[i],snapshot,b),12,cursor,1440,43,25);FitExact116(line,ScoreStepText(trace.global[i],snapshot,b,true));cursor+=FitHeight(line,43)+5;
                // v1.1.1 (RULES_DELTA 13): the bonus line opened into its sources.
                if(trace.global[i].kind!="additive"||trace.global[i].entries==null)continue;
                for(int j=0;j<trace.global[i].entries.Length;j++)
                {
                    var entry=trace.global[i].entries[j];
                    var sub=UiKit.Text(list,"GlobalStep"+i+"Bonus"+j,BonusSource111(entry,snapshot)+"：加成 "+Bonus111(entry.amount100),40,cursor,1410,33,23,UiKit.Muted);cursor+=FitHeight(sub,33)+4;
                }
            }
            string triggered=TriggeredCards116(b);
            var footer=UiKit.Text(list,"Triggered",triggered+"\n复制、染色等永久效果在计分后才发生，不影响这一手的分数。"+(effects.Length>0?(historical?"\n\n计分后发生了：\n":"\n\n提交后会发生：\n")+effects:""),12,cursor+12,1440,260,25,UiKit.Teal);
            list.sizeDelta=new Vector2(list.sizeDelta.x,Math.Max(620,cursor+FitHeight(footer,260)+36));
            UiKit.Button(p,"ScoreDrawerBack","返回",40,700,500,60,()=>ShowBreakdown(snapshot,b));
            // v1.1 (W09): the copied formula is the decimal readout ("≈" where rounded), so the label no longer says "精确".
            UiKit.Button(p,"CopyExactScore","复制公式",1040,700,500,60,()=>
            {
                GUIUtility.systemCopyBuffer=formula.text;
                var label=p.Find("CopyExactScore")?.GetComponentInChildren<TextMeshProUGUI>();if(label!=null)label.text="已复制";
            });
        }
        private static float FitHeight(TextMeshProUGUI label,float minimum)
        {
            float height=Math.Max(minimum,label.GetPreferredValues(label.text,label.rectTransform.rect.width,float.PositiveInfinity).y+4);
            label.rectTransform.sizeDelta=new Vector2(label.rectTransform.sizeDelta.x,height);return height;
        }
        // RULES_DELTA 6.1-c: both readers use the same frozen counts. Zero has no multiplier step.
        private string TriggeredCards116(ScoreBreakdown b)
            =>b.triggeredControllerIds.Length==0?"没有卡牌生效":string.Join(" · ",TriggeredNames117(b)); // V1.1.7 N1-A: the trait by its own name
        private static string BoomerangCount116(ScoreBreakdown b)
            =>b.repeatedScores>b.repeatedScoresCounted
                ?$"（重复计分 {b.repeatedScores} 次，按 {b.repeatedScoresCounted} 次计）"
                :$"（计入 {b.repeatedScoresCounted} 次）";
        // The source can be a copy. Read the star that scored, never the current equipment or the rounded operand.
        private string BoomerangPower116(ScoreBreakdown b,string emitterId)
        {
            var source=b.sourceStars?.FirstOrDefault(s=>s.emitterId==emitterId&&s.abilityId=="C158");
            if(source==null||b.repeatedScoresCounted==0)return null;
            return " ×"+Factor(Config.Controller("C158").ParametersFor(source.star).echoMultiplier100)+"^"+b.repeatedScoresCounted;
        }
        private string ScoreStepSource07(ScoreStep step,SubmissionSnapshot snapshot=null,ScoreBreakdown breakdown=null)
        {
            // v1.1.1: "additive" is the one bonus line x(1 + A); the colour and the gold faces are entries of it.
            string label=step.sourceId!=null?SourceName117(step.emitterId,step.sourceId):step.kind=="glass"?"玻璃":step.kind=="unused_rolls"?"剩余掷骰奖励":step.kind=="hand"?"牌型倍率":step.kind=="additive"?(step.entries==null||step.entries.Length==0?"加成（没有加成）":"加成（共 "+step.entries.Length+" 项）"):step.kind=="red_group"?"红组倍率":step.kind=="floor"?"去掉小数":"加分";
            if(step.kind=="enchantment_base")label+=" · 附魔";
            if(step.kind=="retrigger")label+=" · 再计一次";
            if(step.kind=="controller"&&step.sourceId=="C158"&&breakdown!=null)
            {
                if(!HalvedStep112(step,snapshot))label+=BoomerangPower116(breakdown,step.emitterId);
                label+=BoomerangCount116(breakdown);
            }
            // p1.0.0: boss modifier and item steps.
            if(step.kind=="sealed")label+=" · 封印";
            if(step.kind=="boss_hand")label+=" · 牌型倍率";
            if(step.kind=="boss")label+=" · 得分减半";
            // p0.9.0: name the cards that changed a shared step ("C84:150" = +1.5 on the hand multiplier, "C73:2" = two pool dice).
            // v1.1.2 (RULES_DELTA 7.3): a note that is the frozen modifier id marks a halved step instead (U8, ScoreStepText).
            if(!string.IsNullOrEmpty(step.note)&&!HalvedStep112(step,snapshot))
                label+="（含 "+string.Join("、",step.note.Split(',').Select(part=>{var kv=part.Split(':');return DiceCraft.Presentation.TraitView117.NoteName(Config,part)+(step.kind=="hand"?" +"+Factor(int.Parse(kv[1])):" +"+kv[1]+" 颗");}))+"）";
            // v1.1.5 (RULES_DELTA 2.1): the colour term is part of the hand step now; name it with its value.
            if(step.kind=="hand"&&breakdown!=null&&breakdown.colorHandMult100>0)
                label+="（含 "+(string.IsNullOrEmpty(breakdown.colorId)?"全红、全蓝":NameOf(breakdown.colorId))+" +"+Factor(breakdown.colorHandMult100)+"）";
            // v1.1.2 (RULES_DELTA 4.3, W7 U7): the hand step says once that this stage reads the levels lower.
            if(step.kind=="hand"){string levels=HandStepLevelsNote112(snapshot,breakdown);if(levels!=null)label+="（"+levels+"）";}
            // v1.1 (W09): the card is located by the position printed on it, never by its instance id;
            // a copied state names the card it comes from ("第 3 张，复制第 4 张").
            if(!string.IsNullOrEmpty(step.emitterId))
            {
                IList<ControllerInstance> cards=snapshot?.equippedControllers??(IList<ControllerInstance>)ViewState?.controllers;
                string at=CardPosition11(cards,step.emitterId);
                string owner=step.stateOwnerId!=step.emitterId&&!string.IsNullOrEmpty(step.stateOwnerId)?CardPosition11(cards,step.stateOwnerId):null;
                if(at!=null)label+="（"+at+(owner==null?"":"，复制"+owner)+"）";
            }
            return label;
        }
        private string ScoreStepText(ScoreStep step,SubmissionSnapshot snapshot=null,ScoreBreakdown breakdown=null,bool compact=false)
        {
            string label=ScoreStepSource07(step,snapshot,breakdown),before=ScoreValue07(step.before,compact),after=ScoreValue07(step.after,compact);
            // v1.1.2 (W7 U8): the halved operand of BaseAddHalf / MultiplierHalf is marked right after the value.
            string operand=ScoreValue07(step.operand,compact)+(HalvedStep112(step,snapshot)?HalvedMark112:"");
            return step.operation=="floor"?$"{label}：{before} → {after}":$"{label}：{before} {step.operation} {operand} → {after}";
        }
        /// <summary>v0.9: a recorded growth counter shown the way the card uses it. v1.1.1 (W7a): the record holds the
        /// grown part only, so the value is start + the card's catch-up + that part: "加成 +1.4", "得分 ×1.35", "基础分 +15".</summary>
        private string GrowthValue09(string abilityId,long growth,string instanceId=null,SubmissionSnapshot snapshot=null)
            => GrowthShown111(abilityId,instanceId,growth,snapshot?.equippedControllers);
        /// <summary>昙花一现 after `cleared` stages: what is left of its bonus.</summary>
        private string EphemeralLeft111(long cleared,int star=1)
        {
            // v1.1.6 (W7c): a diamond reads the rules' diamond reading (TryGrowthReading, RULES_DELTA 2.3-c).
            if(star==2)return DiceCraft.Presentation.CardFaceView116.GrowthReading(Config,"C141",2,new ControllerDynamicState{growth=cleared},false);
            var p=Config.Controller("C141").parameters;return "加成 "+Bonus111(Math.Max(0,p.initialAdditive100-cleared*p.decayPerClear100));
        }
        /// <summary>"六面" or "八面" for a die in the record of a hand; "每面" when a copy has made it the other kind since.</summary>
        private string SidesOf117(string dieId,SubmissionDie[] frozen)
        {
            int then=frozen?.FirstOrDefault(d=>d.dieId==dieId)?.permanentFacesCopy?.Length??0,now=ViewState?.dice.FirstOrDefault(d=>d.dieId==dieId)?.faces.Length??0;
            return then>0&&now>0&&then!=now?"每面":SidesWord117(then>0?then:now);
        }
        private string EffectText(EffectRecord e,SubmissionSnapshot snapshot)
        {
            string added=EffectText10(e);if(added!=null)return added;
            // v1.1 (W09): dice and faces by name ("骰子 1 的第 2 面"), never by D001 / F02 or instance ids.
            switch(e.kind)
            {
                case "ControllerEnchanted":
                {
                    var parts=(e.detail??"").Split(':');
                    string target=e.sourceId=="C114"||snapshot!=null
                        ? CardLabelIn11(parts[0],snapshot?.equippedControllers)??"一张卡牌"
                        : CardLabel11(parts[0]);
                    return NameOf(e.sourceId)+"："+target+" 获得附魔 "+EnchantShort(parts.LastOrDefault());
                }
                case "DieCopied":return NameOf(e.sourceId)+"："+DieName11(e.otherDieId)+" 的"+SidesOf117(e.otherDieId,snapshot?.dice)+"复制到"+DieName11(e.dieId);
                case "FaceDyed":return NameOf(e.sourceId)+"："+DieFaceName11(e.dieId,e.faceId)+(e.sourceId=="C38"?"永久染蓝":"永久染红");
                case "FaceValueChanged":return "骰面点数："+DieFaceName11(e.dieId,e.faceId)+" "+e.oldValue+" → "+e.newValue;
                case "DieDyed":return "永久染色："+DieName11(e.dieId)+" "+SidesOf117(e.dieId,snapshot?.dice)+"全部染红";
                case "DieBroken":return DieName11(e.dieId)+" 是玻璃骰，提交后碎掉，已移出骰组";
                case "TemporaryDieExpired":return DieName11(e.dieId)+" 临时骰已在关卡结束时移除";
                case "ExtraRolls":return NameOf(e.sourceId)+"：增加 "+e.newValue+" 次掷骰";
                case "SubmissionIncome":return "存钱罐：本次提交收入 +"+e.newValue+" 金币";
                case "HandGrown":return "牌型提升："+NameOf(e.detail)+" "+e.oldValue+" → "+e.newValue+"级";
                case "ActiveColorChanged":{string color=(e.detail??"").Split(':').LastOrDefault();return "飘忽不定：下一手加成色 "+(color=="red"?"红":color=="blue"?"蓝":"未定");}
                case "ControllerDestroyed":return "玻璃大炮自毁";
                case "FundAccrued":
                    var previous=snapshot?.equippedControllers?.FirstOrDefault(c=>c.instanceId==e.detail)?.state?.fundAccrual;
                    return previous.HasValue?"成长基金卖价 +"+(e.newValue-previous.Value):"成长基金：卖价累计增加 "+e.newValue;
                // v0.9
                // v1.1.1 (W7a): growth in the card's own unit; 昙花一现 counts cleared stages in the same record.
                case "ControllerGrown":return e.sourceId=="C141"?"昙花一现：已过 "+e.newValue+" 关，"+EphemeralLeft111(e.oldValue,StarOf116(e.detail,snapshot?.equippedControllers))+" → "+EphemeralLeft111(e.newValue,StarOf116(e.detail,snapshot?.equippedControllers)).Substring(3):SourceName117(e.detail,e.sourceId)+"：成长 "+GrowthValue09(e.sourceId,e.oldValue,e.detail,snapshot)+" → "+GrowthValue09(e.sourceId,e.newValue,e.detail,snapshot);
                case "ControllerGrowthHalved":return SourceName117(e.detail,e.sourceId)+"：牌型换了，长出的部分减半，"+GrowthValue09(e.sourceId,e.oldValue,e.detail,snapshot)+" → "+GrowthValue09(e.sourceId,e.newValue,e.detail,snapshot);
                case "TurnoverGrown":return NameOf("C51")+"：卖出卡牌，"+GrowthValue09("C51",e.oldValue,e.detail,snapshot)+" → "+GrowthValue09("C51",e.newValue,e.detail,snapshot);
                case "ControllerSacrificed":return "祭坛：摧毁右侧的"+NameOf((e.detail??"").Split(':').LastOrDefault())+"，成长到 "+GrowthValue09("C100",e.newValue,(e.detail??"").Split(':')[0],snapshot);
                // v1.1.3 (RULES_DELTA 6.2): the altar grows from the shop's first card sale instead of destroying a card.
                case "AltarGrown":return "祭坛：卖出"+NameOf((e.detail??"").Split(':').LastOrDefault())+"，成长 "+GrowthValue09("C100",e.oldValue,(e.detail??"").Split(':')[0],snapshot)+" → "+GrowthValue09("C100",e.newValue,(e.detail??"").Split(':')[0],snapshot);
                case "DieReplaced":return "换下了一颗骰子";
                // v1.1.1 receipts without a presentation of their own: a line in the record (W7A_NOTES).
                case "StarPipDrawn":return NameOf("C137")+"（"+(CardPosition11(snapshot?.equippedControllers??(IList<ControllerInstance>)ViewState?.controllers,e.detail)??"已不在场")+"）：本关明星点数 "+e.newValue;
                case "FaceCultivated":
                {
                    var ids=(e.detail??"").Split(':');string owner=ids.LastOrDefault();
                    string who=CardLabelIn11(owner,snapshot?.equippedControllers)??CardLabel11(owner);
                    return NameOf(e.sourceId)+"：改写了"+DieFaceName11(e.dieId,e.faceId)+"；"+who+" 累计改写 "+e.newValue+" 个骰面"+(e.newValue==e.oldValue?"（已到上限）":"");
                }
                case "HandRecordBroken":{var v=(e.detail??"").Split(':');return "本局最高单手："+CompactScore(v.FirstOrDefault())+" → "+CompactScore(v.LastOrDefault());}
                case "ClearRatioRecord":return "刷新了本局最高过关倍数";
                case "WarIncome":return "以战养战：+"+e.newValue+" 金币（本关第 "+e.oldValue+" 次）";
                case "SaleBonusGrown":return "聚宝盆："+e.oldValue+" 张卡牌卖价各 +"+e.newValue;
                case "ControllerSlotAdded":return "卡牌栏位 "+e.oldValue+" → "+e.newValue;
                // v1.1 (W09): an unknown effect never shows its English kind name.
                default:return (string.IsNullOrEmpty(e.sourceId)?"":NameOf(e.sourceId)+"：")+"状态已更新";
            }
        }
        private void RemoteTargets(OwnedItem item)
        {
            var chosen=new List<string>();var pips=new Dictionary<string,int>();float targetScrollPosition=1;
            Action draw=null;
            draw=()=>
            {
                bool fresh=PrepareModalMotion07("remote-targets");
                modal=true;UiKit.Clear(overlay);table.HidePreview();main.gameObject.SetActive(true);
                WindowScrim114(overlay, new Color(.015f,.03f,.035f,.3f), name: "RemoteScrim");
                var unlocked=ViewState.dice.Where(d=>ViewState.hand==null||!ViewState.hand.orderedLockedIds.Contains(d.dieId)).ToArray();
                Action<string> choose=id=>
                {
                    if(chosen.Contains(id)){chosen.Remove(id);pips.Remove(id);}else if(chosen.Count<2){chosen.Add(id);pips[id]=Config.MaxPip(unlocked.First(d=>d.dieId==id));}
                    draw();
                };
                // The overlay admits only unlocked target hot zones; gameplay actions beneath remain blocked.
                foreach(var d in unlocked)
                {
                    if(!dieCenters.TryGetValue(d.dieId,out var center))continue;string id=d.dieId;
                    var around=PoolDieFrame117(center,poolDieScale117);var hot=UiKit.Box(overlay,"RemoteBoard"+id,around.x,around.y,around.width,around.height,Color.clear,true);
                    var button=UiKit.Component<UnityEngine.UI.Button>(hot.gameObject);button.enabled=true;button.interactable=true;button.targetGraphic=hot.GetComponent<UnityEngine.UI.Image>();button.onClick.RemoveAllListeners();button.onClick.AddListener(()=>choose(id));
                    UiKit.Outline(hot,"TargetEdge",0,0,around.width,around.height,chosen.Contains(id)?UiKit.Gold:UiKit.Paper,chosen.Contains(id)?4:2);
                }
                var p=UiKit.Frame(overlay,"Dialog",496,496,1280,400,UiKit.Panel,UiKit.Paper,true);
                var fill=(RectTransform)p.Find("Fill");
                UiKit.Role(UiKit.Text(p,"DialogTitle","遥控骰子 · 选 2 颗骰池里的骰子",24,8,1136,48,27,LabelOn11(fill,UiKit.Paper)),TextRole.ScreenTitle);
                UiKit.Button(p,"CloseDialog","×",1196,8,60,60,CloseModal);
                FadeModal07(p,fresh);
                UiKit.Text(p,"RemoteRule","会用掉这件道具和 1 次掷骰：选中的 2 颗掷出你指定的点数，其余照常掷。",24,59,1232,72,19.5f,LabelOn11(fill,UiKit.Muted));
                // The single visible row must align after every wheel tick and at both ends.
                // Keep an 8-reference-pixel inter-row gap; do not count a trailing gap as content.
                const float targetHeight=64,targetPitch=72;
                int targetRows=(unlocked.Length+7)/8;
                var targets=UiKit.Scroll(p,"RemoteTargetList",24,136,1232,targetHeight,Math.Max(targetHeight,targetRows*targetPitch-(targetPitch-targetHeight)));
                var scroll=targets.GetComponentInParent<UnityEngine.UI.ScrollRect>();scroll.scrollSensitivity=targetPitch;
                for(int i=0;i<unlocked.Length;i++)
                {
                    string id=unlocked[i].dieId;
                    UiKit.Button(targets,"RemoteDie"+id,DieName11(id),(i%8)*150,(i/8)*targetPitch,144,targetHeight,()=>{targetScrollPosition=scroll.verticalNormalizedPosition;choose(id);},true,chosen.Contains(id));
                }
                scroll.verticalNormalizedPosition=targetScrollPosition;
                for(int slot=0;slot<2;slot++)
                {
                    float x=24+slot*624;string id=slot<chosen.Count?chosen[slot]:null;
                    UiKit.Text(p,id==null?"EmptyRemoteSlot"+slot:"Chosen"+id,"第 "+(slot+1)+" 颗："+(id==null?"请选择":DieName11(id)),x,208,600,36,20,LabelOn11(fill,id==null?UiKit.Muted:UiKit.Gold));
                    // An eight-sided die can be told to show 1 to 8 (V1.1.7 A2): its eight buttons share the same row. The empty
                    // place shows as many as the largest die in the pool.
                    int highest=id==null?unlocked.Max(d=>Config.MaxPip(d)):Config.MaxPip(unlocked.First(d=>d.dieId==id));float pipPitch=highest>6?75:96,pipW=highest>6?69:88;
                    for(int n=1;n<=highest;n++)
                    {
                        int pip=n;bool odd=ViewSources.Any(source=>source.abilityId=="C12")&&pip%2==1;
                        var button=UiKit.Button(p,id==null?"EmptyRemotePip"+slot+"_"+n:"RemotePip"+id+"_"+n,pip+(odd?"→"+(pip+1):""),x+(n-1)*pipPitch,248,pipW,64,()=>{if(id==null)return;targetScrollPosition=scroll.verticalNormalizedPosition;pips[id]=pip;draw();},id!=null,id!=null&&pips[id]==pip);
                        var label=NoWrap11(button.transform.Find("Label").GetComponent<TextMeshProUGUI>());
                    }
                }
                UiKit.Text(p,"RemoteSelection","已选 "+chosen.Count+"/2"+(ViewSources.Any(source=>source.abilityId=="C12")?"\n“3→4”表示“不要奇数”会把它算作 4":""),24,322,600,72,19.5f,LabelOn11(fill,UiKit.Muted));
                UiKit.ActionButton(p,"RemoteConfirm","使用并掷骰",648,328,608,64,()=>{CloseModal();Send(new SessionCommand{kind=CommandKind.UseItem,itemInstanceId=item.instanceId,dieIds=chosen.ToArray(),targetPips=chosen.Select(id=>pips[id]).ToArray()});},UiKit.Blue,chosen.Count==2&&!IsBusy&&Session.PendingIds.Length==0);
            };
            draw();
        }
        private void BeginTutorial()
        {
            if(Session!=null&&Session.HasPendingSave){SaveFailure();return;}
            UiKit.Release(main);UiKit.Release(overlay);
            var practiceConfig=JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(configAsset.text));
            // v1.1.5: practice keeps its own first target 50 (its own config copy, D1). The curve check allows steps of
            // x1.10-x2.80 only, so the copy also lowers stages 2 and 3 (140, x2.8; 380, x2.71, a multiple of 20 for the
            // TargetPercent bosses); stage 4 onwards is D1 as it is (1,000 is x2.63 of 380). Without this the copy fails the
            // check and practice cannot start.
            var practiceCurve=practiceConfig.difficulties[0].normalTargets;practiceCurve[0]="50";practiceCurve[1]="140";practiceCurve[2]="380";
            var memory=new MemorySaveStore();var practice=new GameSession(practiceConfig,memory);
            practice.Execute(new SessionCommand{kind=CommandKind.NewRun,commandId="tutorial-new",seed=41});
            var state=practice.State;state.isDebug=true;state.debugWorkspace=true;
            int[] values={4,4,2,3,6};
            for(int i=0;i<state.dice.Count;i++)foreach(var face in state.dice[i].faces){face.permanentPip=values[i];face.baseColor=i<2?"red":"blue";}
            Session=new GameSession(practiceConfig,memory,state);tutorial=true;tutorialStep=0;inMenu=false;
            // v1.1 (text proposal 5 #5): practice starts the first-run guide where an ordinary new run starts it.
            AdvanceGuide07(CommandKind.NewRun);boundaryTip07=null;
            notice="练习：目标 50 分，骰子固定为 4红 4红 2蓝 3蓝 6蓝。\n不影响你的正式存档。";
            Refresh();
        }
    }
}
