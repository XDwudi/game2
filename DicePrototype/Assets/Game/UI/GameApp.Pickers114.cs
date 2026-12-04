using System;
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
            if (selected) UiKit.Outline(button.transform, "Selection114", 5, 5, r.width-10, r.height-13, UiKit.Gold, 3);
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
        private void StudyPicker114(string selected = null)
        {
            int revision = ++studyPickerRevision114;
            long quotedSequence = Session.ActionSequence;
            int left = Mathf.Max(0, Config.shop.selfStudyLimit - ViewState.shop.selfStudyUsed);
            var paper = PickerPaper114("指定升级 · 本店还剩 "+left+" 次", "study114");
            string[] ids = Session.LegalStudyHands();
            if (ids.Length == 0)
            {
                PickerText114(paper,"NoLegal","现在没有能升级的牌型（都满级了，或永久骰不够）。",new Rect(40,140,1450,100),28,UiKit.Ink);
                return;
            }
            selected = selected ?? ids.FirstOrDefault(id => Session.GetStudyPrice(id) <= ViewState.gold) ?? ids[0];
            var rows = HandbookRules.Build(Config, ViewState.handLevels, ViewState.colorLevels, ViewState.controllers,
                Session.EffectiveCapacity, ViewState.dice.Count(d=>d.lifetime=="permanent"), ViewState.dice.Count, ViewBindings, ViewState.isDebug)
                .ToDictionary(row => row.handId);
            int handCount = ids.Count(id => rows[id].category != "color");
            int handRows = Mathf.CeilToInt(handCount/3f);
            int gridRows = handRows + Mathf.CeilToInt((ids.Length-handCount)/3f);
            float height = Mathf.Min(122, Mathf.Floor((642-8*(gridRows-1)-14)/gridRows));
            var grid = UiKit.Rect(paper,"StudyList",40,100,980,650);
            if (handCount > 0 && handCount < ids.Length)
                UiKit.Box(grid,"ColorDivider114",8,handRows*(height+8)+1,950,2,UiKit.Muted);
            for (int i=0; i<ids.Length; i++)
            {
                string id=ids[i];
                var row=rows[id];
                bool color=row.category=="color", selectable=Session.GetStudyPrice(id)<=ViewState.gold;
                int index=color?i-handCount:i;
                float y=(index/3+(color?handRows:0))*(height+8)+(color?14:0);
                var tile=PickerCell114(grid,"StudyBuy"+id,new Rect((index%3)*326,y,316,height),selected==id,()=>StudyPicker114(id));
                HandPattern14(tile,id,color,new Rect(11,18,62,54));
                var face=tile.Find("Face").GetComponent<Image>();
                string notNow=HandNotPlayableText113(id);
                if (notNow!=null) face.color=Color.Lerp(Color.white,UiKit.Muted,.23f);
                var ink=LabelOn11(face,UiKit.Ink);
                var warning=ThemeId11==GameTheme.DefaultId ? UiKit.Danger : LabelOn11(face,UiKit.Danger);
                PickerText114(tile,"StudyName"+id,NameOf(id),new Rect(83,4,147,36),22,ink,true,true);
                PickerText114(tile,"StudyLevel"+id,"Lv."+row.level+" → Lv."+(row.level+1),new Rect(82,35,notNow==null?184:116,36),19.5f,ink,singleLine:true);
                int price=Session.GetStudyPrice(id);
                string delta=StudyChange114(row)+(selectable?"":" · 还差 "+(price-ViewState.gold));
                PickerText114(tile,"StudyChange"+id,delta,new Rect(16,height-46,284,35),19.5f,ink,singleLine:true);
                if(notNow!=null) PickerText114(tile,"StudyBlocked"+id,"现在打不出",new Rect(203,36,104,36),19.5f,warning,singleLine:true);
                PickerPrice114(tile,"StudyPrice"+id,price,234,6,selectable ? ink : warning,70);
            }
            var info=UiKit.PaperFrame(paper,"StudyDetail114",1030,100,524,650,UiKit.Paper);
            var choice=rows[selected];
            var textColor=LabelOn11(info,UiKit.Ink);
            HandPattern14(info,selected,choice.category=="color",new Rect(70,32,384,122));
            PickerText114(info,"StudyTitle114",choice.displayName,new Rect(38,164,450,55),34,textColor,true);
            PickerText114(info,"StudyLevel114","Lv."+choice.level+" → Lv."+(choice.level+1),new Rect(38,227,450,40),23,textColor);
            int firstLevel = Mathf.Clamp(choice.level-7,0,Mathf.Max(0,choice.maxLevel-8));
            for (int i=0; i<8; i++)
            {
                UiKit.Box(info,"Level"+i,38+i*53,276,45,12,firstLevel+i<choice.level?UiKit.Teal:UiKit.Caption(UiKit.Muted));
                if(firstLevel+i==choice.level) UiKit.Outline(info,"NextLevel114",37+i*53,275,47,14,UiKit.Gold,2);
            }
            PickerText114(info,"StudyEffect114",(choice.category=="color"?"":"牌型倍率 ")+StudyChange114(choice),new Rect(38,310,450,47),25,textColor,true);
            PickerText114(info,"StudyCondition114",choice.condition,new Rect(38,366,450,80),23,textColor);
            int quote=Session.GetStudyPrice(selected);
            PickerText114(info,"StudyQuote114","价格 "+quote+"（含指定加价 "+Config.shop.selfStudyPremium+"）· 你有 "+ViewState.gold,
                new Rect(38,456,450,55),21,textColor);
            bool canBuy=left>0&&quote<=ViewState.gold&&!Session.HasPendingSave&&!Session.IsLootPending&&!IsBusy;
            Primary16(info,"StudyConfirm114","升级 · "+quote+" 金币",38,524,448,70,()=>{
                if (!modal || modalIdentity07 != "study114" || revision != studyPickerRevision114 ||
                    !canBuy || IsBusy || Session.HasPendingSave || Session.ActionSequence != quotedSequence) return;
                ++studyPickerRevision114;
                CloseModal();
                Send(new SessionCommand { kind=CommandKind.Study, handId=selected });
            },canBuy);
            PickerText114(info,"StudyRemaining114","本店还剩 "+left+" 次",new Rect(38,601,450,34),19.5f,textColor);
        }

        private string StudyChange114(HandbookRow row)
        {
            if(row.category=="color") return ColorUpgrade111(row.handId,row.level);
            int next=HandEvaluator.Multiplier100(Config.Hand(row.handId),row.level+1,row.maxLevel);
            return "×"+Factor(row.currentMult100)+" → ×"+Factor(next);
        }

        private static float PlaceCustomRow114(TextMeshProUGUI label, float top, float bottom, float writableTop)
        {
            CenterLabelInk24(label, top, bottom);
            if (!GlyphBox11(label, out var ink)) return writableTop;
            var rect = label.rectTransform;
            float inkTop = -rect.anchoredPosition.y + ink.yMin;
            float down = Mathf.Max(0, writableTop - inkTop);
            rect.anchoredPosition += Vector2.down * down;
            return inkTop + down + ink.height;
        }

        private void CustomPicker114(string selected = null)
        {
            var options=Session.CustomDieUpgradeOptions();
            var paper=PickerPaper114("自选改造 · 本店还剩 "+Session.CustomDieUpgradesRemaining+" 次","custom114");
            if(options.Length==0)
            {
                PickerText114(paper,"NoCustom111","现在没有可以自选的改造。",new Rect(40,140,1460,100),28,UiKit.Ink);
                return;
            }
            selected=selected??options.FirstOrDefault(o=>o.error==null)?.upgradeId??options[0].upgradeId;
            var grid=UiKit.Rect(paper,"CustomUpgradeList111",40,100,980,650);
            // At the smallest GameViews the enlarged two-line body needs more paper below
            // descenders. The fifth cell still ends at 646, inside the 650-unit grid.
            float cellHeight=122+Mathf.Clamp(UiKit.ReadableSize114(19.5f)-19.5f,0,4);
            for(int i=0;i<options.Length;i++)
            {
                var option=options[i];string id=option.upgradeId;
                var tile=PickerCell114(grid,"CustomBuy"+id,new Rect(i%2*492,i/2*130,480,cellHeight),selected==id,()=>CustomPicker114(id));
                var art=UiKit.Box(tile,"Icon_"+id,12,12,91,91,Color.white).GetComponent<Image>();
                art.sprite=CompactIcon13(id);art.preserveAspect=true;
                var face=tile.Find("Face").GetComponent<Image>();
                var ink=LabelOn11(face,UiKit.Ink);
                var warning=ThemeId11==GameTheme.DefaultId ? UiKit.Danger : LabelOn11(face,UiKit.Danger);
                string reason=CustomUpgradeReason111(option);
                var name=PickerText114(tile,"CustomName"+id,NameOf(id),new Rect(112,0,278,48),24,ink,true);
                // Use the actual top of this theme's paper, then keep the subsequent ink bands disjoint.
                float nameBottom=PlaceCustomRow114(name,8,35,FrameInsets11(face).w+1);
                PickerPrice114(tile,"CustomPrice"+id,option.price,407,3,ViewState.gold>=option.price ? ink : warning,60);
                string scope=option.maxSelectableFaces==0?"整颗骰子":option.maxSelectableFaces==1?"改 1 面":"改 1 面，可再加 1 面";
                var scopeLabel=PickerText114(tile,"CustomNote"+id,reason??scope,new Rect(112,24,356,48),19.5f,reason==null?ink:warning,singleLine:true);
                float scopeBottom=PlaceCustomRow114(scopeLabel,33,59,nameBottom+1);
                var wording=PickerText114(tile,"CustomShort"+id,ShortText11(id),new Rect(112,44,356,76),19.5f,ink);
                wording.alignment=TextAlignmentOptions.TopLeft;
                wording.lineSpacing=-34;
                PlaceCustomRow114(wording,60,109,scopeBottom+1);
            }
            var pick=options.First(o=>o.upgradeId==selected);
            var info=UiKit.PaperFrame(paper,"CustomDetail114",1030,100,524,650,UiKit.Paper);
            var textColor=LabelOn11(info,UiKit.Ink);
            PickerText114(info,"CustomTitle114",NameOf(selected),new Rect(34,26,456,60),34,textColor,true);
            var die=ViewState.dice.Where(d=>d.lifetime=="permanent").OrderBy(d=>d.createdSerial).FirstOrDefault(d=>
                pick.maxSelectableFaces==0?Session.IsUpgradeTargetLegal(selected,d.dieId,null):Session.LegalUpgradeFaces(selected,d.dieId).Length>0);
            if(die!=null)
            {
                string[] faces=pick.maxSelectableFaces==0?Array.Empty<string>():Session.LegalUpgradeFaces(selected,die.dieId).Take(1).ToArray();
                var offer=new ShopOffer {contentId=selected,category="die_upgrade"};
                BeforeAfter114(info,offer,die,faces,34,114,456,160,true);
            }
            else PickerText114(info,"NoTarget114","没有能改造的目标",new Rect(38,135,450,100),24,textColor);
            PickerText114(info,"CustomEffect114",ShortText11(selected),new Rect(38,334,448,96),24,textColor);
            string unavailable=CustomUpgradeReason111(pick);
            PickerText114(info,"CustomQuote114",unavailable??("价格 "+pick.price+" · 你有 "+ViewState.gold),new Rect(38,454,448,52),22,unavailable==null?textColor:UiKit.Danger);
            Primary16(info,"CustomConfirm114","选这项 · "+pick.price+" 金币",38,532,448,70,()=>BeginCustomFacePick14(selected),
                unavailable==null&&!IsBusy&&!Session.HasPendingSave);
        }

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

    // Lives on the pooled picker paper. Deactivating the paper restores its background immediately.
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

        // A label's enclosing font metrics can graze the paper even when the last painted
        // stroke does not. Give a one-line word a clear edge inside its own writing area.
        private bool ClearSideEdge(TextMeshProUGUI label, Rect paper, Rect word, Rect inLabel, Matrix4x4 toPaper)
        {
            if (label.textInfo.lineCount != 1 || word.yMin < paper.yMin || word.yMax > paper.yMax) return false;
            var rootCanvas = label.canvas.rootCanvas;
            var pixel = 1f / Mathf.Max(.001f, rootCanvas.scaleFactor);
            float shift;
            if (word.xMin < paper.xMin && word.xMax >= paper.xMin - pixel)
                shift = paper.xMin - pixel - word.xMax;
            else if (word.xMax > paper.xMax && word.xMin <= paper.xMax + pixel)
                shift = paper.xMax + pixel - word.xMin;
            else return false;
            float axis = toPaper.MultiplyVector(Vector3.right).x;
            if (Mathf.Abs(axis) < .001f) return false;
            float advance = shift / axis;
            // Keep a local adjustment to at most a quarter em, with the full glyphs
            // still inside the original TMP writing rectangle, including its margins.
            var rect = label.rectTransform;
            if (Mathf.Abs(advance) > label.fontSize * .25f ||
                inLabel.xMin + advance < rect.rect.xMin + label.margin.x ||
                inLabel.xMax + advance > rect.rect.xMax - label.margin.z) return false;
            var original = rect.localPosition;
            rect.position += rect.TransformVector(Vector3.right * advance);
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
            foreach (var label in shop.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (!label.isActiveAndEnabled || label.canvasRenderer.cull || string.IsNullOrWhiteSpace(label.text)) continue;
                if (label.havePropertiesChanged || label.textInfo.characterCount == 0) label.ForceMeshUpdate();
                var transformToPaper = paper.worldToLocalMatrix * label.transform.localToWorldMatrix;
                bool covered = false, exposed = false, hasInk = false;
                Vector2 min = Vector2.zero, max = Vector2.zero;
                float localMin = 0, localMax = 0;
                for (int i = 0; i < label.textInfo.characterCount; i++)
                {
                    var glyph = label.textInfo.characterInfo[i];
                    if (!glyph.isVisible || glyph.fontAsset == null || glyph.textElement?.glyph == null) continue;
                    Rect ink = GlyphOnPaper(glyph, transformToPaper);
                    Rect local = GlyphOnPaper(glyph, Matrix4x4.identity);
                    min = hasInk ? Vector2.Min(min, ink.min) : ink.min;
                    max = hasInk ? Vector2.Max(max, ink.max) : ink.max;
                    localMin = hasInk ? Mathf.Min(localMin, local.xMin) : local.xMin;
                    localMax = hasInk ? Mathf.Max(localMax, local.xMax) : local.xMax;
                    hasInk = true;
                    covered |= paper.rect.Overlaps(ink);
                    exposed |= ink.xMin < paper.rect.xMin || ink.yMin < paper.rect.yMin ||
                        ink.xMax > paper.rect.xMax || ink.yMax > paper.rect.yMax;
                }
                if (!covered || !exposed) continue;
                var word = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                if (ClearSideEdge(label, paper.rect, word, Rect.MinMaxRect(localMin, 0, localMax, 0), transformToPaper)) continue;
                var group = UiKit.Component<CanvasGroup>(label.gameObject);
                suppressed.Add((group, group.alpha));
                group.alpha = 0;
            }
        }
    }
}
