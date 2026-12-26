using System;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Tests
{
    public sealed class AtomicSaveMetadata07Tests
    {
        [Serializable] private sealed class Envelope { public int schema;public string config,sha256,payload; }
        private GameConfig config;
        private string folder,path;
        private RunState state;
        [SetUp] public void Setup()
        {
            config=JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath,"Game/Data/P0Config.json"))));
            folder=Path.Combine(Application.temporaryCachePath,"DiceCraftLegacyMetadata_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);path=Path.Combine(folder,"active-run.json");
            var session=new GameSession(config,new MemorySaveStore());var result=session.Execute(new SessionCommand{kind=CommandKind.NewRun,commandId="legacy-metadata-seed",seed=71});Assert.That(result.accepted,Is.True);state=session.State;
        }
        private void Version(string file,int schema,string version)
        {var e=JsonUtility.FromJson<Envelope>(File.ReadAllText(file));e.schema=schema;e.config=version;File.WriteAllText(file,JsonUtility.ToJson(e));}
        [TearDown] public void Evidence()=>TestContext.WriteLine("Legacy metadata evidence (isolated): "+folder);

        // v1.1 rewrite (docs/specs/v11/RULES_DELTA.md): no old-version metadata is reported any more and nothing is
        // preserved; both old files are deleted and later saves of this version work as usual.
        // V1.1.7 (S2, F8, decision D8): that Load now says which run it removed, so the menu can mention it once; the next
        // Load says nothing, and LastLoadNotice (the page of a damaged save) still never does.
        [Test] public void SAVE_V11_OldVersionFilesAreDeletedAndNeitherMetadataNorNoticeIsReported()
        {
            var store=new AtomicSaveStore(path,config);store.Save(state);store.Save(state);
            Version(path,2,"p0.4.0");Version(path+".backup",3,"p0.5.0");
            Assert.That(store.Load(),Is.Null);Assert.That(store.LastLoadNotice,Is.Null);
            Assert.That(store.LastIncompatibleSave.Schema,Is.EqualTo(2));Assert.That(store.LastIncompatibleSave.ConfigVersion,Is.EqualTo("p0.4.0"));
            Assert.That(store.LastIncompatibleSave.RunOver,Is.False);Assert.That(store.LastIncompatibleSave.IsLegacyPreserved,Is.False);
            Assert.That(File.Exists(path),Is.False);Assert.That(File.Exists(path+".backup"),Is.False);Assert.That(store.LastDeletedSaveFiles.Length,Is.EqualTo(2));
            Assert.That(Directory.GetFiles(folder,"*.legacy-schema*-*"),Is.Empty);
            store.Load();Assert.That(store.LastIncompatibleSave,Is.Null);Assert.That(store.LastDeletedSaveFiles,Is.Empty);
            store.Save(state);store.Save(state);Assert.That(store.Load(),Is.Not.Null);Assert.That(store.LastIncompatibleSave,Is.Null);Assert.That(store.LastLoadNotice,Is.Null);
        }
        /// <summary>V1.1.7 (S2, F8): only a run that was cut short is worth a word; an ended one is told apart by its phase. A won
        /// run could still go on into endless mode, so it was cut short too (review Q1-1).</summary>
        [TestCase("Selecting",false)][TestCase("Shop",false)][TestCase("RunWon",false)][TestCase("RunFailed",true)][TestCase("EndlessEnded",true)]
        public void S2_F8_TheRemovedRunSaysWhetherItHadEnded(string phase,bool over)
        {
            var store=new AtomicSaveStore(path,config);store.Save(state);
            var e=JsonUtility.FromJson<Envelope>(File.ReadAllText(path));e.config="p1.1.5";e.payload="{\"phase\":\""+phase+"\"}";File.WriteAllText(path,JsonUtility.ToJson(e));
            Assert.That(store.Load(),Is.Null);Assert.That(store.LastIncompatibleSave.RunOver,Is.EqualTo(over));Assert.That(store.LastIncompatibleSave.ConfigVersion,Is.EqualTo("p1.1.5"));
            Assert.That(store.Load(),Is.Null);Assert.That(store.LastIncompatibleSave,Is.Null,"The file is gone, so nothing says it twice.");
        }
        [Test] public void SAVE_ART07_SuccessfulBackupNeverCarriesRejectedActiveVersionIntoUi()
        {
            var store=new AtomicSaveStore(path,config);store.Save(state);store.Save(state);var backup=File.ReadAllBytes(path+".backup");Version(path,3,"p0.5.0");
            Assert.That(store.Load(),Is.Not.Null);Assert.That(store.LastLoadNotice,Is.EqualTo("存档文件损坏，已改用自动备份（可能回到稍早的进度）。"));Assert.That(store.LastIncompatibleSave,Is.Null);
            CollectionAssert.AreEqual(backup,File.ReadAllBytes(path+".backup"));
        }
        // v1.1 rewrite (RULES_DELTA): the valid active file still loads, but the old-version backup next to it is deleted
        // instead of being left alone; a save over an old-version active file sets no metadata and quarantines nothing.
        [Test] public void SAVE_ART07_ValidActiveLoadsAnOldBackupIsDeletedAndSaveProbeDoesNotSetLoadMetadata()
        {
            var store=new AtomicSaveStore(path,config);store.Save(state);store.Save(state);Version(path+".backup",2,"p0.4.0");var active=File.ReadAllBytes(path);
            Assert.That(store.Load(),Is.Not.Null);Assert.That(store.LastIncompatibleSave,Is.Null);Assert.That(store.LastLoadNotice,Is.Null);
            Assert.That(File.Exists(path+".backup"),Is.False,"the old-version backup is deleted");CollectionAssert.AreEqual(active,File.ReadAllBytes(path),"the valid active file is untouched");
            Version(path,3,"p0.5.0");store.Save(state);Assert.That(store.LastIncompatibleSave,Is.Null,"Write validation must not masquerade as a failed Load.");
            Assert.That(Directory.GetFiles(folder,"*.rejected-*"),Is.Empty);Assert.That(File.Exists(path+".backup"),Is.False,"an old-version file never becomes the backup");
            Assert.That(store.Load(),Is.Not.Null);
        }
    }
}
