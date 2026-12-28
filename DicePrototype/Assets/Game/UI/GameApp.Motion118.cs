using System;
using System.Collections.Generic;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.8 (docs/specs/v118/DEV_PLAN.md, B3, B4, B5 and B8): coins that fly to the wallet, the banner of a new stage, the
    // light over a full score bar and the hint ring of the main button. Decorative: no raycasts, nothing waits for them, and
    // under reduced motion or the instant speed none of them is shown.
    public sealed partial class GameApp
    {
        private RectTransform motionLayer118;
        private bool Motion118=>!reduced&&!instant07;
        private RectTransform MotionLayer118()
        {
            if(motionLayer118==null)
            {
                motionLayer118=UiKit.Rect(canvas.transform,"MotionLayer118",0,0,1920,1080);
                var group=UiKit.Component<CanvasGroup>(motionLayer118.gameObject);group.blocksRaycasts=false;group.interactable=false;
            }
            if(overlay!=null)motionLayer118.SetSiblingIndex(Math.Max(0,overlay.GetSiblingIndex()-(motionLayer118.GetSiblingIndex()<overlay.GetSiblingIndex()?1:0)));
            return motionLayer118;
        }

        // ---------------------------------------------------------------- coins (B5)
        private Vector2? coinFrom118;
        public int FlyingCoins118{get{int n=0;if(motionLayer118!=null)foreach(Transform t in motionLayer118)if(t.gameObject.activeSelf&&t.name.StartsWith("Coin118_",StringComparison.Ordinal))n++;return n;}}
        /// <summary>Remembers where the gold of this command comes from, before the redraw: the card that is sold.</summary>
        private void RememberCoins118(SessionCommand cmd)
        {
            coinFrom118=null;
            if(cmd==null||!Motion118||inMenu)return;
            string name=cmd.kind==CommandKind.Sell?"Controller_"+cmd.itemInstanceId:null;
            var source=name==null?null:FindTransactionRect07(name)??(cmd.kind==CommandKind.Sell?FindTransactionRect07("ShopItem_"+cmd.itemInstanceId):null);
            if(source!=null)coinFrom118=DesignRect116(source).center;
        }
        private void PresentCoins118(SessionCommand cmd,RunState before,RunState after)
        {
            if(!coinFrom118.HasValue||before==null||after==null)return;
            FlyCoins118(coinFrom118.Value,after.gold-before.gold,0);coinFrom118=null;
        }
        /// <summary>Sends up to eight coins from a point to the wallet of the top bar.</summary>
        private void FlyCoins118(Vector2 from,long gold,float wait)
        {
            if(gold<=0||!Motion118)return;
            var wallet=FindTransactionRect07("MoneyIcon11");if(wallet==null)return;
            var to=DesignRect116(wallet).center;var layer=MotionLayer118();int count=(int)Math.Min(8,gold);float speed=fast?.5f:1;
            for(int i=0;i<count;i++)
            {
                var coin=UiKit.Box(layer,"Coin118_"+i,0,0,34,34,Color.white);var image=coin.GetComponent<Image>();
                image.sprite=UiKit.Template("ui_icon_coin");image.preserveAspect=true;image.raycastTarget=false;
                float side=(i%2==0?1:-1)*(18+i*7);
                UiKit.Component<CoinFlight118>(coin.gameObject).Play(from+new Vector2(side*.5f,(i%3)*8-8),to,side,wait+i*.045f*speed,.52f*speed);
            }
        }

        // ---------------------------------------------------------------- the banner of a new stage (B4)
        private void PresentStageBanner118(SessionCommand cmd,RunState after)
        {
            if(cmd.kind!=CommandKind.StartStage||!Motion118||guide07||after?.stage==null||after.stage.stageKind=="boss")return;
            string label=StageLabel116(after.stage.stageIndex),text=label+" · 目标 "+CompactScore(after.stage.target);
            const float size=44;float w=Mathf.Ceil(PreferredWidth11(text,size,UiKit.TitleFont))+160,h=104;
            var l=L11;float x=l.dice.center.x-w*.5f,y=l.dice.center.y-h*.5f-10;
            var band=Surface11(MotionLayer118(),"StageBanner118",x,y,w,h,"ui_chip_formula",after.stage.stageKind=="pressure"?UiKit.Pressure:UiKit.Panel);
            var words=NoWrap11(UiKit.Text(band,"Text",text,0,0,w,h,size,LabelOn11(band,UiKit.TextColor),TextAlignmentOptions.Center));
            UiKit.Role(words,TextRole.StageNumber);var frame=FrameInsets11(band.GetComponent<Image>());CenterLabelInk24(words,frame.w,h-frame.y);
            UiKit.Component<BannerMotion118>(band.gameObject).Play(new Vector2(x,-y),fast?.6f:1.1f);
        }
        /// <summary>The next command of the player ends the banner at once.</summary>
        private void EndStageBanner118(){if(motionLayer118!=null)motionLayer118.Find("StageBanner118")?.gameObject.SetActive(false);}

        /// <summary>The main menu: no coin and no banner of the run goes on over it.</summary>
        private void EndMotion118(){if(motionLayer118!=null)foreach(Transform t in motionLayer118)t.gameObject.SetActive(false);}

        // ---------------------------------------------------------------- the hint ring of the main button (B8)
        public const float IdleSeconds118=6;
        private float lastInput118;private string mainButton118;
        private static bool AnyInput118()
        {
            var mouse=Mouse.current;var keys=Keyboard.current;var touch=Touchscreen.current;
            return mouse!=null&&(mouse.delta.ReadValue().sqrMagnitude>4||mouse.leftButton.isPressed||mouse.rightButton.isPressed||mouse.scroll.ReadValue().sqrMagnitude>0)
                ||keys!=null&&keys.anyKey.isPressed||touch!=null&&touch.primaryTouch.press.isPressed;
        }
        /// <summary>After six seconds without input a ring breathes around the button that goes on. The shop has none: there is
        /// no hurry to leave it.</summary>
        private void TickIdle118()
        {
            if(AnyInput118()||modal||inMenu||IsBusy||guideShown118||ViewState==null)lastInput118=Time.unscaledTime;
            bool show=Motion118&&Time.unscaledTime-lastInput118>=IdleSeconds118;
            var ring=main.Find("IdleRing118");
            if(!show){if(ring!=null&&ring.gameObject.activeSelf)ring.gameObject.SetActive(false);return;}
            if(ring!=null&&ring.gameObject.activeSelf)return;
            string name=PlayPhase11?mainButton118:ViewState.phase=="StagePreview"?"StartStage":ViewState.phase=="StageSettlement"?"SettlementContinue":null;
            var button=name==null?null:main.Find(name) as RectTransform;
            if(button==null||!button.gameObject.activeInHierarchy||button.GetComponent<Button>()?.interactable!=true)return;
            var r=DesignRect116(button);
            var made=UiKit.Ring(main,"IdleRing118",r.x-6,r.y-6,r.width+12,r.height+12,UiKit.Gold);
            UiKit.Component<IdleRing118>(made.gameObject).Play(UiKit.Gold);
        }

        // ---------------------------------------------------------------- the score bar (B3)
        private string shoneStage118;
        /// <summary>A light runs once over the bar when the stage score reaches the target.</summary>
        private void ShineScoreBar118(RectTransform track,string stageId,bool full)
        {
            if(!full){if(shoneStage118==stageId)shoneStage118=null;return;}
            if(shoneStage118==stageId||track==null)return;
            shoneStage118=stageId;if(!Motion118)return;
            UiKit.Component<RectMask2D>(track.gameObject);
            var light=UiKit.Box(track,"Shine118",0,0,90,track.rect.height,new Color(1,1,1,.55f));light.GetComponent<Image>().raycastTarget=false;
            UiKit.Component<ShineMotion118>(light.gameObject).Play(track.rect.width,fast?.35f:.7f);
        }
        /// <summary>Deepens (or, under a dark label, lightens) a fill until the label over it reads.</summary>
        private static void FillUnder118(Image fill,Color label)
        {
            Color away=Luminance11(label)>.35f?Color.black:Color.white,tint=fill.color;
            for(int i=0;i<18&&Contrast11(label,RenderedFill11(fill,tint))<PickContrast11;i++)tint=Color.Lerp(tint,away,.05f);
            fill.color=tint;
        }
    }

    /// <summary>One coin on its way to the wallet: out to the side, then in, getting smaller; it puts itself away.</summary>
    public sealed class CoinFlight118:MonoBehaviour
    {
        private Vector2 from,to,bend;private float wait,seconds,elapsed=-1;private Image image;
        public void Play(Vector2 start,Vector2 end,float side,float delay,float duration)
        {
            image=GetComponent<Image>();from=start;to=end;wait=delay;seconds=Mathf.Max(.01f,duration);elapsed=0;
            bend=Vector2.Lerp(start,end,.25f)+new Vector2(side*3,60);Apply();
        }
        private void LateUpdate(){if(elapsed<0)return;elapsed+=Time.unscaledDeltaTime;Apply();}
        private void Apply()
        {
            float t=Mathf.Clamp01((elapsed-wait)/seconds),e=t*t*(3-2*t);
            var p=Vector2.Lerp(Vector2.Lerp(from,bend,e),Vector2.Lerp(bend,to,e),e);
            float size=Mathf.Lerp(1.15f,.8f,e);var rect=(RectTransform)transform;
            rect.localScale=Vector3.one*size;rect.anchoredPosition=new Vector2(p.x-17*size,-p.y+17*size);
            image.color=new Color(1,1,1,elapsed<wait?0:t>.92f?1-(t-.92f)/.08f:1);
            if(t<1)return;
            elapsed=-1;gameObject.SetActive(false);
        }
        private void OnDisable(){elapsed=-1;}
    }
    /// <summary>A band that slides in, stays readable, and slides out.</summary>
    public sealed class BannerMotion118:MonoBehaviour
    {
        private Vector2 rest;private float seconds,elapsed=-1;private CanvasGroup group;
        public bool Playing=>elapsed>=0;
        public void Play(Vector2 at,float duration)
        {
            group=UiKit.Component<CanvasGroup>(gameObject);group.blocksRaycasts=false;group.interactable=false;
            rest=at;seconds=Mathf.Max(.3f,duration);elapsed=0;Apply();
        }
        private void LateUpdate(){if(elapsed<0)return;elapsed+=Mathf.Min(.05f,Time.unscaledDeltaTime);Apply();}
        private void Apply()
        {
            const float enter=.16f,leave=.18f;
            float a=Mathf.Clamp01(elapsed/enter),b=Mathf.Clamp01((elapsed-(seconds-leave))/leave);
            float inEase=1-(1-a)*(1-a)*(1-a),outEase=b*b;
            ((RectTransform)transform).anchoredPosition=rest+new Vector2(-160*(1-inEase)+160*outEase,0);
            group.alpha=inEase*(1-outEase);
            if(elapsed<seconds)return;
            elapsed=-1;gameObject.SetActive(false);
        }
        private void OnDisable(){elapsed=-1;}
    }
    /// <summary>A ring that grows and fades, slowly and again and again, until its button is used or redrawn.</summary>
    public sealed class IdleRing118:MonoBehaviour
    {
        private Image image;private Color color;private float started;private Vector2 size,place;
        public void Play(Color tint)
        {
            image=GetComponent<Image>();image.raycastTarget=false;color=tint;started=Time.unscaledTime;
            var rect=(RectTransform)transform;size=rect.sizeDelta;place=rect.anchoredPosition;Apply();
        }
        private void LateUpdate(){if(image!=null)Apply();}
        private void Apply()
        {
            float t=Mathf.Repeat((Time.unscaledTime-started)/1.8f,1),grow=10*t;var rect=(RectTransform)transform;
            rect.sizeDelta=size+Vector2.one*grow;rect.anchoredPosition=place+new Vector2(-grow,grow)*.5f;
            image.color=new Color(color.r,color.g,color.b,color.a*Mathf.Sin(t*Mathf.PI));
        }
    }
    /// <summary>A slanted light that crosses a bar once.</summary>
    public sealed class ShineMotion118:MonoBehaviour
    {
        private float width,seconds,elapsed=-1;private Image image;
        public void Play(float barWidth,float duration)
        {
            image=GetComponent<Image>();width=barWidth;seconds=Mathf.Max(.1f,duration);elapsed=0;
            transform.localRotation=Quaternion.Euler(0,0,-14);Apply();
        }
        private void LateUpdate(){if(elapsed<0)return;elapsed+=Time.unscaledDeltaTime;Apply();}
        private void Apply()
        {
            float t=Mathf.Clamp01(elapsed/seconds);var rect=(RectTransform)transform;
            rect.anchoredPosition=new Vector2(Mathf.Lerp(-130,width+30,t),14);rect.sizeDelta=new Vector2(rect.sizeDelta.x,90);
            image.color=new Color(1,1,1,.5f*Mathf.Sin(t*Mathf.PI));
            if(t<1)return;
            elapsed=-1;gameObject.SetActive(false);
        }
        private void OnDisable(){elapsed=-1;}
    }
}
