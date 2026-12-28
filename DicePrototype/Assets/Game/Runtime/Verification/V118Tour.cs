using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DiceCraft.Verification
{
    /// <summary>
    /// Opt-in visual tour of V1.1.8 (docs/specs/v118/DEV_PLAN.md section 8). Inactive unless the player is started with
    /// <c>--v118-tour &lt;directory&gt; --v118-script &lt;file&gt;</c>. It plays a small script of real presses, clicks and drags
    /// (through the event system, at screen positions) against an isolated save folder and writes screenshots. The player's own
    /// preferences are put back at the end. Never a rule, never an acceptance probe.
    /// </summary>
    public sealed class V118Tour : MonoBehaviour
    {
        private static readonly string[] IntKeys =
        {
            "art07.guideSeen", "art07.hint.zero_rolls", "art07.hint.c53_preview", "art07.hint.qualified_continue", "fast", "reduced", "shopTab", "art07.instant",
            "art07.colorAssist", GameApp.ConfirmLocksKey118, "art118.tips"
        };
        private static readonly string[] TextKeys = { ThemeRegistry.PreferenceKey };
        private readonly Dictionary<string, int?> ints = new Dictionary<string, int?>();
        private readonly Dictionary<string, string> texts = new Dictionary<string, string>();
        private string directory, script; private int shots; private GameApp app;
        private readonly List<string> log = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "--v118-tour"), file = Array.IndexOf(args, "--v118-script");
            if (at < 0 || at + 1 >= args.Length || file < 0 || file + 1 >= args.Length) return;
            string dir = Path.GetFullPath(args[at + 1]); Directory.CreateDirectory(dir);
            GameApp.SaveDirectoryOverride = Path.Combine(dir, "saves"); GameApp.SuppressStartupDisplay = true;
            var tour = new GameObject("V118Tour").AddComponent<V118Tour>(); DontDestroyOnLoad(tour.gameObject);
            tour.directory = dir; tour.script = Path.GetFullPath(args[file + 1]);
            foreach (string key in IntKeys) tour.ints[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null;
            foreach (string key in TextKeys) tour.texts[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            Application.logMessageReceived += (text, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) tour.log.Add(type + ": " + text + "\n" + stack); };
        }
        private void OnApplicationQuit()
        {
            foreach (var pair in ints) if (pair.Value.HasValue) PlayerPrefs.SetInt(pair.Key, pair.Value.Value); else PlayerPrefs.DeleteKey(pair.Key);
            foreach (var pair in texts) if (pair.Value != null) PlayerPrefs.SetString(pair.Key, pair.Value); else PlayerPrefs.DeleteKey(pair.Key);
            PlayerPrefs.Save();
        }

        private IEnumerator Start()
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while ((app = FindAnyObjectByType<GameApp>()) == null || !app.StartupReady07) { if (Time.realtimeSinceStartup > deadline) { Finish(3); yield break; } yield return null; }
            yield return new WaitForSecondsRealtime(.6f);
            string[] lines = File.ReadAllLines(script);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim(); if (line.Length == 0 || line[0] == '#') continue;
                IEnumerator step = null; bool ok = true;
                try { step = Step(line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); } catch (Exception ex) { ok = false; log.Add("line " + (i + 1) + " \"" + line + "\": " + ex); }
                while (ok && step != null)
                {
                    bool more; try { more = step.MoveNext(); } catch (Exception ex) { log.Add("line " + (i + 1) + " \"" + line + "\": " + ex); break; }
                    if (!more) break; yield return step.Current;
                }
            }
            Finish(log.Count == 0 ? 0 : 3);
        }
        private void Finish(int code) { File.WriteAllLines(Path.Combine(directory, "tour.log"), log.DefaultIfEmpty("ok").ToArray()); Application.Quit(code); }

        private IEnumerator Step(string[] a)
        {
            switch (a[0])
            {
                case "theme": app.ApplyTheme11(a[1]); app.Refresh(); yield return Wait(.5f); break;
                case "new": app.StartNew(a[1]); yield return Settle(); break;
                case "wait": yield return Wait(Number(a[1])); break;
                case "settle": yield return Settle(); break;
                case "shot": yield return Shot(a[1]); break;
                case "burst": for (int i = 0; i < int.Parse(a[2]); i++) { yield return Shot(a[1] + "-" + (char)('a' + i)); yield return Wait(Number(a[3])); } break;
                case "press": Press(a[1]); yield return null; break;
                case "tap": yield return Tap(Point(a[1])); break;
                case "hover": Hover(Point(a[1])); yield return Wait(.6f); break;
                case "drag": yield return Drag(Point(a[1]), Point(a[2]), Number(a[3]), a.Length > 4 ? a[4] : null, a.Length > 5 ? int.Parse(a[5]) : 0, a.Length > 6 && a[6] == "cancel"); break;
                case "send": Say(app.Send(new SessionCommand { kind = (CommandKind)Enum.Parse(typeof(CommandKind), a[1]) }), a[1]); yield return null; break;
                case "call": Call(a[1], a.Skip(2).ToArray()); yield return null; break;
                case "set": Set(a[1], a[2]); break;
                case "pref": if (a.Length > 2) PlayerPrefs.SetInt(a[1], int.Parse(a[2])); else log.Add("PREF " + a[1] + " " + PlayerPrefs.GetInt(a[1], -1)); break;
                case "get": var member = typeof(GameApp).GetProperty(a[1], Any); log.Add("GET " + a[1] + " " + (member != null ? member.GetValue(member.GetMethod.IsStatic ? null : app) : Get(a[1]))); break;
                case "fixture": Art07Fixtures.Apply(app, (Art07FixtureKind)Enum.Parse(typeof(Art07FixtureKind), a[1])); yield return Settle(); break;
                case "hold": Hold(a[1].Split(','), a.Skip(2).ToArray()); yield return Settle(); break;
                case "play": yield return PlayUntil(a[1], a.Length > 2 ? int.Parse(a[2]) : 40); break;
                case "time": yield return TimeActions(a.Length > 1 ? int.Parse(a[1]) : 1); break;
                case "dice": yield return BakeDice119(a[1], Number(a[2]), Number(a[3])); break;
                case "names": log.Add("NAMES " + string.Join(" ", FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Select(b => b.name + (b.interactable ? "" : "(off)")).OrderBy(n => n, StringComparer.Ordinal))); break;
                default: throw new ArgumentException("unknown step " + a[0]);
            }
        }
        /// <summary>A debug hand with these cards: "C41,C05+mult2,C30*" (an enchantment after +, a diamond with *), then
        /// key=value pairs: stage (0 = the first), target, gold, boss (a modifier id), set (a starting set's number), items, dice (a
        /// number of standard dice), level (of every hand and colour).</summary>
        private void Hold(string[] cards, string[] options)
        {
            if (!app.UnlockDebug("XD is god") || !app.EnterDebugWorkspace()) throw new InvalidOperationException("no debug workspace");
            var before = app.Session.State; var scene = Art07Fixtures.Create(app.Config, Art07FixtureKind.GoldenSample, before.nextItemSerial, before.nextDieSerial);
            scene.sourceRunId = before.sourceRunId; scene.controllers.Clear(); scene.inventory.Clear(); int serial = before.nextItemSerial;
            foreach (string card in cards.Where(c => c != "-"))
            {
                bool diamond = card.EndsWith("*"); var parts = card.TrimEnd('*').Split('+');
                scene.controllers.Add(new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), definitionId = parts[0], acquiredSerial = serial++, star = diamond ? 2 : 1, enchantmentId = parts.Length > 1 ? parts[1] : "none", state = new ControllerDynamicState { activeColor = parts[0] == "C45" ? "blue" : null } });
            }
            foreach (string option in options)
            {
                string key = option.Split('=')[0], value = option.Substring(key.Length + 1);
                switch (key)
                {
                    case "stage": scene.stageIndex = int.Parse(value); break;
                    case "target": scene.target = value; break;
                    case "gold": scene.gold = long.Parse(value); break;
                    case "boss": scene.modifierId = value; break;
                    case "set": scene.startingSetId = app.Config.startingSets[int.Parse(value)].id; break;
                    case "items": foreach (string id in value.Split(',')) scene.inventory.Add(new OwnedItem { instanceId = "ITEM_" + (serial++).ToString("D5"), contentId = id }); break;
                    case "dice": // that many standard dice of one's own, and a bar as long
                        int dice = int.Parse(value); scene.dice.Clear(); scene.capacityOverride = Math.Min(8, dice);
                        for (int i = 0; i < dice; i++) scene.dice.Add(DiceFactory.CreateStandard(app.Config, before.nextDieSerial + i));
                        scene.orderedLockedIds.Clear(); scene.currentResults = null; break;
                    case "level": foreach (var hand in scene.handLevels.Concat(scene.colorLevels)) hand.level = int.Parse(value); break;
                    default: throw new ArgumentException("unknown option " + option);
                }
            }
            Say(app.Send(new SessionCommand { kind = CommandKind.ApplyDebugScene, debugScene = scene }), "ApplyDebugScene");
            var close = app.canvas.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.gameObject.activeInHierarchy && b.name == "RunDebugScene"); if (close != null) close.onClick.Invoke();
        }
        /// <summary>V1.1.9: what one action of the loaded run costs, part by part, in milliseconds (the save lies in the tour's
        /// own folder). Then one real action through the interface, frame by frame.</summary>
        private IEnumerator TimeActions(int actions)
        {
            var clock = new System.Diagnostics.Stopwatch(); var session = app.Session; var state = session.StateView;
            void Part(string name, Action run, int times = 3)
            {
                run(); GC.Collect(); long before = GC.GetTotalMemory(false); clock.Restart(); for (int i = 0; i < times; i++) run(); clock.Stop();
                log.Add("TIME " + name + " " + (clock.Elapsed.TotalMilliseconds / times).ToString("0.0", CultureInfo.InvariantCulture));
            }
            log.Add("TIME receipts " + state.processedReceipts.Count + " phase " + state.phase + " stage " + state.stage.stageIndex);
            Part("State", () => { var copy = session.State; }); Part("StateView", () => { var copy = session.StateView; });
            Part("ValidateState", () => session.ValidateState(state));
            string json = null; Part("ToJson", () => json = JsonUtility.ToJson(state)); log.Add("TIME json-bytes " + json.Length);
            Part("FromJson", () => JsonUtility.FromJson<RunState>(json));
            var store = new AtomicSaveStore(Path.Combine(directory, "bench", "run.json"), app.Config); clock.Restart(); store.Save(state); log.Add("TIME first-Save " + clock.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture)); Part("Store.Save", () => store.Save(state));
            log.Add("TIME file-bytes " + new FileInfo(store.SavePath).Length); clock.Restart(); var loaded = store.Load(); log.Add("TIME Load " + clock.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " same " + (JsonUtility.ToJson(loaded) == json));
            Part("StateHash", () => GameSession.StateHash(state));
            Part("Refresh", () => app.Refresh());
            if (state.phase == "Selecting") Part("PreviewScoreRange", () => session.PreviewScoreRange());
            for (int action = 0; action < actions; action++)
            {
                state = session.StateView; if (state.phase.StartsWith("Run", StringComparison.Ordinal) || state.phase == GameSession.EndlessEndedPhase) yield break;
                var kind = session.CanEndStage ? CommandKind.EndStage : state.phase == "Selecting" ? (state.hand.orderedLockedIds.Count > 0 || !session.SelectPending(new[] { state.dice[0].dieId }) ? CommandKind.Submit : CommandKind.ConfirmLocks)
                    : state.phase == "HandReady" ? CommandKind.Roll : state.phase == "Shop" ? CommandKind.LeaveShop : state.phase == "StagePreview" ? CommandKind.StartStage : CommandKind.Continue;
                clock.Restart(); Say(app.Send(new SessionCommand { kind = kind }), kind.ToString()); clock.Stop();
                var frames = new List<float>(); float last = Time.realtimeSinceStartup, until = last + 4;
                while (Time.realtimeSinceStartup < until) { yield return null; float now = Time.realtimeSinceStartup; frames.Add((now - last) * 1000); last = now; }
                log.Add("TIME Send-" + kind + " " + clock.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " frames " + frames.Count + " worst " + string.Join(" ", frames.OrderByDescending(f => f).Take(6).Select(f => f.ToString("0", CultureInfo.InvariantCulture))));
                while (app.IsBusy) { app.SkipVisual(); yield return null; }
            }
        }
        private void Say(CommandResult result, string what) { if (!result.accepted) log.Add("REJECTED " + what + ": " + result.error); }
        private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
        private static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }
        private IEnumerator Settle()
        {
            float deadline = Time.realtimeSinceStartup + 14; yield return null; yield return null;
            while ((app.IsBusy || app.table.IsRolling) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.7f);
        }
        private IEnumerator Shot(string label)
        {
            yield return new WaitForEndOfFrame(); var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(directory, (shots++).ToString("00", CultureInfo.InvariantCulture) + "-" + label + ".png"), shot.EncodeToPNG()); } finally { Destroy(shot); }
        }

        /// <summary>V1.1.9: the example dice of the present style (docs/specs/v119/DEV_PLAN.md, E1), one picture each: a die of one
        /// colour with this value towards the viewer, drawn by the game's own dice camera. Premultiplied alpha, uncropped;
        /// tools/v119_dice_sprites.py cuts them.</summary>
        private IEnumerator BakeDice119(string prefix, float pitch, float yaw)
        {
            var layer = app.UiDiceLayer073;
            foreach (string color in new[] { "red", "blue" })
                for (int value = 1; value <= 8; value++)
                {
                    int[] pips = value > 6 ? new[] { value, 1, 2, 3, 4, 5, 6, 15 - value } : new[] { value, 0, 0, 0, 0, 7 - value };
                    if (value <= 6) { var rest = Enumerable.Range(1, 6).Where(n => n != value && n != 7 - value).ToArray(); pips[1] = rest[0]; pips[4] = 7 - rest[0]; pips[2] = rest.First(n => n != rest[0] && n != 7 - rest[0]); pips[3] = 7 - pips[2]; }
                    var die = new DieInstance { dieId = "$bake" + color + value, faces = pips.Select((n, i) => new FaceState { faceId = (value > 6 ? "E0" : "F0") + (i + 1), permanentPip = n, baseColor = color }).ToArray() };
                    layer.Dice.ShowStaticPreview07("bake", die, new Vector2(960, 540), layer.Dice.FaceToCamera073(die, 0, pitch, yaw), value > 6 ? 2.7f : 3.2f);
                    // One number a die: at the size of an example the pips of the other sides only confuse.
                    foreach (var side in layer.Dice.GetFaceOrientation("$static-preview:bake").GetComponentsInChildren<MeshRenderer>(true)) if (side.name.StartsWith("Face_") && !side.name.EndsWith("01")) side.enabled = false;
                    yield return null; yield return null; yield return new WaitForEndOfFrame();
                    var from = layer.Texture; var held = RenderTexture.active; RenderTexture.active = from;
                    var picture = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false); picture.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0); picture.Apply(); RenderTexture.active = held;
                    File.WriteAllBytes(Path.Combine(directory, prefix + "-" + color + value + ".png"), picture.EncodeToPNG()); Destroy(picture);
                }
            layer.Dice.HideStaticPreview073("bake");
        }

        /// <summary>Plays the run on with plain choices until a phase comes: everything rolled is submitted, shops are left.</summary>
        private IEnumerator PlayUntil(string phase, int limit)
        {
            for (int i = 0; i < limit && app.ViewState?.phase != phase; i++)
            {
                var s = app.Session.State;
                switch (s.phase)
                {
                    case "StagePreview": Say(app.Send(new SessionCommand { kind = CommandKind.StartStage }), "StartStage"); break;
                    case "HandReady": Say(app.Send(new SessionCommand { kind = CommandKind.Roll }), "Roll"); break;
                    case "Selecting":
                        if (app.Session.CanEndStage) { Say(app.Send(new SessionCommand { kind = CommandKind.EndStage }), "EndStage"); break; }
                        // The most common number stays, the rest is thrown again.
                        var best = s.hand.currentResults.GroupBy(r => r.currentPip).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Where(r => !r.isLocked).Select(r => r.dieId);
                        int room = s.stage.capacity - s.hand.orderedLockedIds.Count;
                        var chosen = (s.hand.rollsRemaining > 0 ? best : s.hand.currentResults.Where(r => !r.isLocked).OrderByDescending(r => r.currentPip).Select(r => r.dieId)).Take(room).ToArray();
                        if (chosen.Length > 0 && app.Session.SelectPending(chosen)) Say(app.Send(new SessionCommand { kind = CommandKind.ConfirmLocks }), "ConfirmLocks");
                        while (app.IsBusy) { app.SkipVisual(); yield return null; }
                        bool roll = app.Session.State.hand.rollsRemaining > 0 && app.Session.State.hand.orderedLockedIds.Count < app.Session.State.dice.Count;
                        Say(app.Send(new SessionCommand { kind = roll ? CommandKind.Roll : CommandKind.Submit }), roll ? "Roll" : "Submit"); break;
                    case "StageSettlement": Say(app.Send(new SessionCommand { kind = CommandKind.Continue }), "Continue"); break;
                    case "Shop": Say(app.Send(new SessionCommand { kind = CommandKind.LeaveShop }), "LeaveShop"); break;
                    default: yield break;
                }
                yield return null; int guard = 0; while (app.IsBusy && guard++ < 50) { app.SkipVisual(); yield return null; }
            }
            yield return Settle();
        }

        // ---------------------------------------------------------------- names, places and the pointer
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private object Get(string field) => typeof(GameApp).GetField(field, Any).GetValue(app);
        private void Set(string field, string value) { var f = typeof(GameApp).GetField(field, Any); f.SetValue(app, Convert.ChangeType(value, f.FieldType, CultureInfo.InvariantCulture)); }
        private void Call(string method, string[] values)
        {
            var m = typeof(GameApp).GetMethods(Any).First(x => x.Name == method && x.GetParameters().Length == values.Length);
            m.Invoke(app, m.GetParameters().Select((p, i) => Convert.ChangeType(values[i], p.ParameterType, CultureInfo.InvariantCulture)).ToArray());
        }
        private RectTransform Named(string name) => app.canvas.GetComponentsInChildren<RectTransform>(false).LastOrDefault(r => r.name == name) ?? throw new InvalidOperationException("Nothing on screen is named " + name);
        /// <summary>A screen point: "slot:2" (tray place), "die:3" (the third die of the pool row), "at:960,540" (design units) or an element's name.</summary>
        private Vector2 Point(string place)
        {
            var main = (RectTransform)Get("main"); Vector2 Screen(Vector2 design) => RectTransformUtility.WorldToScreenPoint(null, main.TransformPoint(new Vector3(design.x, -design.y)));
            if (place.StartsWith("slot:")) return Screen(((Dictionary<int, Rect>)Get("traySlots118"))[int.Parse(place.Substring(5))].center);
            if (place.StartsWith("die:")) return Middle(Named("Die_" + ((List<string>)Get("visibleDice"))[int.Parse(place.Substring(4)) - 1]));
            if (place.StartsWith("at:")) { var p = place.Substring(3).Split(','); return Screen(new Vector2(Number(p[0]), Number(p[1]))); }
            if (place.EndsWith("*")) { string head = place.TrimEnd('*'); return Middle(app.canvas.GetComponentsInChildren<RectTransform>(false).First(r => r.name.StartsWith(head, StringComparison.Ordinal))); }
            return Middle(Named(place));
        }
        private static Vector2 Middle(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        private void Press(string name)
        {
            var button = FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).FirstOrDefault(b => name.EndsWith("*") ? b.name.StartsWith(name.TrimEnd('*'), StringComparison.Ordinal) : b.name == name);
            if (button == null || !button.interactable) { log.Add("no button " + name + (button == null ? "" : " (off)")); return; }
            button.onClick.Invoke();
        }
        private static GameObject Hit(PointerEventData data) { var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits); return hits.Count > 0 ? hits[0].gameObject : null; }
        private void Hover(Vector2 at) { var data = new PointerEventData(EventSystem.current) { position = at }; var hit = Hit(data); if (hit != null) ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerEnterHandler); }
        private IEnumerator Tap(Vector2 at)
        {
            var data = new PointerEventData(EventSystem.current) { position = at, pressPosition = at, button = PointerEventData.InputButton.Left, eligibleForClick = true };
            var hit = Hit(data); if (hit == null) { log.Add("nothing to tap at " + at); yield break; }
            var target = ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerDownHandler) ?? hit; yield return null;
            ExecuteEvents.ExecuteHierarchy(target, data, ExecuteEvents.pointerUpHandler); ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerClickHandler);
        }
        private IEnumerator Drag(Vector2 from, Vector2 to, float seconds, string label, int frames, bool cancel)
        {
            var data = new PointerEventData(EventSystem.current) { position = from, pressPosition = from, button = PointerEventData.InputButton.Left, eligibleForClick = true, useDragThreshold = true };
            var hit = Hit(data); var target = hit == null ? null : ExecuteEvents.GetEventHandler<IDragHandler>(hit); if (target == null) { log.Add("nothing to drag at " + from + " (" + (hit != null ? hit.name : "none") + ")"); yield break; }
            ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerDownHandler);
            data.position = Vector2.MoveTowards(from, to, 12); data.dragging = true; ExecuteEvents.Execute(target, data, ExecuteEvents.beginDragHandler);
            float start = Time.realtimeSinceStartup, next = 0; int taken = 0;
            while (true)
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / Mathf.Max(.01f, seconds)); float eased = t * t * (3 - 2 * t); var before = data.position;
                data.position = Vector2.Lerp(from, to, eased); data.delta = data.position - before; ExecuteEvents.Execute(target, data, ExecuteEvents.dragHandler);
                if (label != null && taken < frames && t >= next) { taken++; next = taken / (float)Mathf.Max(1, frames - 1) * .92f; yield return Shot(label + "-" + (char)('a' + taken - 1)); }
                if (t >= 1) break; yield return null;
            }
            for (int i = 0; i < 8; i++) yield return null;
            if (label != null) yield return Shot(label + "-over");
            if (cancel) { app.SendMessage("OnApplicationFocus", false); yield break; }
            ExecuteEvents.Execute(target, data, ExecuteEvents.endDragHandler); yield return null;
        }
    }
}
