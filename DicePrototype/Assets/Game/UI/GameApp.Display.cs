using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        public static bool SuppressStartupDisplay;
        public DisplaySettings DisplayPreferences { get; private set; }
        private DisplayChoice displayDraft;
        private TextMeshProUGUI displayCountdown;
        private bool displayPanel;
        private int observedWidth,observedHeight;
        private Rect observedSafeArea;
        private float authoredCameraSize114;

        private void InitializeDisplay()
        {
            DisplayPreferences=gameObject.AddComponent<DisplaySettings>();
            DisplayPreferences.Initialize(Path.Combine(SaveDirectoryOverride??Application.persistentDataPath,"display-settings.json"),!SuppressStartupDisplay&&!Application.isEditor);
            DisplayPreferences.Changed+=()=>{if(displayPanel)ShowDisplaySettings();};
            // Keep the full 1920x1080 design inside the actual safe rectangle. The dice camera
            // and pointer coordinates use this same transform, including ultrawide/Retina.
            canvas.GetComponent<UnityEngine.UI.CanvasScaler>().uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            authoredCameraSize114 = table.viewCamera.orthographicSize;
            UpdateViewport();
        }
        private void UpdateViewport()
        {
            if(main==null)return;
            Rect safe=Screen.safeArea;
            if(safe.width<=0||safe.height<=0)safe=new Rect(0,0,Screen.width,Screen.height);
            float scale = Mathf.Max(.1f, Mathf.Min(safe.width / 1920f, safe.height / 1080f));
            canvas.GetComponent<UnityEngine.UI.CanvasScaler>().scaleFactor = scale;
            canvas.scaleFactor = scale;
            Canvas.ForceUpdateCanvases();
            var camera = table.viewCamera;
            if (camera.orthographic && camera.pixelHeight > 0)
            {
                camera.orthographicSize = authoredCameraSize114 * camera.pixelHeight / (1080f * canvas.scaleFactor);
                uiDiceLayer073?.SyncViewport114();
                modalDiceLayer114?.SyncViewport114();
            }
            Vector2 offset=new Vector2((safe.x+(safe.width-1920*scale)/2)/scale,(Screen.height-safe.yMax+(safe.height-1080*scale)/2)/scale);
            main.anchoredPosition=overlay.anchoredPosition=new Vector2(offset.x,-offset.y);
            table.designRoot=main;if(UiDice073!=null)UiDice073.designRoot=main;
            FitWindowScrim114();
            observedWidth=Screen.width;observedHeight=Screen.height;observedSafeArea=Screen.safeArea;
        }
        private Vector2 ScreenToDesign(Vector2 position)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(main,position,null,out var point);
            return new Vector2(point.x,-point.y);
        }
        private void TickDisplay()
        {
            if(observedWidth!=Screen.width||observedHeight!=Screen.height||observedSafeArea!=Screen.safeArea)
            {CancelControllerDrag();CancelDieDrag07();UpdateViewport();Refresh();if(controllerOrderPanel)ShowControllerOrder();else if(debugPanel)ShowDebugPanel();else if(displayPanel)ShowDisplaySettings();}
            if(displayCountdown!=null&&displayPanel&&DisplayPreferences.IsPending)
                displayCountdown.text=Screen.width+" × "+Screen.height+" · "+DisplaySettings.ModeName(Screen.fullScreenMode)+"\n"+DisplayPreferences.SecondsLeft+" 秒内确认，否则恢复原设置。";
        }
        public void ShowDisplaySettings()
        {
            displayPanel=true;
            if(DisplayPreferences.IsPending)
            {
                var confirm=Art07Modal("保留此显示设置？",600,360,720,360);
                var title=confirm.Find("DialogTitle")?.GetComponent<TextMeshProUGUI>();if(title!=null){title.fontSize=26;title.rectTransform.sizeDelta=new Vector2(590,64);}
                displayCountdown=UiKit.Text(confirm,"DisplayCountdown",Screen.width+" × "+Screen.height+" · "+DisplaySettings.ModeName(Screen.fullScreenMode)+"\n"+DisplayPreferences.SecondsLeft+" 秒内确认，否则恢复原设置。",24,100,672,128,24,CueOn11(confirm,UiKit.Gold));
                Primary16(confirm,"ConfirmDisplay","保留",24,264,324,64,()=>{if(DisplayPreferences.Confirm()){displayDraft=null;ShowDisplaySettings();}},DisplayPreferences.CanConfirm);
                CenterButtonLabel16(UiKit.Button(confirm,"RevertDisplay","恢复 [Esc]",372,264,324,64,DisplayPreferences.Revert));
                return;
            }
            var p=OpenModal("显示设置");
            displayDraft=displayDraft??DisplayPreferences.ReadActual();
            var displays=DisplayPreferences.Displays();
            int index=displays.FindIndex(d=>d.name==displayDraft.displayName);
            if(index<0){displayDraft=DisplayPreferences.ReadActual();index=Math.Max(0,displays.FindIndex(d=>d.name==displayDraft.displayName));}
            var selected=displays[index];
            string windowNote = Screen.width < 1280 || Screen.height < 720 ? "窗口小于 1280×720，文字可能看不清" : "";
            UiKit.Text(p,"DisplayActual","当前 "+Screen.width+" × "+Screen.height+" · "+DisplaySettings.ModeName(Screen.fullScreenMode)+"\n"+string.Join(" · ", new[]{DisplayPreferences.Notice, windowNote}.Where(note => !string.IsNullOrEmpty(note))),40,96,1500,85,25,UiKit.Muted);
            // v1.1 (W09): the display by its number, not the system device name (e.g. \\.\DISPLAY1).
            UiKit.Button(p,"Monitor","显示器 "+(index+1)+" · "+selected.width+" × "+selected.height+"  >",40,196,1500,60,()=>{var d=displays[(index+1)%displays.Count];displayDraft=DisplayPreferences.Choice(d,displayDraft.mode,d.width,d.height);ShowDisplaySettings();},displays.Count>1);
            var modes=new[]{DisplaySettings.PlatformFullscreen,FullScreenMode.FullScreenWindow,FullScreenMode.Windowed};
            for (int i = 0; i < modes.Length; i++)
            {
                var mode = modes[i];
                var button = UiKit.Button(p, "Mode" + i, DisplaySettings.ModeName(mode), 40 + i * 510, 280, 480, 60, () =>
                {
                    var sizes = DisplayPreferences.Resolutions(selected, mode);
                    var size = mode == FullScreenMode.Windowed ? DisplaySettings.AutomaticWindow(selected.workArea)
                        : new Vector2Int(selected.width, selected.height);
                    if (sizes.Length > 0 && !sizes.Contains(size)) size = sizes.Last();
                    displayDraft = DisplayPreferences.Choice(selected, mode, size.x, size.y);
                    ShowDisplaySettings();
                });
                CenterButtonLabel16(button);
                if (displayDraft.mode == mode) MarkDisplayChoice16(button);
            }
            var resolutions=DisplayPreferences.Resolutions(selected,displayDraft.mode);
            var list=UiKit.Scroll(p,"ResolutionList",40,365,1500,216,Math.Max(216,((resolutions.Length+3)/4)*72));
            for (int i = 0; i < resolutions.Length; i++)
            {
                var size = resolutions[i];
                var button = UiKit.Button(list, "Resolution" + i, size.x + " × " + size.y,
                    (i % 4) * 370, (i / 4) * 72, 350, 60, () =>
                {
                    displayDraft = DisplayPreferences.Choice(selected, displayDraft.mode, size.x, size.y);
                    ShowDisplaySettings();
                });
                if (displayDraft.width == size.x && displayDraft.height == size.y) MarkDisplayChoice16(button);
            }
            UiKit.Button(p,"AutomaticResolution","自动适配当前屏幕",40,596,725,64,()=>{var d=Screen.mainWindowDisplayInfo;var size=displayDraft.mode==FullScreenMode.Windowed?DisplaySettings.AutomaticWindow(d.workArea):new Vector2Int(d.width,d.height);displayDraft=DisplayPreferences.Choice(d,displayDraft.mode,size.x,size.y);ShowDisplaySettings();});
            Primary16(p,"ApplyDisplay","应用 · 15秒确认",815,596,725,64,()=>{DisplayPreferences.Apply(displayDraft);ShowDisplaySettings();},!DisplayPreferences.IsTransitioning);
            UiKit.Text(p,"DisplayHelp","窗口模式可以拖动边框调整大小。应用后要在 15 秒内确认，否则恢复原设置。",40,680,1500,64,23,LabelOn11(p,UiKit.Muted));
        }

        private static void MarkDisplayChoice16(UnityEngine.UI.Button button)
        {
            var face = (UnityEngine.UI.Image)button.targetGraphic;
            UiKit.Box(face.transform, "SelectedDisplayChoice16", 14, 10, 6, face.rectTransform.rect.height - 20,
                CueOn11(face, UiKit.Gold));
        }
    }
}
