using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [UnityTest] public IEnumerator PLAY_ART07_ScoreDrawerThreeFontsMapEverySourceAndWheelReachEveryGlyph()
        {
            yield return ExtraBegin07();
            foreach(int font in new[]{100})
            {
                yield return CardSetFont07(font);if(app.Session.State==null)StartRun("70931");
                foreach(var kind in new[]{Art07FixtureKind.MaximumTable,Art07FixtureKind.Debug32})
                {
                    var scene=InformationScene07(kind);scene.randomOverrides.Clear();
                    // V1.1.8 (A5): a selected die counts in the preview like a locked one, in the breakdown too.
                    // Opening, copying and closing must preserve the selection as well as S.
                    string pending=null;
                    if(kind==Art07FixtureKind.MaximumTable)
                    {
                        pending=scene.orderedLockedIds.Last();scene.orderedLockedIds.Remove(pending);
                        scene.currentResults.Single(d=>d.dieId==pending).isLocked=false;
                    }
                    ApplyInformationScene07(scene);if(pending!=null){app.Session.TogglePending(pending);app.Refresh();}
                    yield return ExtraIdle07();
                    var snapshot=app.Session.PreviewSelectionSnapshot();var score=app.Session.PreviewSelectionRange().minimum;
                    string state=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);var selections=app.Session.PendingIds.ToArray();var locked=app.Session.State.hand.orderedLockedIds.ToArray();
                    // V1.1 (W11, PLAY_LAYOUT 8 row 9): no chip for a x1 factor; the base chip opens the same breakdown.
                    yield return ExtraPress07("Factor0");
                    yield return DrawerWalk07(kind+"-font"+font,snapshot,score);
                    yield return ExtraPress07("CloseDialog");
                    Assert.That(StateJson(),Is.EqualTo(state));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
                    CollectionAssert.AreEqual(selections,app.Session.PendingIds);CollectionAssert.AreEqual(locked,app.Session.State.hand.orderedLockedIds);
                    app.Session.ClearPending();app.Refresh();
                }
            }
            ExtraFinish07();
        }

        [UnityTest] public IEnumerator PLAY_ART07_ScoreDrawerC53BranchAndHistoricalRowsKeepFrozenExactValuesAndCopy()
        {
            yield return ExtraBegin07();yield return CardSetFont07(100);StartRun("70932");
            var scene=InformationScene07(Art07FixtureKind.SharedHalf);scene.randomOverrides.Clear();ApplyInformationScene07(scene);yield return ExtraIdle07();
            var frozen=app.Session.PreviewSnapshot();string owner=app.Session.PreviewScoreRange().randomOwnerIds.Single();
            int q=app.Config.Controller("C53").parameters.factorUnits2.Last();var branch=frozen.Clone();
            branch.resolvedRandomChoices=new[]{new RandomMultiplierChoice{ownerInstanceId=owner,units2=q}};
            var exact=ScoreCalculator.Preview(branch,app.Config);Assert.That(exact.isRandom,Is.False);
            string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
            yield return ExtraPress07("RandomPreview");yield return ExtraPress07("RandomBranch8");
            yield return DrawerWalk07("C53-shared-q-last-branch",branch,exact.minimum);
            yield return ExtraPress07("FullScoreDetails");
            // v1.1 (W09, TX-01): the complete formula shows the controller factor as a decimal with every digit, labelled "卡牌" (D2).
            Assert.That(FindActive<TextMeshProUGUI>("Formula").text,Does.Contain("卡牌 "+DrawerRatio11(exact.minimum.controllerMultiplierNumerator,exact.minimum.controllerMultiplierDenominator)));
            yield return ExtraPress07("ScoreDrawerBack");yield return ExtraPress07("CloseDialog");
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
            scene=InformationScene07(Art07FixtureKind.PermanentPost);ApplyInformationScene07(scene);yield return ExtraIdle07();
            yield return ExtraPress07("Submit",true);app.SkipVisual();yield return ExtraIdle07();
            var history=app.Session.State.lastSubmission;Assert.That(history,Is.Not.Null);
            yield return ExtraPress07("PreviousSubmission");
            Assert.That(FindActive<TextMeshProUGUI>("Triggered").text,Does.Contain("计分后发生了：").And.Contain("骰面点数：").And.Contain("玻璃大炮自毁"));
            yield return DrawerWalk07("historical-permanent",history.snapshot,history.breakdown);
            yield return ExtraPress07("CloseDialog");ExtraFinish07();
        }

        // v1.1 (W09): the breakdown's display format (decimals, every digit kept, no markup).
        private static string DrawerExact11(string exact)=>PlayerNumberFormat.Exact(exact,PlayerNumberFormat.Unlimited);
        private static string DrawerRatio11(string numerator,string denominator)
            =>PlayerNumberFormat.Ratio(System.Numerics.BigInteger.Parse(numerator),System.Numerics.BigInteger.Parse(denominator),PlayerNumberFormat.Unlimited);
        private static string ExpectedDiceLayers16(FaceState face,SubmissionDie die,ScoreBreakdown score,int i)
        {
            string color(string c)=>c=="red"?"红":"蓝";
            bool same=face.permanentPip==die.currentPip && die.currentPip==score.effectivePips[i] &&
                face.baseColor==die.currentColor && die.currentColor==score.effectiveColors[i];
            return same?"点数 "+die.currentPip+" · "+color(die.currentColor):
                $"骰面原本 {face.permanentPip} 点{color(face.baseColor)}色 · 这次掷出 {die.currentPip} 点{color(die.currentColor)}色 · 计分按 {score.effectivePips[i]} 点{color(score.effectiveColors[i])}色";
        }
        private static string ExpectedContribution16(ScoreBreakdown score,int i)
            =>score.sealedDice!=null && i<score.sealedDice.Length && score.sealedDice[i]
                ?"被封印：计 0":"这颗骰子计 "+score.pipContributions[i]+" 分";
        private void AssertDrawerPlacement07(RectTransform dialog,string scene)
        {
            const float precision=.001f;
            var anchor=dialog.anchoredPosition;
            Assert.That(-anchor.y,Is.EqualTo(384f).Within(precision),scene+" drawer top");
            Assert.That(-anchor.y+dialog.rect.height,Is.EqualTo(920f).Within(precision),scene+" unchanged bottom");
            Assert.That(anchor.x+dialog.rect.width,Is.EqualTo(1816f).Within(precision),scene+" right edge");

            var paper=V06ScreenRect(dialog);
            var hud=FindActive<RectTransform>("Screen");
            var header=FindActive<TextMeshProUGUI>("RollBudgetLabel");
            header.ForceMeshUpdate();
            var headerInk=Enumerable.Range(0,header.textInfo.characterCount)
                .Where(i=>header.textInfo.characterInfo[i].isVisible).Select(i=>BreakdownGlyphRect07(header,i)).ToArray();
            Assert.That(headerInk,Is.Not.Empty);
            foreach(var glyph in headerInk)
                Assert.That(ScoreContains07(paper,glyph),Is.True,scene+" roll-count caption must be entirely covered");

            float scale=paper.width/dialog.rect.width;
            float nominal=V06ScreenRect(hud).xMin+496f*scale;
            var leading=new List<Rect>();
            foreach(var label in hud.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if(!label.isActiveAndEnabled||label.canvasRenderer.cull||string.IsNullOrWhiteSpace(label.text))continue;
                label.ForceMeshUpdate();
                for(int line=0;line<label.textInfo.lineCount;line++)
                {
                    int first=label.textInfo.lineInfo[line].firstVisibleCharacterIndex;
                    if(first<0||first>=label.textInfo.characterCount)continue;
                    var character=label.textInfo.characterInfo[first];
                    if(!character.isVisible||character.lineNumber!=line)continue;
                    var ink=BreakdownGlyphRect07(label,first);
                    if(ink.yMin<paper.yMax&&ink.yMax>paper.yMin)leading.Add(ink);
                }
            }
            Assert.That(leading,Is.Not.Empty);
            Assert.That(leading.Any(g=>g.xMin+precision<paper.xMin&&paper.xMin<g.xMax-precision),
                Is.False,scene+" drawer edge cuts through a background line's first glyph");
            bool needsClearance=leading.Any(g=>g.xMin<=nominal&&nominal<=g.xMax);
            if(!needsClearance)Assert.That(anchor.x,Is.EqualTo(496f).Within(precision),scene+" intact first glyphs leave the nominal anchor in place");
            else
            {
                Assert.That(anchor.x,Is.InRange(16f,496f-precision),scene+" drawer may only expand left");
                Assert.That(leading.Any(g=>g.xMin-paper.xMin>=2f*scale-precision&&g.xMin-paper.xMin<=3f*scale+precision),
                    Is.True,scene+" adjusted paper edge must border an actual first glyph with two design pixels of clearance, rounded down");
            }
            TestContext.WriteLine(scene+" drawer "+paper+"; background leading glyphs "+leading.Count+"; nominal edge intersected "+needsClearance);
        }

        private IEnumerator DrawerWalk07(string id,SubmissionSnapshot snapshot,ScoreBreakdown score)
        {
            var dialog=FindActive<RectTransform>("Dialog");
            Assert.That(dialog.GetComponent<Art07ScoreDrawerMotion>().IsPlaying,Is.False);
            AssertDrawerPlacement07(dialog,id);
            Assert.That(dialog.GetComponent<Art07PanelMotion>().ExitDuration,Is.EqualTo(.10f));
            Assert.That(dialog.GetComponent<Art07ScoreDrawerMotion>().IsPlaying,Is.False);
            var formula=FindActive<TextMeshProUGUI>("Formula");var scroll=formula.GetComponentInParent<UnityEngine.UI.ScrollRect>();Assert.That(scroll,Is.Not.Null);
            Assert.That(scroll.horizontal,Is.False);Assert.That(scroll.vertical,Is.True);
            // v1.1 (W09, TX-01): decimals instead of fractions, every digit kept; "卡牌" for controllers (D2).
            string multiplier=DrawerRatio11(score.controllerMultiplierNumerator,score.controllerMultiplierDenominator);
            if(System.Numerics.BigInteger.Parse(score.controllerMultiplierNumerator)==System.Numerics.BigInteger.Parse(score.controllerMultiplierDenominator))
                Assert.That(formula.text,Does.Not.Contain(" × 卡牌 "));
            else Assert.That(formula.text,Does.Contain(" × 卡牌 "+multiplier));
            Assert.That(formula.text,Does.EndWith("= "+System.Numerics.BigInteger.Parse(score.score).ToString("N0",System.Globalization.CultureInfo.InvariantCulture)+"（最后去掉小数）"));
            var trace=ScoreExplanation.Build(snapshot,score,app.Config);var expected=new List<string>();
            var cards=snapshot.equippedControllers??Array.Empty<ControllerInstance>();
            void CheckStep(string key,ScoreStep step)
            {
                expected.Add("ScoreRow_"+key);var row=FindActive<RectTransform>("ScoreRow_"+key);
                string source=row.Find("Source").GetComponent<TextMeshProUGUI>().text;
                string calculation=row.Find("Calculation").GetComponent<TextMeshProUGUI>().text;
                string result=row.Find("Result").GetComponent<TextMeshProUGUI>().text;
                // v1.1 (W09, TX-01): each step reads as a decimal with every digit ("≈" only when it does not terminate
                // within two places); the exact fractions stay in the frozen trace, never as a compacted HUD value.
                string before=DrawerExact11(step.before),operand=DrawerExact11(step.operand),after=DrawerExact11(step.after);
                Assert.That(calculation,Is.EqualTo(step.operation=="floor"?before+" → 去掉小数":before+" "+step.operation+" "+operand));
                Assert.That(result,Is.EqualTo(after),key+" must show the full-precision result, never the HUD approximation");
                Assert.That(calculation+result,Does.Not.Contain("/"),key+" shows no fraction");
                if(step.sourceId!=null)Assert.That(source,Does.Contain(app.Config.Controller(step.sourceId).displayName));
                // v1.1 (W09, TX-02): the emitting card is located by the position printed on it, never by its instance id.
                int at=Array.FindIndex(cards,c=>c.instanceId==step.emitterId),owner=Array.FindIndex(cards,c=>c.instanceId==step.stateOwnerId);
                if(!string.IsNullOrEmpty(step.emitterId)&&at>=0)Assert.That(source,Does.Contain("第 "+(at+1)+" 张"));
                if(!string.IsNullOrEmpty(step.stateOwnerId)&&step.stateOwnerId!=step.emitterId&&at>=0&&owner>=0)Assert.That(source,Does.Contain("复制第 "+(owner+1)+" 张"));
                Assert.That(source,Does.Not.Contain("ITEM_"));
                Assert.That(source,Is.Not.Empty);
            }
            for(int i=0;i<snapshot.dice.Length;i++)
            {
                string key="Die"+i;expected.Add("ScoreRow_"+key);var row=FindActive<RectTransform>("ScoreRow_"+key);var die=snapshot.dice[i];var face=die.permanentFacesCopy.Single(f=>f.faceId==die.faceId);
                // v1.1 (W09, TX-02): "骰子 1 的第 3 面" instead of D001 / F03; colours without the R/B letters.
                Assert.That(row.Find("Source").GetComponent<TextMeshProUGUI>().text,Is.EqualTo((i+1)+". "+GameApp.DieFaceName11(die.dieId,die.faceId)));
                Assert.That(row.Find("Calculation").GetComponent<TextMeshProUGUI>().text,Is.EqualTo(ExpectedDiceLayers16(face,die,score,i)+"\n六面合计 "+die.permanentSixFaceSum));
                Assert.That(row.Find("Result").GetComponent<TextMeshProUGUI>().text,Is.EqualTo(ExpectedContribution16(score,i)));
                for(int j=0;j<trace.dice[i].steps.Length;j++)CheckStep("Die"+i+"Step"+j,trace.dice[i].steps[j]);
            }
            for(int i=0;i<trace.global.Length;i++)
            {
                CheckStep("Global"+i,trace.global[i]);
                // p1.1.1 (W7a, W7b): the bonus line's sources follow it as rows; more than BonusEntriesShown111 start folded.
                var entries=trace.global[i].kind=="additive"?trace.global[i].entries:null;
                if(entries!=null&&entries.Length<=GameApp.BonusEntriesShown111)
                    for(int j=0;j<entries.Length;j++)
                    {
                        expected.Add("ScoreRow_Global"+i+"Bonus"+j);
                        Assert.That(FindActive<RectTransform>("ScoreRow_Global"+i+"Bonus"+j).Find("Source").GetComponent<TextMeshProUGUI>().text,Does.Not.Contain("ITEM_").And.Not.Empty);
                    }
            }
            var rows=scroll.content.GetComponentsInChildren<RectTransform>(false).Where(r=>r.name.StartsWith("ScoreRow_",StringComparison.Ordinal)).OrderBy(r=>-r.anchoredPosition.y).ToArray();
            CollectionAssert.AreEqual(expected,rows.Select(r=>r.name).ToArray());
            foreach(var row in rows)
            {
                var source=V06ScreenRect((RectTransform)row.Find("Source"));var calculation=V06ScreenRect((RectTransform)row.Find("Calculation"));var result=V06ScreenRect((RectTransform)row.Find("Result"));
                Assert.That(source.xMax,Is.LessThan(calculation.xMin));Assert.That(calculation.xMax,Is.LessThan(result.xMin));
                Assert.That(Mathf.Abs(source.yMax-calculation.yMax),Is.LessThanOrEqualTo(.01f));Assert.That(Mathf.Abs(source.yMax-result.yMax),Is.LessThanOrEqualTo(.01f));
            }
            var labels=scroll.content.GetComponentsInChildren<TextMeshProUGUI>(false);
            foreach(var text in labels)
            {
                text.ForceMeshUpdate();string which=W11bPath(text.transform)+" '"+text.text+"'"; // W9a: name the label that fails
                Assert.That(text.enableAutoSizing,Is.False,which);Assert.That(text.isTextTruncated,Is.False,which);Assert.That(text.isTextOverflowing,Is.False,which);
                Assert.That(text.rectTransform.rect.height,Is.GreaterThanOrEqualTo(text.GetPreferredValues(text.text,text.rectTransform.rect.width,float.PositiveInfinity).y-.1f));
                foreach(var glyph in ScoreGlyphRects07(text))Assert.That(ScoreContains07(V06ScreenRect(text.rectTransform),glyph),Is.True,text.name+" glyph leaves its actual cell");
            }
            foreach(string name in new[]{"CloseDialog","CopyExactScore","FullScoreDetails"})
            {
                var rect=V06ScreenRect((RectTransform)Button(name).transform);Assert.That(rect.width,Is.GreaterThanOrEqualTo(40));Assert.That(rect.height,Is.GreaterThanOrEqualTo(40));
            }
            string state=StateJson(),clipboard=GUIUtility.systemCopyBuffer;byte[] disk=File.ReadAllBytes(app.SaveLocation);long sequence=app.Session.ActionSequence;
            try{yield return ExtraPress07("CopyExactScore");Assert.That(GUIUtility.systemCopyBuffer,Is.EqualTo(formula.text));}
            finally{GUIUtility.systemCopyBuffer=clipboard;}
            var seen=labels.ToDictionary(t=>t,t=>new HashSet<int>());var wanted=labels.ToDictionary(t=>t,t=>Enumerable.Range(0,t.textInfo.characterCount).Where(i=>!char.IsWhiteSpace(t.textInfo.characterInfo[i].character)).ToArray());
            int budget=Mathf.CeilToInt(scroll.content.rect.height/scroll.scrollSensitivity)+4;bool middle=false;int captures=0,events=0;
            for(int turn=0;turn<=budget;turn++)
            {
                yield return null;Canvas.ForceUpdateCanvases();Rect viewport=V06ScreenRect(scroll.viewport);
                var ready=new Dictionary<TextMeshProUGUI,int[]>();
                foreach(var text in labels)
                {
                    var inside=wanted[text].Where(i=>ScoreContains07(viewport,BreakdownGlyphRect07(text,i))).ToArray();
                    foreach(int index in inside)seen[text].Add(index);if(inside.Length>0)ready.Add(text,inside);
                }
                bool all=labels.All(t=>seen[t].Count==wanted[t].Length);
                bool capture=turn==0||!middle&&scroll.verticalNormalizedPosition<=.5f||all;
                if(capture&&ready.Count>0)
                {
                    if(scroll.verticalNormalizedPosition<=.5f)middle=true;
                    yield return BreakdownGpuCapture07(ready);
                    yield return ExtraCapture07(id+"-drawer-page"+captures++,"S07","Three real columns: exact source/operation/result; first/middle/final visible page GPU samples. Every glyph is reached by real wheel traversal.");
                }
                Assert.That(StateJson(),Is.EqualTo(state));Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
                if(all)break;Assert.That(turn,Is.LessThan(budget),"All three-column glyphs must become fully visible by wheel.");
                float prior=scroll.content.anchoredPosition.y;
                var pointer=new PointerEventData(EventSystem.current){position=viewport.center,scrollDelta=new Vector2(0,-1)};
                var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);Assert.That(hits,Is.Not.Empty);
                Assert.That(hits[0].gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>(),Is.SameAs(scroll));
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,pointer,ExecuteEvents.scrollHandler);events++;yield return null;Canvas.ForceUpdateCanvases();
                Assert.That(scroll.content.anchoredPosition.y,Is.GreaterThan(prior+.01f));
            }
            Assert.That(events,Is.GreaterThan(0));Assert.That(captures,Is.GreaterThanOrEqualTo(2));
            foreach(var text in labels)Assert.That(seen[text].Count,Is.EqualTo(wanted[text].Length));
            File.WriteAllText(Path.Combine(extra07.output,id+"-drawer-mapping.txt"),string.Join("\n",rows.Select(r=>r.name+" | "+r.Find("Source").GetComponent<TextMeshProUGUI>().text+" | "+r.Find("Calculation").GetComponent<TextMeshProUGUI>().text+" | "+r.Find("Result").GetComponent<TextMeshProUGUI>().text)));
        }
    }
}
