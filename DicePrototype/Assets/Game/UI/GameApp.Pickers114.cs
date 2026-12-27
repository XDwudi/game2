using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        private PickerBackdrop114 pickerBackdrop114;

        private RectTransform PickerPaper114(string title, string id)
        {
            var paper = OpenModal(title, id: id);
            var back = UiKit.PaperFrame(paper,"PickerPaper114",0,0,1600,790,UiKit.Paper);
            back.SetAsFirstSibling();
            pickerBackdrop114 = UiKit.Component<PickerBackdrop114>(back.gameObject);
            pickerBackdrop114.Fit(main);
            paper.Find("DialogTitle").GetComponent<TextMeshProUGUI>().color = LabelOn11(back, UiKit.Ink);
            return paper;
        }

        private RectTransform PickerCell114(Transform grid, string id, Rect r, bool selected, Action choose)
        {
            var button = UiKit.Button(grid, id, "", r.x, r.y, r.width, r.height, choose);
            UiKit.CardSurface(button, true);
            foreach (string part in new[] { "Step", "Lip", "Label" })
                button.transform.Find(part).gameObject.SetActive(false);
            if (selected)
            {
                // The frame of some styles is gold already: a wash of the accent tells the chosen cell from the others.
                var wash=UiKit.Box(button.transform,"SelectionWash118",8,8,r.width-16,r.height-20,new Color(UiKit.Gold.r,UiKit.Gold.g,UiKit.Gold.b,.16f));
                wash.GetComponent<Image>().raycastTarget=false;
                UiKit.Outline(button.transform, "Selection114", 5, 5, r.width-10, r.height-13, UiKit.Gold, 3);
            }
            return (RectTransform)button.transform;
        }

        private TextMeshProUGUI PickerText114(Transform parent, string id, string text, Rect r, float size, Color ink,
            bool bold = false, bool singleLine = false)
        {
            var label = UiKit.Text(parent, id, text, r.x, r.y, r.width, r.height, UiKit.ReadableSize114(size, text.All(c => c < 128 || c == '→' || c == '×') ? 19 : 16), ink, TextAlignmentOptions.MidlineLeft);
            if (bold) label.fontStyle = FontStyles.Bold;
            // Preserve the centre of the authored row while reserving the font's real line
            // height. At 720p the numeric face needs 41.3 design units even for a single digit.
            var face=label.font.faceInfo;
            float lineHeight=Mathf.Ceil(label.fontSize*face.lineHeight/Mathf.Max(1,face.pointSize))+2;
            if(r.height<lineHeight)
            {
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,lineHeight);
                label.rectTransform.anchoredPosition+=Vector2.up*((lineHeight-r.height)*.5f);
            }
            if(singleLine)
            {
                NoWrap11(label);
                label.characterHorizontalScale=1;
                float width=label.GetPreferredValues(text,Mathf.Infinity,Mathf.Infinity).x;
                label.characterHorizontalScale=Mathf.Min(1,(r.width-3)/Mathf.Max(1,width));
            }
            return label;
        }

        private void PickerPrice114(Transform parent, string id, int price, float x, float y, Color priceInk, float width)
        {
            var coin = UiKit.Box(parent, "Coin114", x, y+5, 24, 24, Color.white).GetComponent<Image>();
            coin.sprite = UiKit.Template("ui_icon_coin");
            coin.preserveAspect = true;
            string text = price.ToString();
            PickerText114(parent, id, text, new Rect(x+28,y,width-28,35), 19.5f, priceInk, singleLine:true);
        }

        private int studyPickerRevision114;
        /// <summary>V1.1.8 (DEEP_PAGES 1): the hands and colours that can be raised, each by its dice and what the next level
        /// makes of it; the chosen one large at the right with its next levels as steps.</summary>
        private void StudyPicker114(string selected = null)
        {
            int revision = ++studyPickerRevision114;
            long quotedSequence = Session.ActionSequence;
            int left = Mathf.Max(0, Config.shop.selfStudyLimit - ViewState.shop.selfStudyUsed);
            var paper = PickerPaper114("指定升级 · 本店还剩 "+left+" 次", "study114");
            string[] ids = Session.LegalStudyHands();
            if (ids.Length == 0)
            {
                PickerText114(paper,"NoLegal","没有能升级的牌型：都满级了，或骰子、提交栏不够。",new Rect(40,140,1450,100),28,UiKit.Ink);
                return;
            }
            selected = selected ?? ids.FirstOrDefault(id => Session.GetStudyPrice(id) <= ViewState.gold) ?? ids[0];
            var rows = HandbookRules.Build(Config, ViewState.handLevels, ViewState.colorLevels, ViewState.controllers,
                Session.EffectiveCapacity, ViewState.dice.Count(d=>d.lifetime=="permanent"), ViewState.dice.Count, ViewBindings, ViewState.isDebug, ViewState.trait, HighestPip117)
                .ToDictionary(row => row.handId);
            // From the easy hands to the hard ones, as in the handbook; the two colours last.
            ids = ids.OrderBy(id=>rows[id].category=="color"?1:0).ThenBy(id=>rows[id].category=="color"?0:Config.Hand(id).structuralPriority).ToArray();
            const int columns=4;const float gap=8;
            int lines=(ids.Length+columns-1)/columns;
            float width=(980-(columns-1)*gap)/columns,height=Mathf.Min(176,Mathf.Floor((650-(lines-1)*gap)/lines));
            var grid=UiKit.Rect(paper,"StudyList",40,100,980,650);
            for (int i=0; i<ids.Length; i++)
            {
                string id=ids[i];var row=rows[id];int price=Session.GetStudyPrice(id);bool affordable=price<=ViewState.gold;
                var tile=PickerCell114(grid,"StudyBuy"+id,new Rect(i%columns*(width+gap),i/columns*(height+gap),width,height),selected==id,()=>StudyPicker114(id));
                var face=tile.Find("Face").GetComponent<Image>();
                string notNow=HandNotPlayableText113(id);
                if (notNow!=null) face.color=Color.Lerp(Color.white,UiKit.Muted,.23f);
                var ink=LabelOn11(face,UiKit.Ink);
                var warning=ThemeId11==GameTheme.DefaultId ? UiKit.Danger : LabelOn11(face,UiKit.Danger);
                PickerText114(tile,"StudyName"+id,row.displayName,new Rect(16,10,width-94,34),22,ink,true,true);
                PickerPrice114(tile,"StudyPrice"+id,price,width-72,10,affordable?ink:warning,60);
                Tiles118(tile,"Icon_"+id,ExampleOf118(row),PipOf118(row),new Rect(16,48,width-32,height-100),lines>3?34:40,false,8); // one look of tile on the whole page
                string mark=notNow!=null?"打不出":row.level>0?row.level+" 级":null;
                float markW=mark==null?0:PreferredWidth11(mark,UiKit.ReadableSize114(19.5f))+8;
                PickerText114(tile,"StudyChange"+id,StudyChange114(row),new Rect(16,height-48,width-32-markW,36),22,ink,true,true);
                if(mark!=null)
                {
                    var note=PickerText114(tile,(notNow!=null?"StudyBlocked":"StudyLevel")+id,mark,new Rect(width-16-markW,height-48,markW,36),19.5f,notNow!=null?warning:ink,singleLine:true);
                    note.alignment=TextAlignmentOptions.MidlineRight;
                }
            }
            var info=UiKit.PaperFrame(paper,"StudyDetail114",1030,100,524,650,UiKit.Paper);
            var choice=rows[selected];var textColor=LabelOn11(info,UiKit.Ink);
            PickerText114(info,"StudyTitle114",choice.displayName,new Rect(38,30,450,50),34,textColor,true,true);
            Tiles118(info,"StudyDice118",ExampleOf118(choice),PipOf118(choice),new Rect(38,92,448,136),76,true);
            var condition=PickerText114(info,"StudyCondition114",choice.condition,new Rect(38,240,448,70),23,textColor);
            condition.text=WrapParagraph21(condition,choice.condition,440);
            PickerText114(info,"StudyEffect114",choice.category=="color"?"加到牌型倍率上":"牌型倍率",new Rect(38,320,448,34),21,textColor,true);
            Steps118(info,choice,new Rect(38,360,448,88),true);
            string blocked=HandNotPlayableText113(selected);
            var remark=PickerText114(info,"StudyNote118",blocked??HandNote118(choice),new Rect(38,456,448,64),19.5f,blocked==null?textColor:CueOn11(info,UiKit.Danger));
            remark.text=WrapParagraph21(remark,remark.text,440);
            int quote=Session.GetStudyPrice(selected);
            bool canBuy=left>0&&quote<=ViewState.gold&&!Session.HasPendingSave&&!Session.IsLootPending&&!IsBusy;
            Primary16(info,"StudyConfirm114","升级 · "+quote+" 金币",38,528,448,70,()=>{
                if (!modal || modalIdentity07 != "study114" || revision != studyPickerRevision114 ||
                    !canBuy || IsBusy || Session.HasPendingSave || Session.ActionSequence != quotedSequence) return;
                ++studyPickerRevision114;
                CloseModal();
                Send(new SessionCommand { kind=CommandKind.Study, handId=selected });
            },canBuy);
            PickerText114(info,"StudyQuote114",left==0?"本店指定升级已用完":Purse118(quote),new Rect(38,603,448,34),19.5f,textColor).alignment=TextAlignmentOptions.Center;
        }
        /// <summary>The line under a buying button: what you have, and what is missing.</summary>
        private string Purse118(long price)=>"你有 "+PlayerNumberFormat.Gold(ViewState.gold)+" 金币"+(price>ViewState.gold?"，还差 "+PlayerNumberFormat.Gold(price-ViewState.gold):"");

        private string StudyChange114(HandbookRow row)=>LevelValue118(row,row.level)+" → "+LevelValue118(row,row.level+1);

        /// <summary>V1.1.8 (DEEP_PAGES 2): the upgrades by what they are for, a row each.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string,string[]>> CustomGroups118=new[]
        {
            new KeyValuePair<string,string[]>("点数",new[]{"U08","U09","U11"}),
            new KeyValuePair<string,string[]>("颜色",new[]{"U03","U04"}),
            new KeyValuePair<string,string[]>("概率",new[]{"U01","U02","U10"}),
            new KeyValuePair<string,string[]>("特殊",new[]{"U06","U05"}),
        };
        /// <summary>What an upgrade does, in a few words for its cell; its sentence is in the panel beside it.</summary>
        private string CustomWord118(string id)
        {
            switch(id)
            {
                case "U01":return "对面更难掷出";
                case "U02":return "对面更容易掷出";
                case "U03":return "变成红面";
                case "U04":return "变成蓝面";
                case "U05":return "计分 ×"+Config.glassContributionMultiplier+"，但会碎";
                case "U06":return "提交时加成 "+Bonus111(Config.goldAdd100);
                case "U08":return "点数 +1";
                case "U09":return "点数 −1";
                case "U10":return "更容易掷出";
                case "U11":return "复制到对面";
                default:return ShelfSentence117(id);
            }
        }
        /// <summary>Upgrades that change how likely a face is: the panel shows chances, not two dice that look the same.</summary>
        private static bool ChangesChance118(string id)=>id=="U01"||id=="U02"||id=="U10";

        private void CustomPicker114(string selected = null)
        {
            var options=Session.CustomDieUpgradeOptions();
            var paper=PickerPaper114("自选改造 · 本店还剩 "+Session.CustomDieUpgradesRemaining+" 次","custom114");
            if(options.Length==0)
            {
                PickerText114(paper,"NoCustom111","现在没有可以自选的改造。",new Rect(40,140,1460,100),28,UiKit.Ink);
                return;
            }
            var groups=CustomGroups118.Select(g=>(title:g.Key,items:g.Value.Select(id=>options.FirstOrDefault(o=>o.upgradeId==id)).Where(o=>o!=null).ToArray())).Where(g=>g.items.Length>0).ToList();
            var rest=options.Where(o=>!CustomGroups118.Any(g=>g.Value.Contains(o.upgradeId))).ToArray();
            if(rest.Length>0)groups.Add(("其他",rest));
            selected=selected??groups.SelectMany(g=>g.items).FirstOrDefault(o=>o.error==null)?.upgradeId??groups[0].items[0].upgradeId;
            const float gap=8,head=72;
            var grid=UiKit.Rect(paper,"CustomUpgradeList111",40,100,980,650);
            float height=Mathf.Min(176,Mathf.Floor((650-(groups.Count-1)*gap)/groups.Count));
            for(int line=0;line<groups.Count;line++)
            {
                var items=groups[line].items;float y=line*(height+gap),width=(980-head-(items.Length-1)*gap)/items.Length;
                PickerText114(grid,"CustomGroup118_"+line,groups[line].title,new Rect(4,y,head-8,height),24,UiKit.Ink,true,true);
                for(int i=0;i<items.Length;i++)
                {
                    var option=items[i];string id=option.upgradeId;
                    var tile=PickerCell114(grid,"CustomBuy"+id,new Rect(head+i*(width+gap),y,width,height),selected==id,()=>CustomPicker114(id));
                    float icon=Mathf.Min(84,height-40);
                    var art=UiKit.Box(tile,"Icon_"+id,16,(height-icon)*.5f-2,icon,icon,Color.white).GetComponent<Image>();
                    art.sprite=CompactIcon13(id);art.preserveAspect=true;
                    var face=tile.Find("Face").GetComponent<Image>();
                    var ink=LabelOn11(face,UiKit.Ink);
                    var warning=ThemeId11==GameTheme.DefaultId ? UiKit.Danger : LabelOn11(face,UiKit.Danger);
                    string reason=CustomUpgradeReason111(option);
                    float x=16+icon+12,w=width-x-14,top=(height-(reason==null?70:106))*.5f-3;
                    PickerText114(tile,"CustomName"+id,NameOf(id),new Rect(x,top,w-66,34),23,ink,true,true);
                    PickerPrice114(tile,"CustomPrice"+id,option.price,width-74,top,ViewState.gold>=option.price?ink:warning,60);
                    PickerText114(tile,"CustomShort"+id,CustomWord118(id),new Rect(x,top+36,w,34),20,ink,singleLine:true);
                    if(reason!=null)PickerText114(tile,"CustomNote"+id,reason,new Rect(x,top+72,w,34),19.5f,warning,singleLine:true);
                }
            }
            var pick=options.First(o=>o.upgradeId==selected);
            var info=UiKit.PaperFrame(paper,"CustomDetail114",1030,100,524,650,UiKit.Paper);
            var textColor=LabelOn11(info,UiKit.Ink);
            PickerText114(info,"CustomTitle114",NameOf(selected),new Rect(38,30,448,50),34,textColor,true,true);
            var effect=PickerText114(info,"CustomEffect114","",new Rect(38,84,448,68),23,textColor);
            effect.text=WrapParagraph21(effect,ShortText11(selected),440);
            var die=ViewState.dice.Where(d=>d.lifetime=="permanent").OrderBy(d=>d.createdSerial).FirstOrDefault(d=>
                pick.maxSelectableFaces==0?Session.IsUpgradeTargetLegal(selected,d.dieId,null):Session.LegalUpgradeFaces(selected,d.dieId).Length>0);
            if(die!=null)
            {
                string[] faces=pick.maxSelectableFaces==0?Array.Empty<string>():Session.LegalUpgradeFaces(selected,die.dieId).Take(1).ToArray();
                var offer=new ShopOffer {contentId=selected,category="die_upgrade"};
                if(ChangesChance118(selected)&&faces.Length>0)
                {
                    var after=die.Clone();FaceChange14(offer,die,faces[0],out _,out _,after);
                    ChanceColumns118(info,die,after,new Rect(38,160,448,230),textColor);
                }
                else BeforeAfter114(info,offer,die,faces,34,164,456,176,true);
            }
            else PickerText114(info,"NoTarget114","没有能改造的目标",new Rect(38,200,448,100),24,textColor);
            var scope=PickerText114(info,"CustomScope118","",new Rect(38,398,448,112),19.5f,textColor);
            scope.text=WrapParagraph21(scope,CustomScope118(pick.maxSelectableFaces)+"\n"+string.Join("\n",Rows118(Config.Upgrade(selected).details).Where(row=>!ChangesChance118(selected)||!row.Contains("×")&&!row.Contains("%")).Take(2)),440);
            string unavailable=CustomUpgradeReason111(pick);
            Primary16(info,"CustomConfirm114","去选骰子 · "+pick.price+" 金币",38,528,448,70,()=>BeginCustomFacePick14(selected),
                unavailable==null&&!IsBusy&&!Session.HasPendingSave);
            PickerText114(info,"CustomQuote114",unavailable!=null&&pick.price<=ViewState.gold?unavailable:Purse118(pick.price),new Rect(38,603,448,34),19.5f,textColor).alignment=TextAlignmentOptions.Center;
        }
        /// <summary>How much one upgrade changes: the one place that says two faces cost the same as one.</summary>
        private static string CustomScope118(int faces)=>faces==0?"改整颗骰子":faces==1?"一次改 1 面":"改 1 面或 2 面，价格一样";

        private bool PreviewTargetsLegal114(ShopOffer offer, DieInstance die, string[] faces)
        {
            if (offer.category != "die_upgrade") return true;
            if (faces.Length == 0) return Session.IsUpgradeTargetLegal(offer.contentId, die.dieId, null);
            return faces.All(id => Session.IsUpgradeTargetLegal(offer.contentId, die.dieId, id));
        }

        private void BeforeAfter114(Transform panel,ShopOffer offer,DieInstance die,string[] faces,float x,float y,float width,
            float size,bool inModal,Action<int> choose=null)
        {
            var after=offer.category=="new_die"?offer.die:die.Clone();
            // The command validates all target faces before applying any of them.
            if (PreviewTargetsLegal114(offer, die, faces))
            {
                if (offer.contentId == "U05") after.isGlass = true;
                foreach (string id in faces) FaceChange14(offer, die, id, out _, out _, after);
            }
            string face=faces.LastOrDefault();
            if(offer.contentId=="U11"&&face!=null) face=Config.Opposite(face);
            int facing=DiceTable.FaceIndex(face);
            float left=x+width*.25f-size*.5f,right=x+width*.75f-size*.5f;
            string prefix=inModal?"custom114":"face114";
            var before=DieView073(panel,inModal?"Before114":"FacePickDie14",prefix+"-before",die,left,y,size,size,size/145,inModal,false,null,choose,null,facing);
            if(face!=null)before.TurnToFace(facing,true);
            Color ink=LabelOn11(panel.GetComponent<Image>(),UiKit.Ink);
            var arrow=PickerText114(panel,"ChangeArrow114","→",new Rect(x+width*.5f-26,y+size*.5f-26,52,52),
                UiKit.ReadableSize114(32,32),ink);
            arrow.alignment=TextAlignmentOptions.Center;
            if(offer.contentId=="O04")
                UiKit.Text(panel,"Removed114","移除",right,y+size*.35f,size,size*.3f,21,ink,TextAlignmentOptions.Center);
            else
            {
                var view=DieView073(panel,"After114",prefix+"-after",after,right,y,size,size,size/145,inModal,false,null,null,null,facing);
                if(face!=null)view.TurnToFace(facing,true);
            }
            if(inModal)
            {
                UiKit.Text(panel,"BeforeLabel114","改造前",left,y+size,size,40,22,ink,TextAlignmentOptions.Center);
                UiKit.Text(panel,"AfterLabel114","改造后",right,y+size,size,40,22,ink,TextAlignmentOptions.Center);
            }
        }
    }

    // Lives on the pooled picker paper, and since V1.1.7 on the settings window over the shop. Deactivating the paper restores
    // its background immediately.
    internal sealed class PickerBackdrop114 : MonoBehaviour
    {
        private readonly System.Collections.Generic.List<(CanvasGroup group, float alpha)> suppressed =
            new System.Collections.Generic.List<(CanvasGroup, float)>();

        private readonly System.Collections.Generic.List<(Art07ButtonMotion motion, bool held)> backdropMotions =
            new System.Collections.Generic.List<(Art07ButtonMotion, bool)>();

        private readonly System.Collections.Generic.List<(RectTransform rect, Vector3 original, Vector3 shifted)> shiftedLabels =
            new System.Collections.Generic.List<(RectTransform, Vector3, Vector3)>();

        private void OnDisable() => Restore();

        private void Restore()
        {
            foreach (var entry in suppressed)
                if (entry.group != null) entry.group.alpha = entry.alpha;
            suppressed.Clear();
            foreach (var entry in shiftedLabels)
                if (entry.rect != null && entry.rect.localPosition == entry.shifted) entry.rect.localPosition = entry.original;
            shiftedLabels.Clear();
            foreach (var entry in backdropMotions)
                if (entry.motion != null) entry.motion.HoldBackdropPose114 = entry.held;
            backdropMotions.Clear();
        }

        // TMP's emitted quad includes transparent distance-field padding. Map the font's
        // unpadded glyph rectangle through the actual quad, preserving fit, alignment and tilt.
        private static Rect GlyphOnPaper(TMP_CharacterInfo glyph, Matrix4x4 toPaper)
        {
            var rect=glyph.textElement.glyph.glyphRect;
            var font=glyph.fontAsset;
            var uv0=glyph.vertex_BL.uv;
            var uv1=glyph.vertex_TR.uv;
            float left=Mathf.InverseLerp(uv0.x,uv1.x,(float)rect.x/font.atlasWidth);
            float right=Mathf.InverseLerp(uv0.x,uv1.x,(float)(rect.x+rect.width)/font.atlasWidth);
            float bottom=Mathf.InverseLerp(uv0.y,uv1.y,(float)rect.y/font.atlasHeight);
            float top=Mathf.InverseLerp(uv0.y,uv1.y,(float)(rect.y+rect.height)/font.atlasHeight);
            Vector2 Point(float x,float y) => toPaper.MultiplyPoint3x4(glyph.bottomLeft+
                x*(glyph.bottomRight-glyph.bottomLeft)+y*(glyph.topLeft-glyph.bottomLeft));
            var a=Point(left,bottom);var b=Point(right,bottom);
            var c=Point(left,top);var d=Point(right,top);
            var min=Vector2.Min(Vector2.Min(a,b),Vector2.Min(c,d));
            var max=Vector2.Max(Vector2.Max(a,b),Vector2.Max(c,d));
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }

        // A card's left-aligned columns keep a real gap between their words and the art.
        // Use that existing gap only when both the word and its destination stay on the
        // same face, clear of every other painted graphic and on the same hit surface.
        private static bool FitsCardGap(TextMeshProUGUI label, Rect before, Vector2 step)
        {
            var rect = label.rectTransform;
            var card = rect.parent;
            if (!card || !card.GetComponent<Art07ButtonMotion>()) return false;
            var face = card.Find("Face") as RectTransform;
            if (face == null) return false;
            var corners = new Vector3[4];
            Rect Relative(RectTransform part)
            {
                part.GetWorldCorners(corners);
                Vector2 min = rect.InverseTransformPoint(corners[0]), max = min;
                for (int i = 1; i < corners.Length; i++)
                {
                    Vector2 point = rect.InverseTransformPoint(corners[i]);
                    min = Vector2.Min(min, point); max = Vector2.Max(max, point);
                }
                return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            }
            bool Contains(Rect a, Rect b) => a.xMin <= b.xMin && a.yMin <= b.yMin &&
                a.xMax >= b.xMax && a.yMax >= b.yMax;
            var after = before;
            after.position += step;
            var toFace = face.worldToLocalMatrix * rect.localToWorldMatrix;
            bool OnFace(Rect word) =>
                face.rect.Contains(toFace.MultiplyPoint3x4(word.min)) &&
                face.rect.Contains(toFace.MultiplyPoint3x4(word.max)) &&
                face.rect.Contains(toFace.MultiplyPoint3x4(new Vector2(word.xMin,word.yMax))) &&
                face.rect.Contains(toFace.MultiplyPoint3x4(new Vector2(word.xMax,word.yMin)));
            if (!OnFace(before) || !OnFace(after)) return false;
            foreach (var other in card.GetComponentsInChildren<Graphic>(false))
            {
                if (!other.isActiveAndEnabled || other.transform == card || other.transform == face ||
                    other.transform.IsChildOf(label.transform)) continue;
                var occupied = Relative(other.rectTransform);
                if (other.raycastTarget && (occupied.Overlaps(before) || occupied.Overlaps(after)) &&
                    !(Contains(occupied,before) && Contains(occupied,after))) return false;
                if (!occupied.Overlaps(after) || other.color.a<=0) continue;
                if (!(other is TMP_Text neighbor)) return false;
                if (neighbor.havePropertiesChanged || neighbor.textInfo.characterCount==0) neighbor.ForceMeshUpdate();
                var toLabel = rect.worldToLocalMatrix * neighbor.transform.localToWorldMatrix;
                for (int i = 0; i < neighbor.textInfo.characterCount; i++)
                {
                    var ch = neighbor.textInfo.characterInfo[i];
                    if (ch.isVisible && ch.fontAsset && ch.textElement?.glyph!=null &&
                        after.Overlaps(GlyphOnPaper(ch,toLabel))) return false;
                }
            }
            return true;
        }

        // A word that grazes any side of the picker can remain readable by moving a
        // short way in its own writing area. At a corner choose the shortest feasible exit.
        private bool ClearPaperEdge(TextMeshProUGUI label, Rect paper, Rect word, Rect local, Matrix4x4 toPaper)
        {
            var rect = label.rectTransform;
            var writable = rect.rect;
            var margin = label.margin;
            writable = Rect.MinMaxRect(writable.xMin + margin.x, writable.yMin + margin.w,
                writable.xMax - margin.z, writable.yMax - margin.y);
            float pixel = 1f / Mathf.Max(.001f, label.canvas.rootCanvas.scaleFactor);
            if (word.xMax <= paper.xMin-pixel || word.xMin >= paper.xMax+pixel ||
                word.yMax <= paper.yMin-pixel || word.yMin >= paper.yMax+pixel) return true;
            float limit = label.fontSize * .25f;
            var toLocal = toPaper.inverse;
            Vector2 best = Vector2.zero;
            float distance = float.PositiveInfinity;
            Vector2 gapStep = Vector2.zero;
            float gapDistance = float.PositiveInfinity;
            void Consider(Vector2 step)
            {
                float length = step.magnitude;
                if (length > limit || length >= distance) return;
                // Guard the axes actually moved. A sideways move cannot worsen an
                // existing vertical descender, and a vertical move preserves the title's width.
                if (step.x < 0 && local.xMin + step.x < writable.xMin ||
                    step.x > 0 && local.xMax + step.x > writable.xMax ||
                    step.y < 0 && local.yMin + step.y < writable.yMin ||
                    step.y > 0 && local.yMax + step.y > writable.yMax)
                {
                    if (length < gapDistance && FitsCardGap(label,local,step))
                    { gapStep=step; gapDistance=length; }
                    return;
                }
                best = step;
                distance = length;
            }
            void ExitAlong(Vector2 edgeNormal, float amount)
            {
                Consider(toLocal.MultiplyVector(edgeNormal * amount));
                // A paper-normal step on a tilted card also moves across its text
                // row. Try sliding along each local axis through the same paper edge.
                float x = Vector2.Dot(edgeNormal,toPaper.MultiplyVector(Vector2.right));
                float y = Vector2.Dot(edgeNormal,toPaper.MultiplyVector(Vector2.up));
                if (Mathf.Abs(x) > .001f) Consider(Vector2.right*(amount/x));
                if (Mathf.Abs(y) > .001f) Consider(Vector2.up*(amount/y));
            }
            if (word.xMin < paper.xMin) ExitAlong(Vector2.right,paper.xMin-pixel-word.xMax);
            if (word.xMax > paper.xMax) ExitAlong(Vector2.right,paper.xMax+pixel-word.xMin);
            if (word.yMin < paper.yMin) ExitAlong(Vector2.up,paper.yMin-pixel-word.yMax);
            if (word.yMax > paper.yMax) ExitAlong(Vector2.up,paper.yMax+pixel-word.yMin);
            if (float.IsInfinity(distance))
            {
                if (float.IsInfinity(gapDistance)) return false;
                best = gapStep;
            }
            var original = rect.localPosition;
            rect.position += rect.TransformVector(best);
            shiftedLabels.Add((rect, original, rect.localPosition));
            return true;
        }

        internal void Fit(RectTransform shop)
        {
            Restore();
            // The paper is stationary. Keep its shop backdrop at the pose used for this fit
            // until the picker closes or is rebuilt. Modal controls keep their own motion.
            foreach (var motion in shop.GetComponentsInChildren<Art07ButtonMotion>(false))
            {
                backdropMotions.Add((motion, motion.HoldBackdropPose114));
                motion.HoldBackdropPose114 = true;
            }
            var paper = (RectTransform)transform;
            float pixel = 1f / Mathf.Max(.001f, paper.GetComponentInParent<Canvas>().rootCanvas.scaleFactor);
            // The SDF can paint the next physical sample beyond its unpadded glyph rect.
            // Allow a clear word grazing the paper to move into the same one-pixel margin.
            var edge = Rect.MinMaxRect(paper.rect.xMin-pixel,paper.rect.yMin-pixel,
                paper.rect.xMax+pixel,paper.rect.yMax+pixel);
            foreach (var label in shop.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (!label.isActiveAndEnabled || label.canvasRenderer.cull || string.IsNullOrWhiteSpace(label.text)) continue;
                if (label.havePropertiesChanged || label.textInfo.characterCount == 0) label.ForceMeshUpdate();
                var transformToPaper = paper.worldToLocalMatrix * label.transform.localToWorldMatrix;
                bool covered = false, nearPaper = false, exposed = false, hasInk = false;
                Vector2 min = Vector2.zero, max = Vector2.zero;
                Vector2 localMin = Vector2.zero, localMax = Vector2.zero;
                for (int i = 0; i < label.textInfo.characterCount; i++)
                {
                    var glyph = label.textInfo.characterInfo[i];
                    if (!glyph.isVisible || glyph.fontAsset == null || glyph.textElement?.glyph == null) continue;
                    Rect ink = GlyphOnPaper(glyph, transformToPaper);
                    Rect local = GlyphOnPaper(glyph, Matrix4x4.identity);
                    min = hasInk ? Vector2.Min(min, ink.min) : ink.min;
                    max = hasInk ? Vector2.Max(max, ink.max) : ink.max;
                    localMin = hasInk ? Vector2.Min(localMin, local.min) : local.min;
                    localMax = hasInk ? Vector2.Max(localMax, local.max) : local.max;
                    hasInk = true;
                    covered |= paper.rect.Overlaps(ink);
                    bool overlapsColumn = ink.xMax > paper.rect.xMin && ink.xMin < paper.rect.xMax;
                    bool overlapsRow = ink.yMax > paper.rect.yMin && ink.yMin < paper.rect.yMax;
                    nearPaper |= edge.Overlaps(ink) && (overlapsRow || overlapsColumn);
                    exposed |= ink.xMin < paper.rect.xMin || ink.yMin < paper.rect.yMin ||
                        ink.xMax > paper.rect.xMax || ink.yMax > paper.rect.yMax;
                }
                if (!nearPaper || !exposed) continue;
                var word = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                if (ClearPaperEdge(label, paper.rect, word, Rect.MinMaxRect(localMin.x, localMin.y, localMax.x, localMax.y), transformToPaper)) continue;
                // Only an actual geometric crossing can suppress the word. A near miss
                // with no room to reposition keeps its pixels and its original position.
                if (!covered) continue;
                var group = UiKit.Component<CanvasGroup>(label.gameObject);
                suppressed.Add((group, group.alpha));
                group.alpha = 0;
            }
        }
    }
}
