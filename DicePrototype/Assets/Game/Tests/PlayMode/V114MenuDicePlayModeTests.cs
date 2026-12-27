using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class FloorShape114 { public string theme; public Vector2[] corners; }
        [Serializable] private sealed class FloorList114 { public FloorShape114[] trays; }

        private static float Cross114(Vector2 a,Vector2 b,Vector2 p) =>
            (b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x);

        private static Vector2[] Hull114(IEnumerable<Vector2> vertices)
        {
            var ordered=vertices.Distinct().OrderBy(p=>p.x).ThenBy(p=>p.y).ToArray();
            List<Vector2> Chain(IEnumerable<Vector2> input)
            {
                var chain=new List<Vector2>();
                foreach(var point in input)
                {
                    while(chain.Count>=2 && Cross114(chain[chain.Count-2],chain[chain.Count-1],point)<=0)
                        chain.RemoveAt(chain.Count-1);
                    chain.Add(point);
                }
                chain.RemoveAt(chain.Count-1);return chain;
            }
            return Chain(ordered).Concat(Chain(ordered.Reverse())).ToArray();
        }

        private static float Gap114(Vector2[] a,Vector2[] b)
        {
            bool Separates(Vector2[] poly)
            {
                for(int i=0;i<poly.Length;i++)
                {
                    Vector2 edge=poly[(i+1)%poly.Length]-poly[i],axis=new Vector2(edge.y,-edge.x);
                    float loA=a.Min(p=>Vector2.Dot(axis,p)),hiA=a.Max(p=>Vector2.Dot(axis,p));
                    float loB=b.Min(p=>Vector2.Dot(axis,p)),hiB=b.Max(p=>Vector2.Dot(axis,p));
                    if(loA>hiB || loB>hiA)return true;
                }
                return false;
            }
            if(!Separates(a)&&!Separates(b))return 0;
            float FromTo(Vector2[] from,Vector2[] to)
            {
                float best=float.PositiveInfinity;
                foreach(var p in from)for(int i=0;i<to.Length;i++)
                {
                    Vector2 start=to[i],edge=to[(i+1)%to.Length]-start;
                    float t=Mathf.Clamp01(Vector2.Dot(p-start,edge)/edge.sqrMagnitude);
                    best=Mathf.Min(best,Vector2.Distance(p,start+t*edge));
                }
                return best;
            }
            return Mathf.Min(FromTo(a,b),FromTo(b,a));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_MENU01_DefaultRealDiceStayInsideTrayClearOfAllFourCards()
        {
            string theme = geometryTheme114 ?? ReviewTheme114;
            app.ApplyTheme11(theme);
            var floors=Resources.Load<TextAsset>("MenuArt17/floor");
            Assert.That(floors,Is.Not.Null);
            var floor=JsonUtility.FromJson<FloorList114>(floors.text).trays.Single(t=>t.theme==theme).corners;
            Assert.That(floor,Has.Length.EqualTo(4));
            Vector2 Design(Vector2 screen)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(app.table.designRoot,screen,null,out var local);
                return new Vector2(local.x,-local.y);
            }
            foreach(bool saved in new[]{false,true})
            {
                if(saved)
                {
                    StartRun("114101");Click("Pause");Click("MainMenu");
                }
                yield return Art073Settle(.65f);
                yield return DiceShot114(saved?"menu-saved":"menu-empty");
                Canvas.ForceUpdateCanvases();
                var felt = GameObject.Find("Art07Felt").GetComponent<Renderer>();
                var properties = new MaterialPropertyBlock();
                felt.GetPropertyBlock(properties);
                var tray = Resources.Load<Texture2D>("MenuArt17/" + theme);
                Assert.That(tray, Is.Not.Null, theme);
                Assert.That(felt.enabled && felt.gameObject.activeInHierarchy, Is.True);
                Assert.That(properties.GetFloat("_ShowMenuTray17"), Is.EqualTo(1));
                Assert.That(properties.GetTexture("_MenuTray17"), Is.SameAs(tray), "Displayed tray and floor must belong to the same theme");
                TestContext.WriteLine("theme=" + theme + " saved=" + saved + " tray=" + tray.name + " " + tray.width + "x" + tray.height);
                var backs = new[] { 0, 3 }.Select(i =>
                    FindActive<RectTransform>("MenuCardBack"+i).Find("PrintedCardBack").GetComponent<UnityEngine.UI.Image>()).ToArray();
                Assert.That(backs.All(b => b.depth >= 0 && !b.canvasRenderer.cull), Is.True, "Both printed card backs are drawn.");
                int backDepth = backs.Max(b => b.depth);
                var cards=new Vector2[4][];
                for(int i=0;i<4;i++)
                {
                    var c=FindActive<RectTransform>("MenuCardBack"+i);
                    if (i == 1 || i == 2)
                    {
                        string id = i == 1 ? "C48" : "C29";
                        Assert.That(c.Find("Icon_" + id), Is.Not.Null);
                        Assert.That(c.Find("Name").GetComponent<TextMeshProUGUI>().text, Is.EqualTo(app.Config.Controller(id).displayName));
                        var chip = c.Find("ValueBadge13") as RectTransform;
                        Assert.That(chip, Is.Not.Null, id);
                        var state = c.Find("State")?.GetComponent<TextMeshProUGUI>();
                        Assert.That(state?.text, Is.EqualTo(i == 1 ? "基础分 +15" : "顺子 4 连"));
                        var body = c.Find("ShortText11")?.GetComponent<TextMeshProUGUI>();
                        Assert.That(body?.text.Replace("\n", ""), Is.EqualTo(i == 1 ? "提交栏每空1格" : "4个连号就算顺子"));
                        foreach (string label in new[] { "Name", "Icon_" + id, "State", "ShortText11" })
                        {
                            var graphic = c.Find(label).GetComponent<UnityEngine.UI.Graphic>();
                            Assert.That(graphic.depth, Is.GreaterThan(backDepth), id + "/" + label + " is in front of both printed backs.");
                        }
                        var chipBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(c, chip);
                        var bodyBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(c, body.rectTransform);
                        Assert.That(chipBounds.min.y, Is.GreaterThanOrEqualTo(bodyBounds.max.y - .01f), id + " badge above its short text");
                    }
                    var corners=new Vector3[4];c.GetWorldCorners(corners);
                    cards[i]=corners.Select(v=>Design(RectTransformUtility.WorldToScreenPoint(null,v))).ToArray();
                }
                Assert.That(Gap114(cards[1],cards[2]),Is.InRange(6f,10f),"Front card gap in design units.");
                for(int i=0;i<3;i++)
                {
                    var pose=app.table.GetFaceOrientation("$menu"+i);
                    var hull=Hull114(DieWorldVertices114(pose).Select(v=>Design(app.table.viewCamera.WorldToScreenPoint(v))));
                    Assert.That(hull.Length,Is.GreaterThanOrEqualTo(3));
                    float rim=float.PositiveInfinity;
                    foreach(var p in hull)for(int j=0;j<4;j++)
                    {
                        Vector2 a=floor[j],b=floor[(j+1)%4];
                        rim=Mathf.Min(rim,Cross114(a,b,p)/Vector2.Distance(a,b));
                    }
                    Assert.That(rim,Is.GreaterThanOrEqualTo(12f),"Actual mesh hull of menu die "+i+" inside annotated floor.");
                    var gaps = cards.Select(card => Gap114(hull,card)).ToArray();
                    TestContext.WriteLine("Die " + i + " floor clearance " + rim + ", card clearances " + string.Join(", ", gaps));
                    foreach(var gap in gaps)Assert.That(gap,Is.GreaterThanOrEqualTo(12f),"Clear card-to-die gap, die "+i);
                }
            }
        }
    }
}
