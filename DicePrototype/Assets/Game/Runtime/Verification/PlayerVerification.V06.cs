using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace DiceCraft.Verification
{
    public sealed partial class PlayerVerification
    {
        private readonly List<Dictionary<string, object>> v06Checks = new List<Dictionary<string, object>>();
        private readonly List<Dictionary<string, object>> displayChecks = new List<Dictionary<string, object>>();
        private readonly List<Dictionary<string, object>> inputDiagnostics = new List<Dictionary<string, object>>();
        private readonly List<Dictionary<string, object>> resolutionDiagnostics = new List<Dictionary<string, object>>();
        private string debugTraceHash;
        [Serializable] private sealed class DebugTrace
        {
            public string configVersion, expectedFinalPhase;
            public bool debug;
            public int stages, shops, risks;
            public RunState initialWorkspace;
            public DebugTraceStep[] steps;
        }
        [Serializable] private sealed class DebugTraceStep
        {
            public SessionCommand command;
            public long actionSequence, gold;
            public string phase, stageScore, target, submissionScore, stateHash;
            public int stageIndex;
            public uint diceRngState, shopRngState, effectRngState;
        }
        [Serializable] private sealed class RecoveryReceipt
        {
            public string schema = "p07-native-display-recovery-1", artVersion = GameApp.ArtVersion, probeRevision = ProbeRevision, buildIdentity, settingsPath, pendingSha256, status, evidenceDirectory;
            public int writerProcessId, readerProcessId;
            public DisplayChoice confirmed, candidate, actual;
        }
        private void V06Check(string id, string method, object actual)
        {
            v06Checks.Add(new Dictionary<string, object> { ["id"] = id, ["status"] = "passed", ["method"] = method, ["actual"] = actual, ["artVersion"] = GameApp.ArtVersion, ["rulesVersion"] = app?.Config?.configVersion, ["probeRevision"] = ProbeRevision });
            File.WriteAllText(Path.Combine(configuredDirectory, "v06-checks.json"), Json(v06Checks), Encoding.UTF8);
        }
        // These adapters dispatch real uGUI events to active controls. No rules state is
        // changed by reflection; reflection only accesses existing GameApp entry points.
        private T ActiveControl<T>(string name) where T : Component
        {
            var found = app.canvas.GetComponentsInChildren<T>(false).Where(x => x.gameObject.activeInHierarchy && x.name == name).ToArray();
            Require(found.Length == 1, "Expected one active " + typeof(T).Name + " named " + name + ", found " + found.Length);
            return found[0];
        }
        private Vector2 VisiblePoint(Component control)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)control.transform;
            var scroll = control.GetComponentInParent<ScrollRect>();
            if (scroll != null && scroll.viewport != null && scroll.content != null)
            {
                scroll.StopMovement();
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, rect);
                float delta = scroll.viewport.rect.center.y - bounds.center.y;
                var position = scroll.content.anchoredPosition;
                position.y = Mathf.Clamp(position.y + delta, 0, Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height));
                scroll.content.anchoredPosition = position;
                Canvas.ForceUpdateCanvases();
            }
            var center = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            Require(center.x >= 0 && center.x <= Screen.width && center.y >= 0 && center.y <= Screen.height, "UI control is outside actual window: " + control.name);
            if (scroll != null && scroll.viewport != null)
                Require(RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, center, null), "UI control remains clipped: " + control.name);
            return center;
        }
        private void Press(string name)
        {
            var b = ActiveControl<Button>(name);
            Require(b.IsInteractable(), "UI button disabled: " + name);
            var e = new PointerEventData(EventSystem.current) { position = VisiblePoint(b), button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(b.gameObject, e, ExecuteEvents.pointerClickHandler);
        }
        private void Input(string name, string value, bool submit = false)
        {
            var field = ActiveControl<TMP_InputField>(name);
            Require(field.IsInteractable(), "UI field disabled: " + name);
            VisiblePoint(field);
            field.text = value; // invokes the production onValueChanged validator
            if (submit) field.onSubmit.Invoke(value);
        }
        private DebugScene Draft => (DebugScene)GetPrivate(app, "debugDraft");
        private IEnumerator WheelToControl(string name)
        {
            var target = ActiveControl<Button>(name);
            var scroll = target.GetComponentInParent<ScrollRect>();
            Require(scroll != null && scroll.viewport != null, "Wheel target is not in a scroll view.");
            int events = 0;
            while (events < 100)
            {
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)target.transform;
                var center = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
                if (RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, center, null)) break;
                var viewportCenter = RectTransformUtility.WorldToScreenPoint(null, scroll.viewport.TransformPoint(scroll.viewport.rect.center));
                var e = new PointerEventData(EventSystem.current) { position = viewportCenter, scrollDelta = new Vector2(0, center.y < viewportCenter.y ? -1 : 1) };
                ExecuteEvents.Execute(scroll.gameObject, e, ExecuteEvents.scrollHandler);
                events++; yield return null;
            }
            Require(events > 0 && events < 100, "Wheel could not reach offscreen target " + name);
            V06Check("wheel-reach-" + name, "Actual uGUI ScrollRect.OnScroll events with one notch each; no direct scroll position assignment", new Dictionary<string, object> { ["events"] = events, ["normalizedPosition"] = scroll.verticalNormalizedPosition });
        }
        private IEnumerator EscapeThroughInputSystem(string scenario)
        {
            Require(!sampling, "Synthetic input routing must stay outside the pressure sample.");
            var previous = Keyboard.current;
            var background = InputSystem.settings.backgroundBehavior;
            var updates = InputSystem.settings.updateMode;
            string layout = "DiceCraftProbeKeyboard" + Guid.NewGuid().ToString("N");
            Keyboard injected = null;
            int dynamicPressed = 0, dynamicEdges = 0, currentEdges = 0;
            string stateBefore = GameSession.StateHash(app.Session.State);
            string savePath = app.SaveLocation;
            string diskBefore = File.Exists(savePath) ? FileHash(savePath) : null;
            var samples = new List<Dictionary<string, object>>();
            var diagnostic = new Dictionary<string, object> { ["scenario"] = scenario,
                ["method"] = "Probe-owned background-capable Keyboard layout; queued event consumed by normal Dynamic input and GameApp.Update. Not physical keyboard/focus evidence.",
                ["focusedBefore"] = Application.isFocused, ["backgroundBehavior"] = background.ToString(), ["updateMode"] = updates.ToString(),
                ["previousDeviceId"] = previous?.deviceId, ["previousDeviceEnabled"] = previous?.enabled,
                ["dragBefore"] = app.IsControllerDragging, ["displayPendingBefore"] = app.DisplayPreferences.IsPending,
                ["stateHashBefore"] = stateBefore, ["diskHashBefore"] = diskBefore, ["samples"] = samples };
            Action observe = () =>
            {
                if (injected == null || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                bool edge = injected.escapeKey.wasPressedThisFrame;
                if (injected.escapeKey.isPressed) dynamicPressed++;
                if (edge)
                {
                    dynamicEdges++;
                    // Select only our synthetic keyboard for this routed test edge.
                    // This runs before ordinary MonoBehaviour.Update, not instead of it.
                    injected.MakeCurrent();
                    if (Keyboard.current == injected) currentEdges++;
                }
                if (samples.Count < 12) samples.Add(new Dictionary<string, object> {
                    ["frame"] = Time.frameCount, ["focused"] = Application.isFocused,
                    ["deviceId"] = injected.deviceId, ["enabled"] = injected.enabled, ["canRunInBackground"] = injected.canRunInBackground,
                    ["currentDeviceId"] = Keyboard.current?.deviceId, ["isCurrent"] = Keyboard.current == injected,
                    ["escapePressed"] = injected.escapeKey.isPressed, ["escapePressedThisFrame"] = edge,
                    ["dragAtInputUpdate"] = app.IsControllerDragging, ["displayPendingAtInputUpdate"] = app.DisplayPreferences.IsPending });
            };
            try
            {
                Require(updates == InputSettings.UpdateMode.ProcessEventsInDynamicUpdate, "Player input must use normal Dynamic updates.");
                // Do not modify global IgnoreFocus, editor routing, or physical devices.
                InputSystem.RegisterLayout("{\"name\":\"" + layout + "\",\"extend\":\"Keyboard\",\"runInBackground\":\"enabled\"}");
                injected = (Keyboard)InputSystem.AddDevice(layout, "DiceCraftVerificationKeyboard"); injected.MakeCurrent();
                diagnostic["injectedDeviceId"] = injected.deviceId;
                diagnostic["injectedEnabledBefore"] = injected.enabled;
                diagnostic["injectedCanRunInBackground"] = injected.canRunInBackground;
                Require(injected.enabled, "Probe-owned keyboard is disabled; see injectedEnabledBefore and focus diagnostics. Global routing remains unchanged.");
                Require(injected.canRunInBackground, "Probe-owned keyboard does not report background capability; see injectedCanRunInBackground and registered layout. Global routing remains unchanged.");
                InputSystem.onAfterUpdate += observe;
                InputSystem.QueueStateEvent(injected, new KeyboardState(Key.Escape));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(injected, new KeyboardState());
                yield return null;
            }
            finally
            {
                InputSystem.onAfterUpdate -= observe;
                diagnostic["dynamicPressedUpdates"] = dynamicPressed; diagnostic["dynamicPressedEdges"] = dynamicEdges; diagnostic["currentDeviceEdges"] = currentEdges;
                diagnostic["focusedAfter"] = Application.isFocused; diagnostic["dragAfter"] = app.IsControllerDragging;
                diagnostic["displayPendingAfter"] = app.DisplayPreferences.IsPending;
                diagnostic["stateUnchanged"] = GameSession.StateHash(app.Session.State) == stateBefore;
                diagnostic["diskUnchanged"] = diskBefore == (File.Exists(savePath) ? FileHash(savePath) : null);
                if (injected != null && injected.added) InputSystem.RemoveDevice(injected);
                InputSystem.RemoveLayout(layout);
                if (previous != null && previous.added) previous.MakeCurrent();
                diagnostic["previousDeviceRestored"] = previous == null ? Keyboard.current == null : !previous.added || Keyboard.current == previous;
                diagnostic["globalSettingsUnchanged"] = InputSystem.settings.backgroundBehavior == background && InputSystem.settings.updateMode == updates;
                inputDiagnostics.Add(diagnostic);
                File.WriteAllText(Path.Combine(configuredDirectory, "v06-input-diagnostics.json"), Json(inputDiagnostics), Encoding.UTF8);
            }
            Require(dynamicPressed > 0 && dynamicEdges > 0 && currentEdges > 0, "Synthetic Escape did not reach a current enabled keyboard in the actual Dynamic input update; see v06-input-diagnostics.json.");
            Require(InputSystem.settings.backgroundBehavior == background && InputSystem.settings.updateMode == updates, "Probe changed global input routing settings.");
        }
        private IEnumerator WaitIdle()
        {
            double until = Time.realtimeSinceStartupAsDouble + 12;
            while (app.IsBusy && Time.realtimeSinceStartupAsDouble < until) yield return null;
            Require(!app.IsBusy, "Presentation did not finish within 12 seconds.");
            yield return null;
        }
        private void InstallDebugWorkspace(RunState state, string directory)
        {
            Require(state.debugWorkspace, "Verification fixture must be an isolated debug workspace.");
            var store = new AtomicSaveStore(Path.Combine(configuredDirectory, directory, "debug-run.json"), app.Config, SaveSlotPolicy.Debug);
            var session = new GameSession(app.Config, store, state);
            store.Save(state);
            typeof(GameApp).GetProperty(nameof(GameApp.Session)).GetSetMethod(true).Invoke(app, new object[] { session });
            SetPrivate(app, "debugSaves", store); SetPrivate(app, "inMenu", false); SetPrivate(app, "tutorial", false);
            InvokePrivate("CloseModal"); app.Refresh();
        }
        private void RequirePanelRect07(float x,float y,float width,float height)
        {
            var panel=ActiveControl<RectTransform>("Dialog");
            Require(Vector2.Distance(panel.anchoredPosition,new Vector2(x,-y))<.01f&&Vector2.Distance(panel.sizeDelta,new Vector2(width,height))<.01f,
                "v0.7 modal geometry differs from the declared design rectangle.");
        }
        private IEnumerator OpenRemote07(OwnedItem item)
        {
            yield return PressTargetReady("Item_"+item.instanceId);
            yield return PressTargetReady("Use");
        }
        private IEnumerator FindShopPage14(string section, string child, string previous, string next)
        {
            Transform Panel() => ActiveControl<RectTransform>(section);
            bool CanPage(string button) => Panel().Find(button)?.GetComponent<Button>().IsInteractable() == true;
            while (CanPage(previous) && Panel().Find(child) == null) yield return PressTargetReady(previous);
            while (CanPage(next) && Panel().Find(child) == null) yield return PressTargetReady(next);
            Require(Panel().Find(child) != null, "Missing " + child + " on the pages of " + section);
        }
        /// <summary>V1.1.7 S1: the page buttons of each goods zone (prefix + Prev14 / Next14).</summary>
        private static readonly Dictionary<string, string> ShopPager117 = new Dictionary<string, string>
            { ["ShopHands"] = "Hands", ["ShopItems"] = "Items", ["ShopServices"] = "Services", ["DiceCounter"] = "Counter", ["FaceCounter"] = "Faces" };
        private IEnumerator OpenShopOffer07(ShopOffer offer)
        {
            if (offer.category == "controller") yield return PressTargetReady("Offer_" + offer.offerId);
            else
            {
                string zone = GameApp.ShopZoneOf117(offer.category), row = "Product_" + offer.offerId;
                yield return FindShopPage14(zone, row, ShopPager117[zone] + "Prev14", ShopPager117[zone] + "Next14");
                yield return PressTargetReady("Inspect", row);
            }
        }
        private IEnumerator SelectShopDie14(string id)
        {
            string target = "Target_" + id;
            yield return FindShopPage14("OwnedStrip", target, "DicePagePrev14", "DicePageNext14");
            yield return PressTargetReady(target);
        }
        private void RequireReadableButton07(string name)
        {
            var button=ActiveControl<Button>(name);VisiblePoint(button);Canvas.ForceUpdateCanvases();
            var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);
            var points=corners.Select(c=>RectTransformUtility.WorldToScreenPoint(null,c)).ToArray();
            Require(points.Max(p=>p.x)-points.Min(p=>p.x)>=39.99f&&points.Max(p=>p.y)-points.Min(p=>p.y)>=39.99f,"Button actual hit area is below 40 px: "+name);
            var label=button.GetComponentsInChildren<TextMeshProUGUI>().Single(t=>t.name=="Label");label.ForceMeshUpdate();
            Require(label.GetPreferredValues(label.text,label.rectTransform.rect.width,float.PositiveInfinity).y<=label.rectTransform.rect.height+1,
                "Button label exceeds its text rectangle at the actual font scale: "+name);
        }
        private IEnumerator VerifyV07MenuAndSettings()
        {
            phase="V07MenuSettings";
            string original=JsonUtility.ToJson(app.Session.State);string[] pending=app.Session.PendingIds;
            Require(GameApp.ArtVersion=="art0.7.3","The actual player is not the requested art baseline.");
            foreach(string id in new[]{"NewRun","MenuHandbook","MenuSettings","Quit"})ActiveControl<Button>(id);
            Require(!app.canvas.GetComponentsInChildren<Button>(false).Any(b=>b.name=="ContinueRun"),
                "An empty isolated save must omit Continue from the menu.");
            Require(ActiveControl<Button>("NewRun").IsInteractable(),"New Run must be available on the empty menu.");
            Require(app.contentIcons!=null&&app.contentIcons.Length==app.Config.activeContentCount&&app.contentIcons.All(s=>s!=null),"The built v0.7 content icon set is incomplete.");
            Require(app.enchantIcons!=null&&new[]{"slotless","base10","mult2","submit1","roll1"}.All(id=>app.enchantIcons.Any(s=>s!=null&&s.name=="badge_enchant_"+id)),"The five production v0.7 enchant badges are not bound.");
            yield return PressTargetReady("NewRun");yield return PressTargetReady("MoreOptions117");Input("SeedInput","707");yield return PressTargetReady("CloseDialog");
            Require(JsonUtility.ToJson(app.Session.State)==original&&!File.Exists(normalSave),"Cancelling the seed dialog created or saved a run.");
            yield return PressTargetReady("MenuHandbook");RequirePanelRect07(208,96,1504,888);
            Require(app.canvas.GetComponentsInChildren<Transform>(false).Count(t=>t.name.StartsWith("HandbookRow_",StringComparison.Ordinal))==14,"Menu handbook must expose all 14 true hand rows.");
            ActiveControl<Button>("Tutorial");ActiveControl<Button>("ReviewGuide");
            yield return PressTargetReady("HandbookColors");
            Require(app.canvas.GetComponentsInChildren<Transform>(false).Count(t=>t.name.StartsWith("HandbookRow_",StringComparison.Ordinal))==2,"Color rules must be on their independent page.");
            yield return PressTargetReady("CloseDialog");
            string[] preferenceKeys={"fast","art07.instant"};
            var preferences=preferenceKeys.ToDictionary(k=>k,k=>PlayerPrefs.HasKey(k)?(int?)PlayerPrefs.GetInt(k):null);
            try
            {
                yield return PressTargetReady("MenuSettings");RequirePanelRect07(320,96,1280,888);
                yield return PressTargetReady("SettingsTab0");
                foreach(string id in new[]{"MasterSlider","MusicSlider","SFXSlider","UISlider"})ActiveControl<Slider>(id);
                yield return PressTargetReady("SettingsTab1");ActiveControl<Button>("DisplaySettings");
                yield return PressTargetReady("SettingsTab2");
                foreach(string speed in new[]{"Fast","Instant","Normal"})
                {
                    yield return PressTargetReady("Speed");
                    // v1.1 (W09): the option labels are Chinese (即时 / 快速 / 标准); the stored keys stay English.
                    Require(ActiveControl<Button>("Speed").GetComponentInChildren<TextMeshProUGUI>().text==GameApp.SpeedLabel11(speed)+"  >","The real speed control did not cycle to "+speed);
                }
                yield return SetActualResolution(1280,720);app.Refresh();yield return PressTargetReady("SettingsTab2");
                // v1.1 (W09): the debug row is hidden from players; the developer chord (Ctrl+Shift+D) reveals it.
                app.RevealDebugAccess11();yield return null;
                RequirePanelRect07(320,96,1280,888);RequireReadableButton07("SettingsDone");
                foreach(string id in new[]{"SettingsTab0","SettingsTab1","SettingsTab2","Speed","Reduced","BindRoll","ResetKeys","UnlockDebug"})RequireReadableButton07(id);
                yield return Capture("v07-settings-720p-text100-bottom");
                yield return PressTargetReady("SettingsDone");
                yield return SetActualResolution(1920,1080);app.Refresh();
            }
            finally
            {
                // Real settings controls persist values. Restore the user's exact key existence/value even on a failed probe.
                foreach(var pair in preferences)if(pair.Value.HasValue)PlayerPrefs.SetInt(pair.Key,pair.Value.Value);else PlayerPrefs.DeleteKey(pair.Key);
                PlayerPrefs.Save();SetPrivate(app,"fast",false);SetPrivate(app,"instant07",false);InvokePrivate("ApplyArtPreferences07");
                if((bool)GetPrivate(app,"modal"))InvokePrivate("CloseModal");
            }
            Require(JsonUtility.ToJson(app.Session.State)==original&&app.Session.PendingIds.SequenceEqual(pending)&&!File.Exists(normalSave),"Menu/settings inspection changed the empty ordinary checkpoint.");
            V06Check("v07-menu-settings-navigation","Actual seed cancel, handbook, three settings tabs, speed cycle and 720p/100% critical-control hit areas and label bounds; user preference keys restored",new Dictionary<string,object>{["textScale"]="100% at 1280x720",["iconCount"]=71,["enchantBadgeCount"]=5,["stateAndSaveUnchanged"]=true});
        }
        private IEnumerator VerifyShopShelves14()
        {
            var state = app.Session.State;
            string before = GameSession.StateHash(state), disk = FileHash(app.SaveLocation);
            var regular = state.shop.offers.Where(o => string.IsNullOrEmpty(o.groupId)).ToArray();
            var cards = regular.Where(o => o.category == "controller").ToArray();
            Require(cards.Length <= 6, "Normal controller shelf exceeds its six-card capacity.");
            var entrance = ActiveControl<Art07ShopEntrance>("Screen");
            double deadline = Time.realtimeSinceStartupAsDouble + 3;
            while (entrance.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Require(!entrance.IsPlaying, "Shop entrance did not settle in three seconds.");
            var positions = cards.ToDictionary(o => o.offerId, o => ActiveControl<RectTransform>("Offer_" + o.offerId).anchoredPosition);
            foreach (string panel in GameApp.GoodsZones117)
            {
                string next = ShopPager117[panel] + "Next14", previous = ShopPager117[panel] + "Prev14";
                var expected = regular.Where(o => GameApp.ShopZoneOf117(o.category) == panel)
                    .Select(o => "Product_" + o.offerId).ToArray();
                var seen = new HashSet<string>();
                bool CanPage(string name) => ActiveControl<RectTransform>(panel).Find(name)?.GetComponent<Button>().IsInteractable() == true;
                while (CanPage(previous)) yield return PressTargetReady(previous);
                for (int page = 1; ; page++)
                {
                    foreach (Transform child in ActiveControl<RectTransform>(panel))
                        if (child.gameObject.activeInHierarchy && child.name.StartsWith("Product_", StringComparison.Ordinal))
                            Require(seen.Add(child.name), "Duplicate visible quote across pages: " + child.name);
                    foreach (var card in cards)
                        Require(ActiveControl<RectTransform>("Offer_" + card.offerId).anchoredPosition == positions[card.offerId], "Paging moved the card shelf.");
                    yield return Capture("v11-shop-" + panel + "-" + page);
                    if (!CanPage(next)) break;
                    Require(page <= expected.Length, "Shop paging did not reach the last page.");
                    yield return PressTargetReady(next);
                }
                Require(seen.SetEquals(expected), "Shelf pages did not show exactly the quoted products in " + panel);
                while (CanPage(previous)) yield return PressTargetReady(previous);
            }
            string counts = ActiveControl<TextMeshProUGUI>("ControllerCapacity07").text;
            Require(counts == "卡牌栏位 " + ControllerRules.OrdinaryUsed(state.controllers, app.Config) + "/" + state.controllerSlots
                + " · 共 " + state.controllers.Count + "/" + app.Config.maxControllerInstances + " 张", "Normal card capacity differs: " + counts);
            Require(GameSession.StateHash(app.Session.State) == before && FileHash(app.SaveLocation) == disk, "Paging mutated shop state or save.");
            V06Check("v11-shop-fixed-shelves", "Visible quotes across all pages; fixed card shelf; capacity caption; state/disk purity",
                new Dictionary<string, object> { ["controllerQuotes"] = cards.Length, ["nonControllerQuotes"] = regular.Length - cards.Length, ["counts"] = counts });
        }
        private IEnumerator VerifyV07DiceSheet(string dieId)
        {
            string before=GameSession.StateHash(app.Session.State),disk=FileHash(app.SaveLocation);var die=app.Session.State.dice.Single(d=>d.dieId==dieId);
            InvokePrivate("ShowDie",dieId);yield return null;RequirePanelRect07(208,96,1504,888);
            var center=ActiveControl<RectTransform>("Face_F02");
            var positions=new Dictionary<string,Vector2>{{"F01",new Vector2(0,96)},{"F02",Vector2.zero},{"F06",new Vector2(0,-96)},{"F05",new Vector2(0,-192)},{"F04",new Vector2(-96,0)},{"F03",new Vector2(96,0)}};
            foreach(var position in positions)
            {
                var tile=ActiveControl<RectTransform>("Face_"+position.Key);
                Require(tile.sizeDelta==new Vector2(88,88)&&tile.anchoredPosition-center.anchoredPosition==position.Value,"Dice face cross mapping or dimensions are wrong: "+position.Key);
                Require(tile.Cast<Transform>().Count(t=>t.gameObject.activeSelf&&t.name.StartsWith("Pip",StringComparison.Ordinal))==die.faces.Single(f=>f.faceId==position.Key).permanentPip,"Dice net did not render permanent physical pips.");
            }
            var current=app.Session.State.hand.currentResults.Single(r=>r.dieId==dieId);
            string layers=ActiveControl<TextMeshProUGUI>("LayersBody").text;
            Require(layers.Contains(current.hasRolled?die.faces.Single(f=>f.faceId==current.currentFaceId).permanentPip+" → "+current.currentPip:"未生成"),"Permanent/current detail layers are conflated.");
            if(current.hasRolled)Require(ActiveControl<RectTransform>("Face_"+current.currentFaceId).Find("CurrentFace").gameObject.activeInHierarchy,"Current physical top face has no white outline.");
            yield return PressTargetReady("Face_F05");
            Require(ActiveControl<RectTransform>("Face_F05").Find("SelectedH0").gameObject.activeInHierarchy,"Selected face has no distinct gold corner marker.");
            if(!ActiveControl<Button>("ProbabilityGroups").GetComponentInChildren<TextMeshProUGUI>().text.StartsWith("按点数合并显示",StringComparison.Ordinal))yield return PressTargetReady("ProbabilityGroups");
            int[] probability=app.Session.ProbabilityUnits(dieId);
            for(int i=0;i<die.faces.Length;i++)
            {
                // v1.1 (W09, text proposal 3): one decimal through the shared number format.
                Require(ActiveControl<TextMeshProUGUI>("ProbabilityValue"+(i+1)).text==PlayerNumberFormat.Percent(probability[i],10000),"Physical face probability differs from the real calculator.");
                if(probability[i]==0)Require(ActiveControl<RectTransform>("ProbabilityBar"+(i+1)).rect.width==0,"Zero probability was rendered with a positive-width bar.");
            }
            var rotate=ActiveControl<DiePointer>("RotatePreview");ExecuteEvents.Execute(rotate.gameObject,new PointerEventData(EventSystem.current){delta=new Vector2(80,40)},ExecuteEvents.dragHandler);
            yield return Capture("v07-dice-sheet-physical-probability");yield return PressTargetReady("CloseDialog");
            Require(GameSession.StateHash(app.Session.State)==before&&FileHash(app.SaveLocation)==disk,"Dice selection, probability expansion or preview rotation changed state/RNG/save.");
            V06Check("v07-dice-sheet-cross-and-purity","Actual physical-face selection, probability expansion and preview drag; fixed mapping, permanent/current layers, authoritative probabilities, exact state/save preservation",new Dictionary<string,object>{["dieId"]=dieId,["faceSize"]=88,["gap"]=8,["layers"]=layers});
        }
        private IEnumerator VerifyV06UiAndIsolation()
        {
            phase = "V07DebugUi";
            string normal = JsonUtility.ToJson(app.Session.State), disk = FileHash(normalSave);
            yield return PressTargetReady("Pause");
            yield return PressTargetReady("Settings"); yield return PressTargetReady("SettingsTab2"); yield return null;
            // v1.1 (W09): the debug row is hidden from players; the developer chord (Ctrl+Shift+D) reveals it.
            app.RevealDebugAccess11(); yield return null;
            Input("DebugPassword", "xd is god", true); yield return null;
            Require(!app.DebugUnlocked && JsonUtility.ToJson(app.Session.State) == normal, "Invalid password changed/unlocked ordinary challenge.");
            Input("DebugPassword", "XD is god ", true); yield return null;
            Require(!app.DebugUnlocked, "Trailing whitespace password was accepted.");
            Input("DebugPassword", "XD is god", true); yield return null;
            Require(app.DebugUnlocked && JsonUtility.ToJson(app.Session.State) == normal && FileHash(normalSave) == disk, "Unlock must not mutate ordinary challenge.");
            yield return PressTargetReady("CopyCurrentToDebug"); yield return null;
            Require(app.IsDebugWorkspace && app.SaveLocation != normalSave, "UI did not enter independent debug workspace.");
            V06Check("debug-password-isolation", "TMP input submit + actual uGUI button events", new Dictionary<string, object> { ["wrongCaseRejected"] = true, ["whitespaceRejected"] = true, ["normalCheckpointUnchanged"] = true });

            yield return PressTargetReady("DebugTab0");
            yield return WheelToControl("AddC53");
            yield return Capture("v06-debug-last-controller-row-wheel");
            while (Draft.controllers.Count > 0)
            {
                yield return PressTargetReady("DebugOwned" + Draft.controllers[0].instanceId); yield return PressTargetReady("DebugRemoveController");
            }
            string[] cards = { "C41", "C53", "C44", "C51", "C45", "C52" };
            string[] enchants = { "base10", "mult2", "submit1", "roll1", "slotless", "none" };
            for (int i = 0; i < cards.Length; i++)
            {
                yield return PressTargetReady("Add" + cards[i]); yield return PressTargetReady("DebugEnchant" + enchants[i]);
                // p1.1.1 (W7a): 人员流动 is an ordinary growth card; its large value goes through the growth field (the
                // "Turnover" field of its old own multiplier is gone). 1000000 is the field's maximum.
                if (cards[i] == "C51") Input("Growth", "1000000");
                if (cards[i] == "C52") Input("Fund", "9");
            }
            yield return Capture("v06-debug-controllers");
            yield return PressTargetReady("DebugTab1"); yield return PressTargetReady("FreshHand");
            while (Draft.dice.Count < 32) yield return PressTargetReady("AddDie");
            yield return PressTargetReady("BatchPip6"); yield return PressTargetReady("AllRed"); yield return PressTargetReady("CurrentFace");
            // Four red sixes, C44 and C51 make the preview exceed Int64 without floating point.
            foreach (string id in Draft.dice.Take(4).Select(x => x.dieId).ToArray())
            { yield return PressTargetReady("DebugDie" + id); yield return PressTargetReady("DebugLock"); }
            yield return PressTargetReady("DebugTab2"); yield return PressTargetReady("MaxLevels");
            yield return PressTargetReady("DebugTab3"); Input("Wallet", "1000000000"); Input("Capacity", "32");
            Input("RollsLeft", "3"); Input("SubmitsLeft", "3"); Input("StageScore", "0"); Input("Target", "1000000000000000000000000000000");
            foreach (var item in app.Config.consumables) yield return PressTargetReady("AddItem" + item.id);
            yield return PressTargetReady("ApplyDebugScene"); yield return WaitIdle();
            var state = app.Session.State;
            Require(state.isDebug && state.debugWorkspace && state.dice.Count == 32 && state.stage.capacity == 32, "UI debug scene did not apply 32 dice/capacity.");
            Require(state.controllers.Count == cards.Length && state.controllers.Select(c => c.definitionId).SequenceEqual(cards), "UI debug controller combination differs.");
            Require(state.controllers.Select(c => c.enchantmentId).SequenceEqual(enchants), "UI debug enchantments differ.");
            Require(state.handLevels.Concat(state.colorLevels).All(h => h.level == 100), "UI level100 was not committed.");
            Require(state.dice.All(d => d.faces.All(f => f.permanentPip == 6 && f.baseColor == "red")), "UI dice face edits were not committed.");
            Require(app.Config.consumables.All(c => state.inventory.Any(i => i.contentId == c.id)), "UI item editing omitted a consumable.");
            Require(FileHash(normalSave) == disk, "Applying debug scene wrote ordinary checkpoint.");
            File.WriteAllText(Path.Combine(configuredDirectory, "v06-ui-debug-state.json"), JsonUtility.ToJson(state, true), Encoding.UTF8);
            yield return PressTargetReady("RunDebugScene"); yield return null;
            yield return Capture("v06-debug-32dice");
            string before = JsonUtility.ToJson(app.Session.State), debugDisk = FileHash(app.SaveLocation);
            var preview = app.Session.PreviewScoreRange();
            Require(preview != null && preview.isRandom && preview.randomOwnerIds.Length == 1, "C41/C53 preview did not share one random owner.");
            Require(ExactScoreMath.Parse(preview.minimum.score) > long.MaxValue && ExactScoreMath.Parse(preview.maximum.score) > ExactScoreMath.Parse(preview.minimum.score), "BigInteger random preview range was not exercised.");
            for (int i = 0; i < 20; i++)
            {
                Require(JsonUtility.ToJson(app.Session.PreviewScoreRange()) == JsonUtility.ToJson(preview), "Random preview changed during pure read.");
                Require(JsonUtility.ToJson(app.Session.State) == before && FileHash(app.SaveLocation) == debugDisk, "Preview consumed RNG/sequence or wrote state.");
            }
            InvokePrivate("ShowBreakdown", app.Session.PreviewSnapshot(), preview.minimum);
            yield return Capture("v06-debug-bigint-random-preview"); InvokePrivate("CloseModal");
            V06Check("debug-editor-full-configuration", "Real UI controls; formal ApplyDebugScene transaction; 20 pure preview reads", new Dictionary<string, object> {
                ["dice"] = 32, ["capacity"] = 32, ["controllers"] = cards, ["enchantments"] = enchants, ["allLevels"] = 100,
                ["previewMinimum"] = preview.minimum.score, ["previewMaximum"] = preview.maximum.score, ["sharedRandomOwners"] = preview.randomOwnerIds,
                ["normalCheckpointUnchanged"] = true, ["previewStateAndRngUnchanged"] = true
            });
            yield return VerifyV06Targets32();
            app.ShowDebugPanel(); yield return PressTargetReady("ReturnNormal"); yield return null;
            Require(JsonUtility.ToJson(app.Session.State) == normal && FileHash(normalSave) == disk && app.SaveLocation == normalSave, "Return to ordinary checkpoint did not preserve exact state.");
        }

        private IEnumerator VerifyV06Targets32()
        {
            phase = "V07Targets32";
            Require(app.Session.State.isDebug && app.Session.State.dice.Count == 32, "Target regression requires the applied 32-die debug workspace.");
            var item = app.Session.State.inventory.Last(i => i.contentId == "I03");
            yield return CaptureResolutionSet("v06-remote-target32", () => InvokePrivate("RemoteTargets", item), true, "RemoteTargetList");
            string before = GameSession.StateHash(app.Session.State), disk = FileHash(app.SaveLocation);
            yield return OpenRemote07(item);RequirePanelRect07(496,496,1280,400);
            Require(!ActiveControl<Button>("RemoteConfirm").IsInteractable(),"Remote drawer must require two explicit distinct targets.");
            yield return WheelToControl("RemoteDieD031"); yield return PressTargetReady("RemoteDieD031"); yield return PressTargetReady("RemoteDieD032");
            yield return PressTargetReady("RemotePipD031_2"); yield return PressTargetReady("RemotePipD032_5");
            Require(ActiveControl<Button>("RemoteConfirm").IsInteractable(), "Remote target32 pair is not confirmable.");
            yield return Capture("v06-remote-D031-D032-selected");
            yield return PressTargetReady("CloseDialog"); yield return null;
            Require(GameSession.StateHash(app.Session.State) == before && FileHash(app.SaveLocation) == disk, "Cancelling remote target selection spent item/roll/RNG or wrote a save.");
            yield return OpenRemote07(item);
            yield return PressTargetReady("RemoteDieD031"); yield return PressTargetReady("RemoteDieD032"); yield return PressTargetReady("RemotePipD031_2"); yield return PressTargetReady("RemotePipD032_5");
            var prior = app.Session.State;
            yield return PressTargetReady("RemoteConfirm"); yield return null;
            if (app.IsBusy) app.SkipVisual(); yield return WaitIdle();
            var after = app.Session.State;
            Require(after.actionSequence == prior.actionSequence + 1 && after.hand.rollsRemaining == prior.hand.rollsRemaining - 1
                && !after.inventory.Any(i => i.instanceId == item.instanceId), "Remote target32 confirmation did not consume exactly one command/item/roll.");
            var a = after.hand.currentResults.Single(r => r.dieId == "D031"); var b = after.hand.currentResults.Single(r => r.dieId == "D032");
            Require(a.currentPip == 2 && b.currentPip == 5 && a.remoteOverride && b.remoteOverride, "Late-list remote targets received wrong pip overrides.");
            Require(after.hand.orderedLockedIds.SequenceEqual(prior.hand.orderedLockedIds), "Remote confirmation changed locked dice.");
            V06Check("remote-target32-ui", "Real scroll/target/pip/confirm/close UI; production UseItem and animation path", new Dictionary<string, object> {
                ["targets"] = new[] { "D031", "D032" }, ["pips"] = new[] { a.currentPip, b.currentPip }, ["cancelWasPure"] = true,
                ["commandDelta"] = after.actionSequence - prior.actionSequence, ["itemConsumedOnce"] = true, ["rollDelta"] = prior.hand.rollsRemaining - after.hand.rollsRemaining });

            // Obtain a valid settled debug Shop through production commands, then install
            // two explicit test offers in its isolated save. This is a UI fixture, not a
            // claim about natural shop probability or normal progression.
            var scene = app.Session.ExportDebugScene(); scene.target = "1"; scene.score = "1";
            Accept(app.Send(new SessionCommand { kind = CommandKind.ApplyDebugScene, debugScene = scene })); yield return WaitIdle();
            Accept(app.Send(new SessionCommand { kind = CommandKind.EndStage })); yield return WaitIdle();
            Accept(app.Send(new SessionCommand { kind = CommandKind.Continue })); yield return WaitIdle();
            var shop = app.Session.State; Require(shop.phase == "Shop", "Debug target test did not reach a real settled shop.");
            yield return VerifyV06ShopRefresh(shop.Clone());
            phase = "V07Targets32";
            shop.shop.offers.Clear();
            var upgrade = new ShopOffer { offerId = "VERIFY_TARGET32_U06", category = "die_upgrade", contentId = "U06",
                batchId = shop.shop.generationId + "/die_upgrade", basePrice = app.Config.Upgrade("U06").buyPrice };
            var deletion = new ShopOffer { offerId = "VERIFY_TARGET32_O04", category = "service", contentId = "O04",
                batchId = shop.shop.generationId + "/service", basePrice = app.Config.Service("O04").baseBuyPrice };
            shop.shop.offers.Add(upgrade); shop.shop.offers.Add(deletion);
            InstallDebugWorkspace(shop, "debug-target32-shop-save");
            yield return OpenShopOffer07(upgrade);
            yield return CaptureResolutionSet("v06-shop-target32");
            before = GameSession.StateHash(app.Session.State); disk = FileHash(app.SaveLocation);
            Require(app.FacePickActive14 && app.FacePickStep14 == "S1", "Upgrade did not open the on-table die picker.");
            Require(!app.canvas.GetComponentsInChildren<Button>(false).Any(b => b.name == "ConfirmPurchase" && b.IsInteractable()),"An upgrade offer must not implicitly choose or purchase a target.");
            yield return SelectShopDie14("D032"); yield return PressTargetReady("Face_F01");
            yield return Capture("v06-upgrade-D032-F01-preview");
            yield return PressTargetReady("CancelFacePick14"); yield return null;
            Require(GameSession.StateHash(app.Session.State) == before && FileHash(app.SaveLocation) == disk, "Cancelling late-list upgrade selection mutated state/wallet/RNG.");
            yield return OpenShopOffer07(upgrade); yield return SelectShopDie14("D032"); yield return PressTargetReady("Face_F01");
            prior = app.Session.State; yield return PressTargetReady("ConfirmPurchase"); yield return WaitIdle(); after = app.Session.State;
            Require(after.actionSequence == prior.actionSequence + 1 && after.dice.Single(d => d.dieId == "D032").faces.Single(f => f.faceId == "F01").isGold
                && after.shop.offers.Single(o => o.offerId == upgrade.offerId).sold && after.gold < prior.gold, "Late-list face purchase did not commit once on D032/F01.");
            before = GameSession.StateHash(after); disk = FileHash(app.SaveLocation);
            yield return OpenShopOffer07(deletion); yield return SelectShopDie14("D031");
            yield return Capture("v06-delete-D031-preview"); yield return PressTargetReady("CancelFacePick14"); yield return null;
            Require(GameSession.StateHash(app.Session.State) == before && FileHash(app.SaveLocation) == disk, "Cancelling late-list deletion changed state.");
            yield return OpenShopOffer07(deletion); yield return SelectShopDie14("D031");
            prior = app.Session.State; yield return PressTargetReady("ConfirmPurchase"); yield return WaitIdle(); after = app.Session.State;
            Require(after.actionSequence == prior.actionSequence + 1 && after.dice.Count == 31 && !after.dice.Any(d => d.dieId == "D031")
                && after.dice.Any(d => d.dieId == "D032") && after.shop.offers.Single(o => o.offerId == deletion.offerId).sold,
                "Late-list deletion affected wrong die or failed its single transaction.");
            Require(FileHash(normalSave) == normalSaveHash, "Target32 debug fixtures modified ordinary checkpoint.");
            V06Check("shop-target32-ui", "Three actual resolutions + real target/face/cancel/confirm UI on valid isolated Shop", new Dictionary<string, object> {
                ["upgradeDie"] = "D032", ["upgradeFace"] = "F01", ["deletedDie"] = "D031", ["remainingDice"] = after.dice.Count,
                ["cancelUpgradeWasPure"] = true, ["cancelDeletionWasPure"] = true, ["normalCheckpointUnchanged"] = true });
        }

        private string ShopQuoteFingerprint(bool controllers)
        {
            return Json(app.Session.State.shop.offers.Where(o => (o.category == "controller") == controllers).OrderBy(o => o.offerId)
                .Select(o => new Dictionary<string, object> { ["offer"] = JsonUtility.ToJson(o),
                    ["quotedPrice"] = app.Session.GetOfferPrice(o), ["quotedNetPrice"] = app.Session.GetOfferNetPrice(o) }).ToArray());
        }
        private void RequireRefreshLabel(int price)
        {
            Require(app.Session.GetRefreshPrice() == price, "Refresh session price differs from expected " + price);
            var refresh = ActiveControl<Button>("RefreshControllers").transform;
            string label = refresh.Find("Label").GetComponent<TextMeshProUGUI>().text;
            bool pending = app.Session.IsLootPending;
            long gold = app.Session.State.gold;
            string expected = pending ? "先领战利品" : gold < price ? "还差 " + (price - gold) : price == 0 ? "免费刷新" : "刷新";
            var amount = refresh.Find("RefreshPrice")?.GetComponent<TextMeshProUGUI>();
            Require(label == expected && (pending || price == 0 ? amount == null : amount != null && amount.text == price.ToString()),
                "Visible refresh caption or price differs from the session quote: " + label + " " + amount?.text);
        }
        private IEnumerator VerifyRefreshClick(int price, List<Dictionary<string, object>> transactions)
        {
            RequireRefreshLabel(price);
            var before = app.Session.State;
            string others = ShopQuoteFingerprint(false), controllers = ShopQuoteFingerprint(true);
            string[] oldIds = before.shop.offers.Where(o => o.category == "controller").Select(o => o.offerId).ToArray();
            Require(oldIds.Length > 0 && before.shop.offers.Any(o => o.category != "controller"), "Refresh fixture must include controllers and other shelves.");
            yield return PressTargetReady("RefreshControllers"); yield return WaitIdle();
            var after = app.Session.State;
            Require(after.actionSequence == before.actionSequence + 1 && after.gold == before.gold - price,
                "Visible refresh did not commit exactly one command and quoted charge.");
            Require(after.shop.controllerRefreshCount == before.shop.controllerRefreshCount + 1 && after.shop.controllerGeneration == before.shop.controllerGeneration + 1,
                "Refresh count or quote generation did not increment once.");
            Require(ShopQuoteFingerprint(false) == others && ShopQuoteFingerprint(true) != controllers
                && !after.shop.offers.Any(o => oldIds.Contains(o.offerId)), "Refresh changed another shelf or kept the old controller quotes.");
            Require(after.diceRngState == before.diceRngState && after.effectRngState == before.effectRngState && after.shopRngState != before.shopRngState,
                "Refresh consumed the wrong RNG stream or did not draw its controller quotes.");
            var restored = new AtomicSaveStore(app.SaveLocation, app.Config, SaveSlotPolicy.Debug).Load();
            Require(restored != null && GameSession.StateHash(restored) == GameSession.StateHash(after), "Refreshed quotes were not persisted exactly.");
            int next = app.Session.GetRefreshPrice(); RequireRefreshLabel(next);
            transactions.Add(new Dictionary<string, object> { ["charged"] = price, ["nextPrice"] = next,
                ["beforeGold"] = before.gold, ["afterGold"] = after.gold, ["actionSequence"] = after.actionSequence,
                ["oldOfferIds"] = oldIds, ["newOfferIds"] = after.shop.offers.Where(o => o.category == "controller").Select(o => o.offerId).ToArray(),
                ["otherQuotesBefore"] = others, ["otherQuotesAfter"] = ShopQuoteFingerprint(false),
                ["shopRngBefore"] = before.shopRngState, ["shopRngAfter"] = after.shopRngState, ["diskMatches"] = true });
            File.WriteAllText(Path.Combine(configuredDirectory, "v06-shop-refresh-transactions.json"), Json(transactions), Encoding.UTF8);
        }
        private IEnumerator ReopenRefreshShop()
        {
            string state = GameSession.StateHash(app.Session.State), disk = FileHash(app.SaveLocation);
            string controllers = ShopQuoteFingerprint(true), others = ShopQuoteFingerprint(false);
            int price = app.Session.GetRefreshPrice();
            app.ShowDebugPanel(); yield return PressTargetReady("ResumeDebugSave"); yield return PressTargetReady("RunDebugScene");
            yield return null;
            Require(GameSession.StateHash(app.Session.State) == state && FileHash(app.SaveLocation) == disk
                && ShopQuoteFingerprint(true) == controllers && ShopQuoteFingerprint(false) == others,
                "Closing/reopening the shop through saved debug workspace redrew quotes or changed state/RNG/save.");
            RequireRefreshLabel(price);
        }
        private IEnumerator VerifyV06ShopRefresh(RunState generatedShop)
        {
            phase = "V07ShopRefreshUi";
            Require(generatedShop.debugWorkspace && generatedShop.phase == "Shop" && generatedShop.shop.controllerRefreshCount == 0,
                "Refresh UI requires a freshly generated valid debug Shop.");
            var fixture = generatedShop.Clone(); fixture.gold = 1000; fixture.freeFirstRefreshOwned = false;
            InstallDebugWorkspace(fixture, "debug-refresh-shop-save"); yield return null;
            var transactions = new List<Dictionary<string, object>>();
            foreach (int price in new[] { 3, 5, 7 })
            {
                yield return VerifyRefreshClick(price, transactions);
                RequireRefreshLabel(price + 2);
                yield return Capture("v06-shop-refresh-after-charge-" + price);
                yield return ReopenRefreshShop();
            }
            Require(FileHash(normalSave) == normalSaveHash, "Shop refresh fixture modified ordinary checkpoint.");
            V06Check("shop-controller-refresh-ui", "Visible button first-hit raycast + real click; exact 3/5/7 charges; actual saved-workspace reopen", new Dictionary<string, object> {
                ["charges"] = new[] { 3, 5, 7 }, ["nextPrices"] = new[] { 5, 7, 9 }, ["otherShelfQuotesUnchanged"] = true,
                ["controllerQuotesReplaced"] = true, ["saveAndReopenNoRedraw"] = true, ["normalCheckpointUnchanged"] = true });

            fixture = generatedShop.Clone(); fixture.gold = 1000; fixture.freeFirstRefreshOwned = false;
            fixture.shop.offers.RemoveAll(o => o.contentId == "O07");
            var service = new ShopOffer { offerId = "OFFER_" + (fixture.nextOfferSerial++).ToString("D5"), category = "service", contentId = "O07",
                batchId = fixture.shop.generationId + "/service", basePrice = app.Config.Service("O07").baseBuyPrice };
            fixture.shop.offers.Add(service);
            InstallDebugWorkspace(fixture, "debug-free-refresh-shop-save"); yield return null;
            long priceBefore = app.Session.GetOfferNetPrice(service), goldBefore = app.Session.State.gold;
            long seqBefore = app.Session.State.actionSequence;
            yield return OpenShopOffer07(service); yield return PressTargetReady("ConfirmPurchase"); yield return WaitIdle();
            Require(app.Session.State.freeFirstRefreshOwned && app.Session.State.gold == goldBefore - priceBefore
                && app.Session.State.actionSequence == seqBefore + 1 && app.Session.State.shop.controllerRefreshCount == 0
                && app.Session.State.shop.offers.Single(o => o.offerId == service.offerId).sold,
                "O07 UI purchase did not apply the free first refresh service once.");
            yield return null; RequireRefreshLabel(0);
            yield return Capture("v06-shop-free-first-refresh-0");
            yield return VerifyRefreshClick(0, transactions); RequireRefreshLabel(5); yield return ReopenRefreshShop();
            yield return VerifyRefreshClick(5, transactions); RequireRefreshLabel(7); yield return ReopenRefreshShop();
            Require(FileHash(normalSave) == normalSaveHash, "Free-refresh service fixture modified ordinary checkpoint.");
            V06Check("shop-free-first-refresh-service-ui", "Actual O07 inspect/confirm UI purchase followed by visible refresh clicks and saved reopen", new Dictionary<string, object> {
                ["servicePrice"] = priceBefore, ["charges"] = new[] { 0, 5 }, ["nextPrices"] = new[] { 5, 7 },
                ["otherShelfQuotesUnchanged"] = true, ["saveAndReopenNoRedraw"] = true, ["normalCheckpointUnchanged"] = true });
        }

        private readonly List<Dictionary<string, object>> uiRenderReadiness = new List<Dictionary<string, object>>();
        private static IEnumerator WaitForRenderedUi(Func<bool> ready, Func<double> clock, Action observe, string target)
        {
            double deadline = clock() + 2;
            while (true)
            {
                observe();
                Require(clock() <= deadline, "UI graphic did not acquire rendered Canvas depth within 2 seconds: " + target);
                if (ready()) yield break;
                yield return null;
            }
        }
        private readonly List<Dictionary<string, object>> target32PointerDiagnostics = new List<Dictionary<string, object>>();
        private IEnumerator PressTargetReady(string name, string parentName = null)
        {
            // Newly rebuilt graphics acquire valid Canvas depth/culling during the real
            // frame. Waiting here is not permission to dispatch through an obstruction.
            yield return null;
            Button FindButton() => parentName == null ? ActiveControl<Button>(name) : app.canvas.GetComponentsInChildren<Transform>(false)
                .Single(t => t.gameObject.activeInHierarchy && t.name == parentName).GetComponentsInChildren<Button>(false).Single(b => b.name == name);
            var button = FindButton();
            var readinessSamples = new List<Dictionary<string, object>>();
            var readiness = new Dictionary<string, object> { ["target"] = name, ["parent"] = parentName, ["samples"] = readinessSamples, ["ready"] = false };
            uiRenderReadiness.Add(readiness);
            try
            {
                // Capture returns at EndOfFrame. A modal created afterwards has missed
                // that frame's Canvas submission; one null yield can still be too early.
                // Await only actual graphic registration, never a favorable raycast result.
                yield return WaitForRenderedUi(() => button.targetGraphic != null && button.targetGraphic.isActiveAndEnabled && button.targetGraphic.depth >= 0,
                    () => Time.realtimeSinceStartupAsDouble, () => {
                        button = FindButton(); Canvas.ForceUpdateCanvases();
                        readinessSamples.Add(new Dictionary<string, object> { ["frame"] = Time.frameCount, ["realtime"] = Time.realtimeSinceStartupAsDouble,
                            ["depth"] = button.targetGraphic == null ? -1 : button.targetGraphic.depth,
                            ["graphicEnabled"] = button.targetGraphic != null && button.targetGraphic.isActiveAndEnabled,
                            ["focused"] = Application.isFocused });
                    }, name);
                readiness["ready"] = true;
            }
            finally
            {
                File.WriteAllText(Path.Combine(configuredDirectory, "v06-ui-render-readiness.json"), Json(uiRenderReadiness), Encoding.UTF8);
            }
            Require(button.IsInteractable(), "Verification UI button disabled: " + name);
            Vector2 point = VisiblePoint(button);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            var screenCorners = corners.Select(c => RectTransformUtility.WorldToScreenPoint(null, c)).ToArray();
            bool insideScreen = screenCorners.All(c => c.x >= -.5f && c.x <= Screen.width + .5f && c.y >= -.5f && c.y <= Screen.height + .5f);
            bool insideMasks = button.GetComponentsInParent<Mask>().Where(m => m.enabled).All(m =>
                screenCorners.All(c => RectTransformUtility.RectangleContainsScreenPoint((RectTransform)m.transform, c, null)));
            var e = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits);
            var firstButton = hits.Count == 0 ? null : hits[0].gameObject.GetComponentInParent<Button>();
            var graphic = button.targetGraphic;
            target32PointerDiagnostics.Add(new Dictionary<string, object> {
                ["frame"] = Time.frameCount, ["target"] = name, ["parent"] = parentName, ["focused"] = Application.isFocused,
                ["screenWidth"] = Screen.width, ["screenHeight"] = Screen.height, ["insideScreen"] = insideScreen,
                ["insideAllMasks"] = insideMasks, ["graphicDepth"] = graphic == null ? -1 : graphic.depth,
                ["graphicCulled"] = graphic != null && graphic.canvasRenderer.cull,
                ["firstHit"] = hits.Count == 0 ? null : hits[0].gameObject.name,
                ["firstButton"] = firstButton == null ? null : firstButton.name, ["firstButtonIsTarget"] = firstButton == button,
                ["hits"] = hits.Take(8).Select(h => h.gameObject.name).ToArray() });
            File.WriteAllText(Path.Combine(configuredDirectory, "v06-target32-raycasts.json"), Json(target32PointerDiagnostics), Encoding.UTF8);
            Require(insideScreen && insideMasks, "Target32 control is not completely visible: " + name);
            Require(firstButton == button, "Target32 first raycast is not the intended button: " + name + "; first hit " + (hits.Count == 0 ? "none" : hits[0].gameObject.name));
            ExecuteEvents.Execute(button.gameObject, e, ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        private PointerEventData BeginControllerDrag(string id)
        {
            var card = ActiveControl<Button>("OrderCard" + id);
            var e = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = VisiblePoint(card) };
            ExecuteEvents.Execute(card.gameObject, e, ExecuteEvents.beginDragHandler);
            Require(app.IsControllerDragging, "Actual controller BeginDrag handler did not start.");
            return e;
        }
        private void EndControllerDrag(string id, PointerEventData e, Vector2 destination)
        {
            var card = ActiveControl<Button>("OrderCard" + id); e.position = destination;
            ExecuteEvents.Execute(card.gameObject, e, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(card.gameObject, e, ExecuteEvents.endDragHandler);
        }
        private static RunState CreateBrokenMimicChainState(GameConfig config)
        {
            var chain = GameSession.CreateDebugWorkspace(config, new MemorySaveStore()).State; chain.isDebug = true;
            chain.controllers = Enumerable.Range(1, 15).Select(i => new ControllerInstance { definitionId = i == 15 ? "C46" : "C41", instanceId = "ITEM_" + i.ToString("D5"), acquiredSerial = i, enchantmentId = "none" }).ToList();
            chain.nextItemSerial = 16;
            var session = new GameSession(config, new MemorySaveStore(), chain);
            Accept(session.Execute(new SessionCommand { kind = CommandKind.StartStage, commandId = "chain-start", expectedActionSequence = 0 }));
            chain = session.State; chain.controllers.RemoveAt(14); chain.stage.destroyedControllerIds.Add("ITEM_00015");
            return chain;
        }
        private IEnumerator VerifyV06ControllerDrag()
        {
            phase = "V07ControllerDrag";
            var state = GameSession.CreateDebugWorkspace(app.Config, new MemorySaveStore()).State;
            state.isDebug = true;
            string[] definitions = { "C41", "C21", "C46" };
            state.controllers = definitions.Select((id, i) => new ControllerInstance { definitionId = id, instanceId = "ITEM_" + (i + 1).ToString("D5"), acquiredSerial = i + 1, enchantmentId = "none" }).ToList();
            state.nextItemSerial = 4;
            InstallDebugWorkspace(state, "debug-drag-save");
            int capacityBefore = app.Session.EffectiveCapacity;
            app.ShowControllerOrder(); yield return null;
            yield return SetActualResolution(1280, 720); yield return null;
            Require(ActiveControl<Button>("OrderCard" + state.controllers[0].instanceId) != null, "Controller order panel did not survive native resize.");
            string first = state.controllers[0].instanceId, last = state.controllers[2].instanceId;
            var e = BeginControllerDrag(first);
            var target = ActiveControl<Button>("OrderCard" + last); var rect = (RectTransform)target.transform;
            var destination = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(new Vector3(rect.rect.xMax - 8, rect.rect.center.y)));
            yield return Capture("v06-controller-drag-preview");
            EndControllerDrag(first, e, destination); yield return null;
            var ordered = app.Session.State;
            Require(ordered.actionSequence == state.actionSequence + 1 && ordered.controllers.Last().instanceId == first, "Real drag did not commit exactly one permutation.");
            Require(app.Session.EffectiveCapacity < capacityBefore, "C41 right-neighbor change did not update effective capacity.");
            Require(ordered.gold == state.gold && ordered.diceRngState == state.diceRngState && ordered.shopRngState == state.shopRngState && ordered.effectRngState == state.effectRngState, "Reorder consumed wallet or RNG.");
            yield return Capture("v06-controller-drag-committed");
            string exact = JsonUtility.ToJson(ordered), disk = FileHash(app.SaveLocation);
            e = BeginControllerDrag(first); var point = e.position;
            EndControllerDrag(first, e, point); yield return null;
            Require(JsonUtility.ToJson(app.Session.State) == exact && FileHash(app.SaveLocation) == disk, "Same-slot drop must be a true no-op.");
            e = BeginControllerDrag(first); EndControllerDrag(first, e, new Vector2(-50, -50)); yield return null;
            Require(JsonUtility.ToJson(app.Session.State) == exact && FileHash(app.SaveLocation) == disk, "Outside drop changed persisted state.");
            BeginControllerDrag(first); yield return EscapeThroughInputSystem("controller-drag-cancel");
            Require(!app.IsControllerDragging && JsonUtility.ToJson(app.Session.State) == exact && FileHash(app.SaveLocation) == disk, "Esc did not cancel drag without changes.");
            BeginControllerDrag(first); InvokePrivate("OnApplicationFocus", false); yield return null;
            Require(!app.IsControllerDragging && JsonUtility.ToJson(app.Session.State) == exact, "Focus-loss callback did not cancel drag.");
            V06Check("controller-drag-and-cancel", "uGUI BeginDrag/Drag/EndDrag events; InputSystem Escape; focus callback (not physical Alt-Tab)", new Dictionary<string, object> {
                ["capacityBefore"] = capacityBefore, ["capacityAfter"] = app.Session.EffectiveCapacity, ["sameSlotNoop"] = true, ["outsideCancelled"] = true, ["escapeCancelled"] = true,
                ["focusCallbackCancelled"] = true, ["physicalFocusLoss"] = "not_executed", ["statePreserved"] = true
            });
            InvokePrivate("CloseModal"); Accept(app.Send(new SessionCommand { kind = CommandKind.StartStage })); yield return WaitIdle();
            app.ShowControllerOrder(); yield return null;
            var frozenCard = ActiveControl<Button>("OrderCard" + first);
            ExecuteEvents.Execute(frozenCard.gameObject, new PointerEventData(EventSystem.current) { position = VisiblePoint(frozenCard), button = PointerEventData.InputButton.Left }, ExecuteEvents.beginDragHandler);
            Require(!app.IsControllerDragging, "Started-stage controller order was draggable.");
            V06Check("controller-stage-frozen", "Attempted actual BeginDrag after StartStage", true);
            // Independent, explicitly damaged debug fixture exercises a chain whose
            // terminal owner disappeared after StartStage. Frozen bindings may not rebind.
            var chain = CreateBrokenMimicChainState(app.Config);
            InstallDebugWorkspace(chain, "debug-chain-save"); app.ShowControllerOrder(); yield return null;
            Require(ControllerRules.ResolveSources(app.Session.State.controllers.ToArray(), app.Session.State.stage.mimicBindings, null, app.Session.State.trait).All(s => s.abilityId == null), "Destroyed terminal owner rebound in a long mimic chain.");
            string firstLabel = ActiveControl<Button>("OrderCardITEM_00001").GetComponentInChildren<TextMeshProUGUI>().text;
            string lastLabel = ActiveControl<Button>("OrderCardITEM_00014").GetComponentInChildren<TextMeshProUGUI>().text;
            Require(firstLabel.Contains("右边的卡不能复制") && lastLabel.Contains("复制对象已损坏"), "Long-chain invalid/destroyed hints are missing from actual cards.");
            yield return Capture("v06-mimic-chain-invalid-first"); yield return WheelToControl("OrderCardITEM_00014");
            yield return Capture("v06-mimic-chain-destroyed-last");
            V06Check("long-mimic-chain-destroyed-owner-ui", "14 C41 frozen chain; actual rendered first/last labels; dedicated debug fixture", new Dictionary<string, object> { ["firstLabel"] = firstLabel, ["lastLabel"] = lastLabel });
            app.ReturnNormalWorkspace(); yield return null;
            yield return SetActualResolution(1920, 1080); app.Refresh();
            Require(FileHash(normalSave) == normalSaveHash, "Controller fixture modified ordinary save.");
        }

        private Dictionary<string, object> NativeExperimentFrame()
        {
            var actual = ActualDisplay(); var r = Screen.currentResolution;
            actual["frame"] = Time.frameCount; actual["realtime"] = Time.realtimeSinceStartupAsDouble;
            actual["currentResolutionWidth"] = r.width; actual["currentResolutionHeight"] = r.height;
            actual["currentResolutionRefreshNumerator"] = r.refreshRateRatio.numerator;
            actual["currentResolutionRefreshDenominator"] = r.refreshRateRatio.denominator;
            actual["productionPending"] = app.DisplayPreferences.IsPending;
            actual["productionTransitioning"] = app.DisplayPreferences.IsTransitioning;
            return actual;
        }
        private void PersistNativeExperiment(Dictionary<string, object> record)
        {
            File.WriteAllText(Path.Combine(configuredDirectory, "native-experiment.json"), Json(record), Encoding.UTF8);
        }
        // A diagnostic subroutine captures failures so its caller always reaches the
        // bounded native restoration. It never turns a failed acceptance into a pass.
        private IEnumerator NativeExperimentGuard(IEnumerator routine, Action<Exception> failed)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(routine);
            while (stack.Count > 0)
            {
                var current = stack.Peek(); bool moved = false; object next = null; Exception error = null;
                try { moved = current.MoveNext(); if (moved) next = current.Current; }
                catch (Exception ex) { error = ex; }
                if (error != null)
                {
                    while (stack.Count > 0)
                    {
                        try { (stack.Pop() as IDisposable)?.Dispose(); }
                        catch (Exception cleanup) { error = new AggregateException(error, cleanup); }
                    }
                    failed(error); yield break;
                }
                if (!moved) { (stack.Pop() as IDisposable)?.Dispose(); continue; }
                if (next is IEnumerator child) stack.Push(child); else yield return next;
            }
        }
        private IEnumerator NativeExperimentArms(Dictionary<string, object> record, List<Dictionary<string, object>> arms, DisplayChoice original)
        {
            var display = Screen.mainWindowDisplayInfo;
            int width = display.width, height = display.height;
            var modes = Screen.resolutions.Where(r => r.width == width && r.height == height).ToArray();
            for (int armIndex = 0; armIndex < 3; armIndex++)
            {
                string id = armIndex == 0 ? "enumerated-nearest-current-refresh" : armIndex == 1 ? "default-refresh-overload" : "lowest-enumerated-refresh";
                bool explicitRefresh = armIndex != 1;
                var frames = new List<Dictionary<string, object>>();
                var arm = new Dictionary<string, object> { ["id"] = id, ["targetWidth"] = width, ["targetHeight"] = height,
                    ["targetMode"] = FullScreenMode.ExclusiveFullScreen.ToString(), ["explicitRefresh"] = explicitRefresh,
                    ["before"] = NativeExperimentFrame(), ["frames"] = frames };
                arms.Add(arm); PersistNativeExperiment(record);
                if (explicitRefresh && modes.Length == 0)
                { arm["status"] = "not_executed_no_matching_enumerated_resolution"; PersistNativeExperiment(record); continue; }
                RefreshRate refresh = default;
                if (explicitRefresh)
                {
                    var selected = armIndex == 0 ? modes.OrderBy(r => Math.Abs(r.refreshRateRatio.value - display.refreshRate.value)).First()
                        : modes.OrderBy(r => r.refreshRateRatio.value).First();
                    refresh = selected.refreshRateRatio;
                    arm["requestedRefreshNumerator"] = refresh.numerator; arm["requestedRefreshDenominator"] = refresh.denominator;
                }
                arm["status"] = "observing"; PersistNativeExperiment(record);
                try
                {
                    if (explicitRefresh) Screen.SetResolution(width, height, FullScreenMode.ExclusiveFullScreen, refresh);
                    else Screen.SetResolution(width, height, FullScreenMode.ExclusiveFullScreen);
                }
                catch (Exception ex) { arm["requestException"] = ex.ToString(); }
                double start = Time.realtimeSinceStartupAsDouble;
                int trailingExactFrames = 0;
                frames.Add(NativeExperimentFrame());
                while (Time.realtimeSinceStartupAsDouble - start < 5)
                {
                    yield return null; frames.Add(NativeExperimentFrame());
                    trailingExactFrames = Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen && Screen.width == width && Screen.height == height ? trailingExactFrames + 1 : 0;
                }
                arm["observedSeconds"] = Time.realtimeSinceStartupAsDouble - start;
                arm["exclusiveExactTrailingFrames"] = trailingExactFrames;
                arm["exclusiveExactAtEnd"] = trailingExactFrames >= 3;
                arm["end"] = NativeExperimentFrame(); arm["status"] = "observed_not_acceptance";
                PersistNativeExperiment(record);
                yield return SetActualResolution(original.width, original.height);
                arm["restoredWindowedThreeStableFrames"] = true; arm["restored"] = NativeExperimentFrame();
                Require(!app.DisplayPreferences.IsPending && !app.DisplayPreferences.IsTransitioning, "Production display preferences became active during direct native experiment.");
                PersistNativeExperiment(record);
            }
        }
        private IEnumerator VerifyNativeDisplayExperiment()
        {
            phase = "NativeDisplayExperiment";
            Require(!app.DisplayPreferences.IsPending && !app.DisplayPreferences.IsTransitioning && Screen.fullScreenMode == FullScreenMode.Windowed,
                "Native experiment requires a settled window and inactive production display preferences.");
            var original = app.DisplayPreferences.ReadActual();
            var arms = new List<Dictionary<string, object>>();
            var record = new Dictionary<string, object> { ["schema"] = "p07-native-display-experiment-1", ["artVersion"] = GameApp.ArtVersion, ["probeRevision"] = ProbeRevision, ["status"] = "diagnostic_running",
                ["scope"] = "Native Screen.SetResolution only; no normal/debug/stress/production-display acceptance",
                ["probeRevision"] = ProbeRevision, ["processId"] = System.Diagnostics.Process.GetCurrentProcess().Id,
                ["environment"] = environment, ["buildIdentity"] = Resources.Load<TextAsset>("BuildIdentity")?.text,
                ["original"] = NativeExperimentFrame(), ["arms"] = arms, ["normalPassed"] = false, ["debugPassed"] = false, ["stressPassed"] = false,
                ["availableResolutions"] = Screen.resolutions.Select(r => new Dictionary<string, object> { ["width"] = r.width, ["height"] = r.height,
                    ["refreshNumerator"] = r.refreshRateRatio.numerator, ["refreshDenominator"] = r.refreshRateRatio.denominator }).ToArray() };
            PersistNativeExperiment(record); WriteReport("diagnostic_running", null, -1);
            Exception failure = null;
            try { yield return NativeExperimentGuard(NativeExperimentArms(record, arms, original), ex => failure = ex); }
            finally
            {
                // On interruption issue an immediate native restore request; the normal
                // continuation below always verifies exact dimensions for three frames.
                bool restored = Screen.fullScreenMode == FullScreenMode.Windowed && Screen.width == original.width && Screen.height == original.height;
                record["finallyAlreadyRestored"] = restored;
                if (!restored) { Screen.fullScreenMode = FullScreenMode.Windowed; Screen.SetResolution(original.width, original.height, FullScreenMode.Windowed); record["finallyRestoreRequested"] = true; }
                record["failure"] = failure?.ToString(); PersistNativeExperiment(record);
            }
            yield return SetActualResolution(original.width, original.height);
            record["finalRestoreThreeStableFrames"] = true; record["finalActual"] = NativeExperimentFrame();
            record["unityErrors"] = unityErrors.ToArray();
            Require(!app.DisplayPreferences.IsPending && !app.DisplayPreferences.IsTransitioning && app.Session.State == null && !File.Exists(normalSave), "Native experiment changed production preferences or created game state.");
            record["productionPreferencesInactive"] = true; record["gameStateAndSaveAbsent"] = true;
            if (failure != null) { record["status"] = "diagnostic_failed"; PersistNativeExperiment(record); throw failure; }
            record["status"] = "diagnostic_completed"; PersistNativeExperiment(record);
            WriteReport("diagnostic_completed", null, 0); finished = true;
            Debug.Log("P06_NATIVE_DISPLAY_DIAGNOSTIC_COMPLETED " + configuredDirectory); Application.Quit(0);
        }

        private readonly List<Dictionary<string, object>> displayTransitions = new List<Dictionary<string, object>>();
        private Dictionary<string, object> activeDisplayTransition;
        private List<Dictionary<string, object>> activeDisplayFrames;
        private void PersistDisplayDiagnostics()
        {
            if (displayTransitions.Count == 0 || string.IsNullOrEmpty(configuredDirectory)) return;
            Directory.CreateDirectory(configuredDirectory);
            File.WriteAllText(Path.Combine(configuredDirectory, "v06-native-display-transitions.json"), Json(displayTransitions), Encoding.UTF8);
        }
        private void BeginDisplayDiagnostic(string id, DisplayChoice target, string method)
        {
            Require(!sampling, "Display diagnostics must stay outside pressure sampling.");
            activeDisplayFrames = new List<Dictionary<string, object>>();
            activeDisplayTransition = new Dictionary<string, object> {
                ["id"] = id, ["method"] = method, ["requested"] = target == null ? null : new Dictionary<string, object> {
                    ["display"] = target.displayName, ["width"] = target.width, ["height"] = target.height,
                    ["mode"] = target.mode.ToString(), ["nativeWidth"] = target.nativeWidth, ["nativeHeight"] = target.nativeHeight,
                    ["refreshNumerator"] = target.refreshNumerator, ["refreshDenominator"] = target.refreshDenominator },
                ["availableResolutions"] = Screen.resolutions.Select(r => new Dictionary<string, object> {
                    ["width"] = r.width, ["height"] = r.height,
                    ["refreshNumerator"] = r.refreshRateRatio.numerator, ["refreshDenominator"] = r.refreshRateRatio.denominator }).ToArray(),
                ["frames"] = activeDisplayFrames, ["status"] = "requested" };
            displayTransitions.Add(activeDisplayTransition);
            SampleDisplayDiagnostic("before-native-request"); PersistDisplayDiagnostics();
        }
        private void SampleDisplayDiagnostic(string stage)
        {
            if (activeDisplayFrames == null) return;
            var prefs = app.DisplayPreferences;
            activeDisplayFrames.Add(new Dictionary<string, object> { ["stage"] = stage, ["frame"] = Time.frameCount,
                ["realtime"] = Time.realtimeSinceStartupAsDouble, ["actual"] = ActualDisplay(), ["notice"] = prefs.Notice,
                ["pending"] = prefs.IsPending, ["canConfirm"] = prefs.CanConfirm, ["transitioning"] = prefs.IsTransitioning });
        }
        private bool ApplyDisplayDiagnostic(string id, DisplayChoice target)
        {
            BeginDisplayDiagnostic(id, target, "DisplayPreferences.Apply actual Native path");
            bool accepted = app.DisplayPreferences.Apply(target);
            activeDisplayTransition["applyAccepted"] = accepted;
            SampleDisplayDiagnostic("after-apply-return"); PersistDisplayDiagnostics();
            return accepted;
        }
        private IEnumerator DisplayReady()
        {
            if (activeDisplayTransition == null) BeginDisplayDiagnostic("await-native-readback", null, "Existing transition observed without replacing native behavior");
            double until = Time.realtimeSinceStartupAsDouble + 14;
            try
            {
                SampleDisplayDiagnostic("native-await-begin");
                while (app.DisplayPreferences.IsTransitioning && Time.realtimeSinceStartupAsDouble < until)
                { yield return null; SampleDisplayDiagnostic("native-await-frame"); }
                Require(!app.DisplayPreferences.IsTransitioning, "Native display transition exceeded timeout.");
                yield return null; SampleDisplayDiagnostic("native-await-settled");
                activeDisplayTransition["status"] = "transition_finished_requires_caller_assertions";
            }
            finally
            {
                SampleDisplayDiagnostic("native-await-finally"); PersistDisplayDiagnostics();
                activeDisplayTransition = null; activeDisplayFrames = null;
            }
        }
        private Dictionary<string, object> ActualDisplay()
        {
            var d = app.DisplayPreferences.ReadActual();
            return new Dictionary<string, object> { ["display"] = d.displayName, ["width"] = d.width, ["height"] = d.height, ["mode"] = d.mode.ToString(), ["nativeWidth"] = d.nativeWidth, ["nativeHeight"] = d.nativeHeight, ["refreshNumerator"] = d.refreshNumerator, ["refreshDenominator"] = d.refreshDenominator, ["focused"] = Application.isFocused };
        }
        private void DisplayRecord(string id, string status, string reason = null, DisplayChoice requested = null, RectInt? requestWorkArea = null)
        {
            var record = new Dictionary<string, object> { ["id"] = id, ["status"] = status, ["reason"] = reason, ["artVersion"] = GameApp.ArtVersion, ["probeRevision"] = ProbeRevision, ["actualNativeReadback"] = ActualDisplay() };
            if (requested != null) record["requested"] = requested;
            if (requestWorkArea.HasValue) record["requestWorkArea"] = new Dictionary<string, object> { ["width"] = requestWorkArea.Value.width, ["height"] = requestWorkArea.Value.height };
            displayChecks.Add(record);
            File.WriteAllText(Path.Combine(configuredDirectory, "v06-display-checks.json"), Json(displayChecks), Encoding.UTF8);
        }
        private static bool SameRequestedDisplay(DisplayChoice actual, DisplayChoice requested)
        {
            return actual != null && requested != null && actual.displayName == requested.displayName
                && actual.width == requested.width && actual.height == requested.height && actual.mode == requested.mode;
        }
        private static void RequireConfirmedDisplay(DisplayChoice requested, DisplayChoice actual, string persisted)
        {
            Require(SameRequestedDisplay(actual, requested), "Confirmed native display differs from the requested display, dimensions or mode.");
            Require(JsonMember(persisted, "pending") == "false", "Confirmed display preference remains pending on disk.");
            string confirmedJson = JsonMember(persisted, "confirmed");
            Require(confirmedJson != "null", "Persisted confirmed display is missing.");
            var confirmed = JsonUtility.FromJson<DisplayChoice>(confirmedJson);
            Require(SameRequestedDisplay(confirmed, requested), "Persisted confirmed display differs from the requested display, dimensions or mode.");
        }
        private IEnumerator VerifyConfirmedWindow(string label, DisplayChoice requested)
        {
            var prefs = app.DisplayPreferences;
            BeginDisplayDiagnostic(label + "-confirmed", requested, "Post-confirmation native readback and persisted preference; at least 3 frames and 250 ms, bounded to 2 seconds");
            double start = Time.realtimeSinceStartupAsDouble; int observedFrames = 0; bool passed = false;
            try
            {
                do
                {
                    yield return null; SampleDisplayDiagnostic("post-confirm-frame"); observedFrames++;
                    Require(Time.realtimeSinceStartupAsDouble - start < 2, "Confirmed window observation exceeded its two-second bound.");
                    Require(!prefs.IsPending && !prefs.IsTransitioning && SameRequestedDisplay(prefs.ReadActual(), requested), "Native window changed after confirmation.");
                } while (observedFrames < 3 || Time.realtimeSinceStartupAsDouble - start < .25);
                string settings = (string)GetPrivate(prefs, "path");
                RequireConfirmedDisplay(requested, prefs.ReadActual(), File.ReadAllText(settings, Encoding.UTF8));
                passed = true;
            }
            finally
            {
                activeDisplayTransition["status"] = passed ? "confirmed_native_and_persisted_match" : "confirmed_readback_failed";
                SampleDisplayDiagnostic("post-confirm-finally"); PersistDisplayDiagnostics(); activeDisplayTransition = null; activeDisplayFrames = null;
            }
        }
        private IEnumerator VerifyV06Displays()
        {
            phase = "V07NativeDisplay";
            var prefs = app.DisplayPreferences;
            string before = JsonUtility.ToJson(app.Session.State), disk = FileHash(normalSave);
            yield return PressTargetReady("Pause");yield return PressTargetReady("Settings");yield return PressTargetReady("SettingsTab1");yield return PressTargetReady("DisplaySettings");
            foreach (int mode in new[] { 0, 1, 2 })
            {
                yield return PressTargetReady("Mode" + mode); yield return null;
                var draft = ((DisplayChoice)typeof(GameApp).GetField("displayDraft", PrivateInstance).GetValue(app)).Clone();
                BeginDisplayDiagnostic("ui-mode-" + mode, draft, "Actual Mode/ApplyDisplay uGUI events");
                yield return PressTargetReady("ApplyDisplay"); SampleDisplayDiagnostic("after-ui-apply-return"); PersistDisplayDiagnostics();
                yield return DisplayReady();
                Require(prefs.IsPending && prefs.CanConfirm, "UI display mode could not reach confirmation: " + mode);
                var expected = mode == 0 ? DisplaySettings.PlatformFullscreen : mode == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                Require(Screen.fullScreenMode == expected, "Native fullscreen mode differs from selected mode.");
                yield return Capture("v06-display-mode-" + mode);
                yield return PressTargetReady("ConfirmDisplay"); yield return null;
                Require(!prefs.IsPending, "Display UI confirmation did not commit preference.");
                DisplayRecord("mode-" + expected, "passed");
            }
            if (DisplaySettings.PlatformFullscreen == FullScreenMode.ExclusiveFullScreen)
            {
                var original = prefs.ReadActual(); var d = Screen.mainWindowDisplayInfo;
                var sizes = prefs.Resolutions(d, FullScreenMode.ExclusiveFullScreen).Where(s => s.x != d.width || s.y != d.height).ToArray();
                if (sizes.Length == 0) DisplayRecord("exclusive-non-native-escape", "not_supported", "No non-native exclusive mode exposed by Screen.resolutions.");
                else
                {
                    var size = sizes.FirstOrDefault(s => s.x == 1280 && s.y == 720); if (size.x == 0) size = sizes[0];
                    Require(ApplyDisplayDiagnostic("exclusive-non-native", prefs.Choice(d, FullScreenMode.ExclusiveFullScreen, size.x, size.y)), "Non-native exclusive apply rejected.");
                    yield return DisplayReady();
                    Require(prefs.CanConfirm && Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen && Screen.width == size.x && Screen.height == size.y, "Non-native exclusive resolution was mistaken for a missing display or failed readback.");
                    app.ShowDisplaySettings(); yield return Capture("v06-exclusive-non-native-pending");
                    BeginDisplayDiagnostic("exclusive-non-native-revert", original, "InputSystem Escape via actual GameApp.Update");
                    yield return EscapeThroughInputSystem("exclusive-non-native-revert"); yield return DisplayReady();
                    Require(!prefs.IsPending && Screen.width == original.width && Screen.height == original.height && Screen.fullScreenMode == original.mode, "Escape from non-native exclusive did not restore prior mode.");
                    DisplayRecord("exclusive-non-native-escape", "passed", "Actual supported non-native exclusive mode followed by InputSystem Escape rollback.");
                }
            }
            else DisplayRecord("exclusive-non-native-escape", "not_applicable", "macOS uses MaximizedWindow; no ExclusiveFullScreen claim is made.");
            // Arbitrary aspect ratios exercise the actual OS window and letterboxing,
            // never an offscreen render texture. Unsupported work areas are explicit.
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(1600, 1000), new Vector2Int(1920, 800), new Vector2Int(1366, 768), new Vector2Int(2560, 1600), new Vector2Int(3440, 1440) })
            {
                var d = Screen.mainWindowDisplayInfo;
                string label = "window-" + size.x + "x" + size.y;
                var requested = prefs.Choice(d, FullScreenMode.Windowed, size.x, size.y);
                if (size.x > d.workArea.width || size.y > d.workArea.height)
                { DisplayRecord(label, "not_supported", "Requested client dimensions exceed current display work area.", requested, d.workArea); continue; }
                Require(ApplyDisplayDiagnostic(label, requested), "Display API rejected supported test window.");
                yield return DisplayReady();
                Require(prefs.CanConfirm && Screen.width == size.x && Screen.height == size.y && Screen.fullScreenMode == FullScreenMode.Windowed, "Actual window size differs from request.");
                app.ShowDisplaySettings(); yield return Capture("v06-display-" + size.x + "x" + size.y);
                yield return PressTargetReady("ConfirmDisplay");
                yield return VerifyConfirmedWindow(label, requested);
                DisplayRecord(label, "passed", "Requested dimensions and mode persisted and remained exact after confirmation.", requested, d.workArea);
            }
            var confirmed = prefs.ReadActual();
            var display = Screen.mainWindowDisplayInfo;
            Require(ApplyDisplayDiagnostic("timeout-candidate", prefs.Choice(display, FullScreenMode.Windowed, 1280, 720)), "Could not begin timeout test.");
            yield return DisplayReady(); Require(prefs.CanConfirm, "Timeout test was never confirmable.");
            BeginDisplayDiagnostic("timeout-revert", confirmed, "Actual 15-second confirmation timeout; bounded 21-second frame observation");
            double start = Time.realtimeSinceStartupAsDouble;
            try
            {
                while (Time.realtimeSinceStartupAsDouble - start < 14) { Require(prefs.IsPending, "Display confirmation expired before 14 observed seconds."); yield return null; SampleDisplayDiagnostic("timeout-wait-frame"); }
                while ((prefs.IsPending || prefs.IsTransitioning) && Time.realtimeSinceStartupAsDouble - start < 21) { yield return null; SampleDisplayDiagnostic("timeout-revert-frame"); }
            }
            finally { SampleDisplayDiagnostic("timeout-finally"); PersistDisplayDiagnostics(); activeDisplayTransition = null; activeDisplayFrames = null; }
            Require(!prefs.IsPending && !prefs.IsTransitioning && Screen.width == confirmed.width && Screen.height == confirmed.height && Screen.fullScreenMode == confirmed.mode, "15-second timeout failed to restore confirmed native mode.");
            DisplayRecord("15-second-timeout-revert", "passed", "Real elapsed time observed; no shortened timer or mocked clock.");
            Require(ApplyDisplayDiagnostic("escape-candidate", prefs.Choice(Screen.mainWindowDisplayInfo, FullScreenMode.Windowed, 1280, 720)), "Could not begin Escape test.");
            yield return DisplayReady(); BeginDisplayDiagnostic("window-display-revert", confirmed, "InputSystem Escape via actual GameApp.Update");
            yield return EscapeThroughInputSystem("window-display-revert"); yield return DisplayReady();
            Require(!prefs.IsPending && Screen.width == confirmed.width && Screen.height == confirmed.height && Screen.fullScreenMode == confirmed.mode, "Escape failed to restore confirmed native display.");
            DisplayRecord("escape-revert", "passed", "InputSystem keyboard state event handled by GameApp.Update.");
            DisplayRecord("crash-pending-recovery", "not_executed", "Requires separate --verify-display-recovery-write/read processes; this main probe does not simulate a crash by rebuilding a component.");
            DisplayRecord("physical-focus-loss-and-display-removal", "not_executed", "Physical Alt-Tab/display disconnect not performed by this probe.");
            Require(JsonUtility.ToJson(app.Session.State) == before && FileHash(normalSave) == disk, "Display preferences changed game sequence, RNG or save.");
            InvokePrivate("CloseModal"); yield return SetActualResolution(1920, 1080); app.Refresh();
            V06Check("display-state-isolation", "Native Screen readback and exact ordinary save/state before/after", true);
        }

        private IEnumerator ReplayV06DebugTrace()
        {
            phase = "Debug24Replay";
            string[] args = Environment.GetCommandLineArgs();
            string path = Array.IndexOf(args, "--verify-debug-trace") >= 0 ? RequiredArgument(args, "--verify-debug-trace") : Path.Combine(Path.GetDirectoryName(configuredTrace), "debug-24-trace.json");
            Require(File.Exists(path), "Debug integration trace missing: " + path);
            string json = File.ReadAllText(path); debugTraceHash = Hash(json);
            var script = JsonUtility.FromJson<DebugTrace>(json);
            Require(script.debug && script.configVersion == app.Config.configVersion && script.initialWorkspace != null && script.steps.Length > 0, "Debug trace header is invalid.");
            // JsonUtility materializes some explicit JSON nulls as default nested DTOs.
            // Restore only members whose ORIGINAL JSON token was null, not empty or invalid data.
            string rawInitial = JsonMember(json, "initialWorkspace");
            if (JsonMember(rawInitial, "lastSubmission") == "null") script.initialWorkspace.lastSubmission = null;
            if (JsonMember(rawInitial, "lastStageSettlement") == "null") script.initialWorkspace.lastStageSettlement = null;
            if (JsonMember(rawInitial, "shop") == "null") script.initialWorkspace.shop = null;
            if (JsonMember(rawInitial, "hand") == "null") script.initialWorkspace.hand = null;
            var rawSteps = JsonElements(JsonMember(json, "steps"));
            Require(rawSteps.Count == script.steps.Length, "Debug trace JSON element count differs.");
            for (int i = 0; i < script.steps.Length; i++)
            {
                var rawScene = JsonMember(JsonMember(rawSteps[i], "command"), "debugScene");
                if (rawScene == "null") script.steps[i].command.debugScene = null;
                else if (script.steps[i].command.debugScene != null)
                {
                    if (JsonMember(rawScene, "currentResults") == "null") script.steps[i].command.debugScene.currentResults = null;
                    if (JsonMember(rawScene, "mimicBindings") == "null") script.steps[i].command.debugScene.mimicBindings = null;
                }
            }
            InstallDebugWorkspace(script.initialWorkspace, "debug24-save");
            int shops = 0, settlements = 0, risks = 0;
            for (int i = 0; i < script.steps.Length; i++)
            {
                var step = script.steps[i]; var command = step.command.Clone();
                if (command.kind == CommandKind.ConfirmLocks)
                {
                    foreach (var id in command.dieIds) Require(app.Session.TogglePending(id), "Debug trace could not select " + id);
                    app.Refresh(); yield return null;
                }
                var result = app.Send(command); Accept(result);
                if (app.IsBusy) { yield return null; app.SkipVisual(); }
                yield return WaitIdle();
                var state = app.Session.State;
                Require(state.actionSequence == step.actionSequence && state.phase == step.phase && state.gold == step.gold && state.stage.stageIndex == step.stageIndex
                    && state.stage.score == step.stageScore && state.stage.target == step.target && result.receipt.score == step.submissionScore
                    && state.diceRngState == step.diceRngState && state.shopRngState == step.shopRngState && state.effectRngState == step.effectRngState,
                    "Debug trace state/scoring/RNG differs at " + i + " " + command.kind);
                Require(GameSession.StateHash(state) == step.stateHash, "Debug trace canonical state differs at " + i + " " + command.kind);
                var stored = new AtomicSaveStore(app.SaveLocation, app.Config, SaveSlotPolicy.Debug).Load();
                Require(stored != null && JsonUtility.ToJson(stored) == JsonUtility.ToJson(state) && JsonUtility.ToJson(app.ViewState) == JsonUtility.ToJson(state), "Debug replay disk/render state differs.");
                if (command.kind == CommandKind.EndStage) settlements++;
                if (command.kind == CommandKind.Continue && state.phase == "Shop") shops++;
                if (command.kind == CommandKind.ChooseChallenge && command.risk) risks++;
                debug24Steps.Add(new Dictionary<string, object> { ["index"] = i, ["kind"] = command.kind.ToString(), ["actionSequence"] = state.actionSequence, ["phase"] = state.phase,
                    ["stageIndex"] = state.stage.stageIndex, ["gold"] = state.gold, ["score"] = state.stage.score, ["risk"] = state.stage.risk,
                    ["ruleStateSha256"] = GameSession.StateHash(state), ["savedStateMatches"] = true, ["renderedStateMatches"] = true });
                File.AppendAllText(Path.Combine(configuredDirectory, "debug24-replay.jsonl"), Json(debug24Steps.Last()) + "\n", Encoding.UTF8);
                if (command.kind == CommandKind.EndStage && (state.stage.stageIndex == 0 || state.stage.stageIndex == 23)) yield return Capture("debug24-settlement-" + (state.stage.stageIndex + 1));
            }
            Require(app.Session.State.phase == script.expectedFinalPhase && settlements == script.stages && shops == script.shops && risks == script.risks && app.Session.State.isDebug, "Debug transition coverage incomplete.");
            Require(FileHash(normalSave) == normalSaveHash, "Debug24 replay altered ordinary checkpoint.");
            yield return Capture("debug24-final");
            File.WriteAllText(Path.Combine(configuredDirectory, "debug24-final-state.json"), JsonUtility.ToJson(app.Session.State, true), Encoding.UTF8);
            debug24Passed = true;
            V06Check("debug24-real-player-replay", "GameApp.Send/presentation; every canonical trace state, RNG, disk and rendered state compared", new Dictionary<string, object> { ["stages"] = settlements, ["shops"] = shops, ["risks"] = risks, ["steps"] = script.steps.Length, ["traceSha256"] = debugTraceHash });
            app.ReturnNormalWorkspace(); yield return null;
        }

        // Small read-only token slicer. Values are never interpreted as code and no
        // malformed/absent value is silently replaced by a gameplay default.
        private static void JsonWhitespace(string json, ref int at) { while (at < json.Length && char.IsWhiteSpace(json[at])) at++; }
        private static int JsonTokenEnd(string json, int at)
        {
            Require(at < json.Length, "Missing JSON token.");
            char first = json[at++];
            if (first == '"')
            {
                while (at < json.Length) { char c = json[at++]; if (c == '\\') { Require(at < json.Length, "Truncated JSON escape."); at++; } else if (c == '"') return at; }
                throw new FormatException("Unterminated JSON string.");
            }
            if (first == '{' || first == '[')
            {
                char close = first == '{' ? '}' : ']';
                while (at < json.Length)
                {
                    JsonWhitespace(json, ref at); Require(at < json.Length, "Truncated JSON container.");
                    if (json[at] == close) return at + 1;
                    if (json[at] == ',' || json[at] == ':') at++; else at = JsonTokenEnd(json, at);
                }
                throw new FormatException("Unterminated JSON container.");
            }
            while (at < json.Length && !char.IsWhiteSpace(json[at]) && json[at] != ',' && json[at] != '}' && json[at] != ']') at++;
            return at;
        }
        private static string JsonMember(string json, string name)
        {
            Require(json != null, "Missing JSON object for " + name);
            int at = 0; JsonWhitespace(json, ref at); Require(at < json.Length && json[at++] == '{', "Expected JSON object for " + name);
            while (at < json.Length)
            {
                JsonWhitespace(json, ref at); if (json[at] == '}') break;
                Require(json[at] == '"', "Expected JSON member name.");
                int end = JsonTokenEnd(json, at); string key = json.Substring(at + 1, end - at - 2); at = end;
                JsonWhitespace(json, ref at); Require(json[at++] == ':', "Expected JSON colon."); JsonWhitespace(json, ref at);
                end = JsonTokenEnd(json, at); string value = json.Substring(at, end - at); at = end;
                if (key == name) return value;
                JsonWhitespace(json, ref at); if (json[at] == ',') at++; else if (json[at] != '}') throw new FormatException("Expected JSON member delimiter.");
            }
            throw new FormatException("Required JSON member is absent: " + name);
        }
        private static List<string> JsonElements(string json)
        {
            Require(json != null, "Missing JSON array."); int at = 0; JsonWhitespace(json, ref at);
            Require(at < json.Length && json[at++] == '[', "Expected JSON array."); var result = new List<string>();
            while (at < json.Length)
            {
                JsonWhitespace(json, ref at); if (json[at] == ']') return result;
                int end = JsonTokenEnd(json, at); result.Add(json.Substring(at, end - at)); at = end;
                JsonWhitespace(json, ref at); if (json[at] == ',') at++; else Require(json[at] == ']', "Expected JSON array delimiter.");
            }
            throw new FormatException("Unterminated JSON array.");
        }
        private IEnumerator VerifyDisplayRecoveryProcess()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool writer = Array.IndexOf(args, "--verify-display-recovery-write") >= 0;
            Require(!(writer && Array.IndexOf(args, "--verify-display-recovery-read") >= 0), "Choose one recovery process role.");
            string directory = Path.GetFullPath(RequiredArgument(args, writer ? "--verify-display-recovery-write" : "--verify-display-recovery-read"));
            // Dedicated path is named by the runner; it never aliases the game's real preferences.
            Require(!string.Equals(directory.TrimEnd(Path.DirectorySeparatorChar), Application.persistentDataPath.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase), "Recovery evidence cannot use the player's persistent-data directory.");
            Directory.CreateDirectory(directory);
            string settings = Path.Combine(directory, "display-settings.json"), ready = Path.Combine(directory, "ready-to-terminate.json");
            var prefs = app.DisplayPreferences;
            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            phase = writer ? "DisplayRecoveryWrite" : "DisplayRecoveryRead";
            environment = EnvironmentReport();
            if (writer)
            {
                Require(!File.Exists(settings) && !File.Exists(ready), "Writer requires a new, empty recovery evidence directory.");
                yield return SetActualResolution(1280, 720); app.Refresh();
                prefs.Initialize(settings, false);
                var confirmed = prefs.ReadActual();
                var candidate = prefs.Choice(Screen.mainWindowDisplayInfo, FullScreenMode.FullScreenWindow, Screen.mainWindowDisplayInfo.width, Screen.mainWindowDisplayInfo.height);
                Require(ApplyDisplayDiagnostic("recovery-writer-candidate", candidate), "Recovery writer could not apply candidate."); yield return DisplayReady();
                Require(prefs.CanConfirm && JsonMember(File.ReadAllText(settings), "pending") == "true", "Pending preference was not durable before termination.");
                var receipt = new RecoveryReceipt { status = "awaiting_external_process_termination", writerProcessId = pid, confirmed = confirmed,
                    candidate = candidate, actual = prefs.ReadActual(), settingsPath = settings, pendingSha256 = FileHash(settings),
                    buildIdentity = Resources.Load<TextAsset>("BuildIdentity")?.text, evidenceDirectory = configuredDirectory };
                File.WriteAllText(ready, JsonUtility.ToJson(receipt, true), new UTF8Encoding(false));
                // Parent must kill this process promptly while pending is still true.
                Debug.Log("P06_DISPLAY_RECOVERY_READY " + ready);
                Console.Error.WriteLine("P06_DISPLAY_RECOVERY_READY " + ready);
                WriteReport("awaiting_external_process_termination", null, -1);
                double deadline = Time.realtimeSinceStartupAsDouble + 14;
                while (Time.realtimeSinceStartupAsDouble < deadline && prefs.IsPending) yield return null;
                throw new InvalidOperationException("Recovery writer was not externally terminated before the real confirmation timeout. Start again in a new directory.");
            }
            else
            {
                Require(File.Exists(settings) && File.Exists(ready), "Recovery reader requires a prior writer receipt and settings.");
                var receipt = JsonUtility.FromJson<RecoveryReceipt>(File.ReadAllText(ready));
                Require(receipt.writerProcessId != pid && receipt.status == "awaiting_external_process_termination" && receipt.pendingSha256 == FileHash(settings)
                    && JsonMember(File.ReadAllText(settings), "pending") == "true", "Recovery input is not unchanged pending data from another process.");
                BeginDisplayDiagnostic("recovery-reader-initialize", receipt.confirmed, "Actual new-process DisplayPreferences.Initialize");
                prefs.Initialize(settings, true); yield return DisplayReady();
                Require(!prefs.IsPending && !prefs.IsTransitioning && Screen.width == receipt.confirmed.width && Screen.height == receipt.confirmed.height && Screen.fullScreenMode == receipt.confirmed.mode,
                    "Fresh process did not restore confirmed native mode.");
                Require(JsonMember(File.ReadAllText(settings), "pending") == "false", "Recovered settings were not durably cleared.");
                receipt.status = "passed"; receipt.readerProcessId = pid; receipt.actual = prefs.ReadActual(); receipt.evidenceDirectory = configuredDirectory;
                File.WriteAllText(Path.Combine(directory, "recovery-read-receipt.json"), JsonUtility.ToJson(receipt, true), new UTF8Encoding(false));
                DisplayRecord("fresh-process-pending-recovery", "passed", "Writer was externally terminated; reader PID differs and hashes the exact durable pending settings.");
                yield return Capture("v06-display-fresh-process-recovery");
                CheckUnityErrors(); WriteReport("recovery_passed", null, 0); finished = true;
                Debug.Log("P06_DISPLAY_RECOVERY_PASSED " + Path.Combine(directory, "recovery-read-receipt.json"));
                Application.Quit(0);
            }
        }
    }
}
