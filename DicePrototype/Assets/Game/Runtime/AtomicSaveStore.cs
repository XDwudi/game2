using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using DiceCraft.Core;
using UnityEngine;

namespace DiceCraft
{
    public enum SaveSlotPolicy { Any, Normal, Debug }
    /// <summary>Writes and flushes a complete candidate before replacing the active save.
    /// The core owns retry/idempotency; this adapter never recomputes game results.</summary>
    public sealed class AtomicSaveStore : IHistorySaveStore
    {
        [Serializable] private sealed class Envelope
        {
            public int schema;
            public string config, sha256, payload;
        }
        public string SavePath { get; }
        public string LastLoadNotice { get; private set; }
        public sealed class IncompatibleSaveInfo
        {
            public int Schema { get; }
            public string ConfigVersion { get; }
            public bool IsLegacyPreserved { get; }
            /// <summary>V1.1.7 (S2, F8): the run in that save had already ended, so nothing was cut short.</summary>
            public bool RunOver { get; }
            internal IncompatibleSaveInfo(int schema,string version,bool preserved,bool runOver)
            { Schema=schema;ConfigVersion=version;IsLegacyPreserved=preserved;RunOver=runOver; }
        }
        /// <summary>
        /// V1.1.7 (S2, F8, decision D8): the run of another version that the last Load deleted, when this slot has no save of
        /// this version. The main menu then says once that it cannot be continued. Null in every other case. The file itself is
        /// still deleted without a copy (docs/specs/v11/DEV_PLAN.md 4.5); from v1.1 to v1.1.6 this was always null.
        /// </summary>
        public IncompatibleSaveInfo LastIncompatibleSave { get; private set; }
        /// <summary>
        /// v1.1 diagnostic only: the files the last Load deleted because another version wrote them (active, backup,
        /// earlier legacy copies). Empty when nothing was deleted. Never shown to the player.
        /// </summary>
        public string[] LastDeletedSaveFiles { get; private set; } = Array.Empty<string>();
        private GameConfig config;
        private GameSession validator;
        private readonly SaveSlotPolicy policy;
        private readonly SaveHistory history = new SaveHistory();
        private SaveBytes lastValidatedWrite;
        public AtomicSaveStore(string path, GameConfig cfg, SaveSlotPolicy slotPolicy=SaveSlotPolicy.Any)
        {
            SavePath = path; config = cfg; policy=slotPolicy;
            // This private session never receives commands or a restored state. Reuse
            // the exact production validator without cloning all historical receipts
            // merely to decide whether the old active file is a safe backup.
            validator = new GameSession(cfg, new MemorySaveStore());
        }
        /// <summary>V1.1.9: the startup reads a save on a worker thread with a copy of the configuration, and the game goes on
        /// with its own. A receipt the session has checked is known here only under the same configuration object, so the store
        /// changes to the game's one, which must say the same.</summary>
        public void GoOnWith(GameConfig live)
        {
            if (ReferenceEquals(live, config)) return;
            if (JsonUtility.ToJson(live) != JsonUtility.ToJson(config)) throw new InvalidOperationException("存档校验用的配置与游戏配置不同。");
            config = live; validator = new GameSession(live, new MemorySaveStore());
        }
        /// <summary>V1.1.9: writes out the text of a loaded run's receipts in the background, which the first save would otherwise
        /// do. Committed receipts never change; a save that comes meanwhile waits, and one that finds nothing does it itself.</summary>
        public Task Prepare(RunState view)
        {
            if (view == null || view.processedReceipts.Count == 0) return Task.CompletedTask;
            return Task.Run(() => { try { lock (history) history.Follow(view.processedReceipts); } catch (Exception) { /* The save writes it. */ } });
        }
        public void Save(RunState snapshot)
        {
            // A successful write alone does not prove validity: callers other than
            // GameSession can use this adapter. Validate before accepting any bytes
            // into the private known-good cache or touching existing files.
            validator.ValidateState(snapshot);
            ValidateSlot(snapshot);
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            // V1.1.9: the receipts come first in the payload and their text is kept, so a save writes out and hashes only what
            // is new (SaveHistory). The envelope and what a load reads from it are the same as before.
            SaveBytes data; lock (history) data = history.Write(snapshot, sha => JsonUtility.ToJson(new Envelope { schema = config.saveSchemaVersion, config = config.configVersion, sha256 = sha, payload = "" }));
            string temp = SavePath + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            { data.WriteTo(file); file.Flush(true); }
            if (File.Exists(SavePath))
            {
                // Never replace a good backup with a corrupt/incompatible active file.
                // Validate at write time too: Save is allowed without a preceding Load.
                // The previous envelope usually is the exact byte array this adapter
                // validated: what it committed or, since V1.1.9, what it loaded. Compare all bytes (never just mtime/length)
                // to avoid parsing the growing receipt history again on every save.
                // External changes and a fresh adapter retain the full original check.
                bool valid = lastValidatedWrite != null && lastValidatedWrite.SameAsFile(SavePath);
                if(!valid)valid=TryRead(SavePath, out _, out _);
                // A corrupt file of this version is quarantined as before. v1.1: a file written by another version
                // is simply overwritten; it is neither quarantined nor rotated into the backup.
                if (!valid && !IsOtherVersion(SavePath))
                {
                    string rejected = SavePath + ".rejected-" + Guid.NewGuid().ToString("N");
                    File.Copy(SavePath, rejected, false);
                }
                File.Replace(temp, SavePath, valid ? SavePath + ".backup" : null, true);
            }
            else File.Move(temp, SavePath);
            // Failed Replace/Move must leave the previous cache intact for exact retry.
            lastValidatedWrite=data;
        }
        public RunState Load()
        {
            LastLoadNotice = null;LastIncompatibleSave=null;
            var removed=DeleteOtherVersionSaves();
            Exception first = null; bool current = false;
            foreach (string candidate in new[] { SavePath, SavePath + ".backup" })
            {
                // A file of another version that could not be deleted is ignored: never read and never reported.
                if (!File.Exists(candidate) || IsOtherVersion(candidate)) continue;
                current = true;
                if (TryRead(candidate, out RunState state, out Exception error))
                {
                    if (candidate != SavePath) LastLoadNotice = "存档文件损坏，已改用自动备份（可能回到稍早的进度）。";
                    return state;
                }
                if (first == null) first = error;
            }
            if (!current) { LastIncompatibleSave=removed;return null; } // no save of this version: nothing to restore
            LastLoadNotice = first == null ? "没有可恢复的存档" : first.Message;
            return null;
        }
        /// <summary>
        /// v1.1 (DEV_PLAN 4.5): the active save and the backup are deleted when another version wrote them (the envelope
        /// declares a different save schema or configuration version), together with every legacy copy that earlier
        /// versions left next to this slot. Nothing of this version is ever deleted here: a damaged file of this version
        /// keeps the existing backup fallback, notice and quarantine. LastLoadNotice never mentions a deleted old save.
        /// Deleting is best effort; a file that cannot be deleted now is retried by the next Load.
        /// V1.1.7 (S2, F8): returns what the deleted run was (the active save, else the backup), or null.
        /// </summary>
        private IncompatibleSaveInfo DeleteOtherVersionSaves()
        {
            var deleted = new System.Collections.Generic.List<string>();IncompatibleSaveInfo run=null;
            foreach (string candidate in new[] { SavePath, SavePath + ".backup" })
            {
                if (!File.Exists(candidate) || !IsOtherVersion(candidate)) continue;
                var info = DescribeOtherVersion(candidate);
                if (!TryDelete(candidate)) continue;
                deleted.Add(candidate);
                if (run == null) run = info;
            }
            string folder = Path.GetDirectoryName(SavePath), prefix = Path.GetFileName(SavePath) + ".legacy-schema";
            string[] legacy = Array.Empty<string>();
            try { if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) legacy = Directory.GetFiles(folder, prefix + "*"); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            // The exact prefix check guards against wildcard matches on short (8.3) file names.
            foreach (string file in legacy.Where(f => Path.GetFileName(f).StartsWith(prefix, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
                if (TryDelete(file)) deleted.Add(file);
            // Report normalised absolute paths: SavePath may mix '/' and '\' while the folder listing uses '\'.
            LastDeletedSaveFiles = deleted.Select(Path.GetFullPath).ToArray();
            return run;
        }
        [Serializable] private sealed class RunPhase { public string phase; }
        /// <summary>The version of another version's save and whether its run had ended. Nothing else of it is read, and a payload
        /// that cannot be read counts as a run that had not ended. So does a run that was won and had not gone on into endless
        /// mode (review Q1-1): "RunWon" is only left by entering endless mode, which the removed run can no longer do.</summary>
        private static IncompatibleSaveInfo DescribeOtherVersion(string path)
        {
            var e = JsonUtility.FromJson<Envelope>(File.ReadAllText(path, Encoding.UTF8));string phase=null;
            try { phase = JsonUtility.FromJson<RunPhase>(e.payload ?? "")?.phase; } catch (Exception) { }
            return new IncompatibleSaveInfo(e.schema, e.config, false, phase != "RunWon" && DiceCraft.Presentation.EndlessView116.IsRunOver(phase));
        }
        private static bool TryDelete(string file)
        {
            try { File.Delete(file); return !File.Exists(file); }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        /// <summary>
        /// Whether a file's envelope declares a version other than the current one. An envelope that cannot be read or
        /// declares no version at all is damage, not another version, and is never deleted.
        /// </summary>
        private bool IsOtherVersion(string path)
        {
            try { return DeclaresOtherVersion(JsonUtility.FromJson<Envelope>(File.ReadAllText(path, Encoding.UTF8))); }
            catch (Exception) { return false; }
        }
        private bool DeclaresOtherVersion(Envelope e)
            => e != null && e.schema > 0 && !string.IsNullOrEmpty(e.config) && (e.schema != config.saveSchemaVersion || e.config != config.configVersion);
        private bool TryRead(string path, out RunState state, out Exception error)
        {
            state=null;error=null;
            try
            {
                byte[] raw=File.ReadAllBytes(path);Envelope e;
                using(var reader=new StreamReader(new MemoryStream(raw),Encoding.UTF8))e=JsonUtility.FromJson<Envelope>(reader.ReadToEnd());
                // v1.1: another version's file is never read; Load deletes it first and Save overwrites it.
                if(DeclaresOtherVersion(e))throw new InvalidDataException("存档来自其他版本。");
                if(e==null||e.schema!=config.saveSchemaVersion||e.config!=config.configVersion)throw new InvalidDataException("存档文件已损坏");
                if(string.IsNullOrEmpty(e.payload)||Hash(e.payload)!=e.sha256)throw new InvalidDataException("存档文件已损坏");
                state=JsonUtility.FromJson<RunState>(e.payload);
                if(state==null||state.configVersion!=config.configVersion||state.saveSchemaVersion!=config.saveSchemaVersion||
                   string.IsNullOrEmpty(state.runId)||state.dice==null||state.stage==null||state.gold<0)throw new InvalidDataException("存档文件已损坏");
                // Unity serializes null nested classes as all-default objects. Normalize
                // only its exact empty placeholder before the first-ever Submit; a real
                // or inconsistent historical record must still fail validation.
                if(state.lastSubmission!=null&&state.processedReceipts!=null
                    &&!state.processedReceipts.Any(r=>r?.command?.kind==CommandKind.Submit)
                    &&JsonUtility.ToJson(state.lastSubmission)==JsonUtility.ToJson(new SubmissionRecord()))
                    state.lastSubmission=null;
                // v1.1.1 (W9a): a bonus entry of a colour or a gold face has no emitting card (emitterId and stateOwnerId
                // null), and the rules check that when they explain a frozen hand. JsonUtility writes a null string as "",
                // so a reloaded hand failed that check ("Frozen additive mismatch") and its score details could not open.
                RestoreNullBonusSources111(state.lastSubmission?.breakdown);
                if(state.processedReceipts!=null)foreach(var receipt in state.processedReceipts)RestoreNullBonusSources111(receipt?.submission?.breakdown);
                // Use the production invariants before trusting a file as a valid backup.
                validator.ValidateState(state);
                ValidateSlot(state);
                if(path==SavePath)lastValidatedWrite=new SaveBytes(raw,Array.Empty<byte>(),0,Array.Empty<byte>());
                return true;
            }
            catch(Exception ex){state=null;error=ex;return false;}
        }
        /// <summary>Gives a reloaded bonus entry back the null source the session recorded (JsonUtility reads it as "").</summary>
        private static void RestoreNullBonusSources111(ScoreBreakdown breakdown)
        {
            if(breakdown?.additiveEntries==null)return;
            foreach(var entry in breakdown.additiveEntries)
            {
                if(entry==null)continue;
                if(entry.emitterId=="")entry.emitterId=null;
                if(entry.stateOwnerId=="")entry.stateOwnerId=null;
            }
        }
        private void ValidateSlot(RunState state)
        {
            if(policy==SaveSlotPolicy.Normal&&(state.debugWorkspace||state.isDebug))throw new InvalidDataException("调试存档不能作为普通挑战恢复或保存。");
            if(policy==SaveSlotPolicy.Debug&&!state.debugWorkspace)throw new InvalidDataException("普通挑战不能写入调试分区。");
        }
        private static string Hash(string text)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
    }
}
