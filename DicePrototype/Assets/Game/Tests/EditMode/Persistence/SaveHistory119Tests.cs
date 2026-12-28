using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.9: a save writes, hashes and checks only what is new. A long endless run took 2.2 seconds for one
    /// submission; these tests hold the short way to the same bytes, the same state and the same refusals as the long one.</summary>
    public sealed class SaveHistory119Tests
    {
        [Serializable] private sealed class Envelope { public int schema; public string config, sha256, payload; }
        private sealed class DeepStore : ISaveStore { public RunState last; public void Save(RunState state) => last = state; public RunState Load() => last; }
        private GameConfig config; private string folder, path;

        [SetUp] public void Setup()
        {
            config = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); config.Validate();
            folder = Path.Combine(Application.temporaryCachePath, "DiceCraftHistory119_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder); path = Path.Combine(folder, "active-run.json");
        }
        [TearDown] public void Evidence() => TestContext.WriteLine("Isolated persistence evidence retained: " + folder);

        private static string FrameworkHash(byte[] data) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }
        private int serial;
        private CommandReceipt Act(GameSession session, CommandKind kind, Action<SessionCommand> with = null)
        {
            var command = new SessionCommand { kind = kind, commandId = "H119-" + serial++, expectedActionSequence = session.ActionSequence, seed = 71 }; with?.Invoke(command);
            var result = session.Execute(command); Assert.That(result.accepted, Is.True, kind + ": " + result.error); return result.receipt;
        }
        /// <summary>One whole submission with a purchase-free history around it: new run, stage, roll, lock, submit.</summary>
        private GameSession Played(ISaveStore store, int hands = 1)
        {
            var session = new GameSession(config, store); Act(session, CommandKind.NewRun); Act(session, CommandKind.StartStage);
            for (int i = 0; i < hands; i++)
            {
                Act(session, CommandKind.Roll); Assert.That(session.TogglePending(session.State.hand.currentResults[0].dieId), Is.True);
                Act(session, CommandKind.ConfirmLocks, c => c.dieIds = session.PendingIds); Act(session, CommandKind.Submit);
            }
            return session;
        }

        [Test] public void TheContinuingHashIsTheFrameworksAtEveryLengthAndSplit()
        {
            var bytes = new byte[400]; new System.Random(5).NextBytes(bytes);
            for (int length = 0; length <= 200; length++)
            {
                var part = bytes.Take(length).ToArray(); var hash = new Sha256Stream(); hash.Add(part, part.Length);
                Assert.That(hash.Hex(), Is.EqualTo(FrameworkHash(part)), "length " + length);
                var rest = bytes.Skip(length).ToArray(); var copy = hash.Copy(); copy.Add(rest, rest.Length);
                Assert.That(copy.Hex(), Is.EqualTo(FrameworkHash(bytes)), "continued from " + length); Assert.That(hash.Hex(), Is.EqualTo(FrameworkHash(part)), "The original goes on from where it was.");
            }
        }

        [Test] public void ASaveThatGrewCommandByCommandIsTheFileAFreshStoreWrites()
        {
            var store = new AtomicSaveStore(path, config); var session = Played(store, 2); string fresh = Path.Combine(folder, "fresh.json");
            new AtomicSaveStore(fresh, config).Save(session.State);
            CollectionAssert.AreEqual(File.ReadAllBytes(fresh), File.ReadAllBytes(path));
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path)); Assert.That(envelope.sha256, Is.EqualTo(FrameworkHash(Encoding.UTF8.GetBytes(envelope.payload))));
            Assert.That(envelope.schema, Is.EqualTo(config.saveSchemaVersion)); Assert.That(envelope.config, Is.EqualTo(config.configVersion));
        }

        [Test] public void EveryCommandLoadsBackAsTheStateItWasAndTheFileIsSmallerThanTheWholeText()
        {
            var store = new AtomicSaveStore(path, config); var session = Played(store, 2); string state = JsonUtility.ToJson(session.State);
            var loaded = new AtomicSaveStore(path, config).Load(); Assert.That(loaded, Is.Not.Null); Assert.That(JsonUtility.ToJson(loaded), Is.EqualTo(state));
            // JsonUtility writes an absent submission as an empty object, so the state's text is the one of a file that spelled it out.
            var long_ = JsonUtility.FromJson<RunState>(state); Assert.That(JsonUtility.ToJson(long_), Is.EqualTo(state));
            for (int i = 0; i < loaded.processedReceipts.Count; i++) Assert.That(JsonUtility.ToJson(loaded.processedReceipts[i]), Is.EqualTo(JsonUtility.ToJson(long_.processedReceipts[i])), "receipt " + i);
            Assert.That(JsonUtility.FromJson<Envelope>(File.ReadAllText(path)).payload.Length, Is.LessThan(state.Length));
        }

        [Test] public void AnOlderFileOfThisVersionWithTheReceiptsInTheirOldPlaceStillLoads()
        {
            var state = Played(new DeepStore()).State; string payload = JsonUtility.ToJson(state);
            File.WriteAllText(path, JsonUtility.ToJson(new Envelope { schema = config.saveSchemaVersion, config = config.configVersion, sha256 = FrameworkHash(Encoding.UTF8.GetBytes(payload)), payload = payload }));
            var store = new AtomicSaveStore(path, config); var loaded = store.Load(); Assert.That(loaded, Is.Not.Null, store.LastLoadNotice); Assert.That(JsonUtility.ToJson(loaded), Is.EqualTo(payload));
            byte[] before = File.ReadAllBytes(path); var session = new GameSession(config, store, loaded); Act(session, CommandKind.Roll);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path + ".backup"), "The file that was read is the backup of the first save after it.");
            Assert.That(JsonUtility.ToJson(new AtomicSaveStore(path, config).Load()), Is.EqualTo(JsonUtility.ToJson(session.State)));
        }

        [Test] public void AFileChangedAfterItWasReadIsCheckedAgainAndNeverBecomesTheBackup()
        {
            Played(new AtomicSaveStore(path, config)); var store = new AtomicSaveStore(path, config); var session = new GameSession(config, store, store.Load()); File.Delete(path + ".backup");
            byte[] damaged = File.ReadAllBytes(path); damaged[damaged.Length / 2] ^= 1; File.WriteAllBytes(path, damaged);
            Act(session, CommandKind.Roll);
            Assert.That(File.Exists(path + ".backup"), Is.False); var kept = Directory.GetFiles(folder, "*.rejected-*"); Assert.That(kept, Has.Length.EqualTo(1)); CollectionAssert.AreEqual(damaged, File.ReadAllBytes(kept[0]));
        }

        [Test] public void ACommittedReceiptIsSharedByAViewAndCopiedByAState()
        {
            var session = Played(new DeepStore()); var view = session.StateView; var again = session.StateView; var copy = session.State;
            Assert.That(view, Is.Not.SameAs(again)); Assert.That(view.processedReceipts, Is.Not.SameAs(again.processedReceipts)); Assert.That(view.dice[0], Is.Not.SameAs(again.dice[0])); Assert.That(view.hand, Is.Not.SameAs(again.hand));
            for (int i = 0; i < view.processedReceipts.Count; i++)
            {
                Assert.That(view.processedReceipts[i].IsCommitted, Is.True); Assert.That(view.processedReceipts[i], Is.SameAs(again.processedReceipts[i]));
                Assert.That(copy.processedReceipts[i].IsCommitted, Is.False, "A copy may be changed by its owner, so it is checked again."); Assert.That(copy.processedReceipts[i], Is.Not.SameAs(view.processedReceipts[i]));
            }
            Assert.That(JsonUtility.ToJson(view), Is.EqualTo(JsonUtility.ToJson(copy)));
        }

        [Test] public void AChangedReceiptOfACopyIsStillRefusedByTheSessionAndTheStore()
        {
            var session = Played(new DeepStore()); var store = new AtomicSaveStore(path, config);
            foreach (Action<CommandReceipt> change in new Action<CommandReceipt>[] { r => r.submission.breakdown.groupMult100++, r => r.score = "999999", r => r.submission.snapshot.wallet++ })
            {
                var state = session.State; change(state.processedReceipts.Last(r => r.command.kind == CommandKind.Submit));
                Assert.Catch(() => session.ValidateState(state)); Assert.Catch(() => store.Save(state)); Assert.Catch(() => new GameSession(config, new DeepStore(), state)); Assert.That(File.Exists(path), Is.False);
            }
        }

        [Test] public void AReceiptCheckedInOneRunOrConfigurationIsCheckedAgainInAnother()
        {
            var session = Played(new DeepStore()); var view = session.StateView; var receipt = view.processedReceipts.Last(r => r.command.kind == CommandKind.Submit);
            Assert.That(receipt.checkedIn.Covers(config, view), Is.True);
            var other = JsonUtility.FromJson<GameConfig>(JsonUtility.ToJson(config)); Assert.That(receipt.checkedIn.Covers(other, view), Is.False);
            string run = view.runId; view.runId = "RUN_other"; Assert.That(receipt.checkedIn.Covers(config, view), Is.False); view.runId = run;
            view.trait = new TraitState { definitionId = "C103" }; Assert.That(receipt.checkedIn.Covers(config, view), Is.False);
        }

        [Test] public void TheStoreGoesOnWithTheGamesConfigurationOnlyWhenItSaysTheSame()
        {
            var copy = JsonUtility.FromJson<GameConfig>(JsonUtility.ToJson(config)); var store = new AtomicSaveStore(path, copy); store.GoOnWith(config); var session = Played(store);
            Assert.That(JsonUtility.ToJson(new AtomicSaveStore(path, config).Load()), Is.EqualTo(JsonUtility.ToJson(session.State)));
            var changed = JsonUtility.FromJson<GameConfig>(JsonUtility.ToJson(config)); changed.initialGold++; Assert.Throws<InvalidOperationException>(() => store.GoOnWith(changed));
        }

        [Test] public void PreparingTheHistoryInTheBackgroundChangesNoByteOfTheNextSave()
        {
            Played(new AtomicSaveStore(path, config)); string other = Path.Combine(folder, "other.json"); File.Copy(path, other);
            var warm = new AtomicSaveStore(path, config); var a = new GameSession(config, warm, warm.Load()); Assert.That(warm.Prepare(a.StateView).Wait(20000), Is.True);
            var cold = new AtomicSaveStore(other, config); var b = new GameSession(config, cold, cold.Load());
            int at = serial; Act(a, CommandKind.Roll); serial = at; Act(b, CommandKind.Roll);
            CollectionAssert.AreEqual(File.ReadAllBytes(other), File.ReadAllBytes(path)); Assert.That(warm.Prepare(null).IsCompleted, Is.True);
        }

        [Test] public void ANewRunInTheSameStoreStartsItsOwnHistory()
        {
            var store = new AtomicSaveStore(path, config); Played(store, 2); var next = new GameSession(config, store); Act(next, CommandKind.NewRun);
            var loaded = new AtomicSaveStore(path, config).Load(); Assert.That(loaded.processedReceipts, Has.Count.EqualTo(1)); Assert.That(JsonUtility.ToJson(loaded), Is.EqualTo(JsonUtility.ToJson(next.State)));
        }
    }
}
