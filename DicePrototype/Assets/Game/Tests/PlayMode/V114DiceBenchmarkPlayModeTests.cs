using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable]
        private sealed class DicePassAa114
        {
            public string pass, colorName, format;
            public int resourceIndex, width, height, nativeSamples, colorSamples;
        }

        [Serializable]
        private sealed class DiceTiming114
        {
            public string unity, os, cpu, gpu, api, shader, runtimeMvid, config, source, quality;
            public string scenario="MaximumPool, seed 114010, ten dice, two gold, two rough, one smooth, one glass, static camera";
            public string rawFile="frames.csv", clock="Uncapped Editor. Wall clock is Stopwatch between successive rendered player-loop yields.";
            public int width,height,msaa,warmup,frames,focused,cpuSamples,gpuSamples,qualityLevel;
            public float canvasScale,cameraSize;
            public bool frameTimingEnabled;
            public string aaMode="unverified",pipelineGuid,rendererGuid,cameraPath,cameraPose,cameraAA,cameraAAQuality,uiCameraPath,worldAttachment,uiAttachment,worldPngSha256,dieShaderSha256;
            public string[] dieShaders;
            public int worldSamples,uiSamples;
            public DicePassAa114 worldOpaque = new DicePassAa114(), worldTransparent = new DicePassAa114();
            public DicePassAa114 uiOpaque = new DicePassAa114(), uiTransparent = new DicePassAa114();
            public bool cameraAllowMSAA,cameraPost,smaaOutput,toneNeutral;
            public double wallMedianMs,wallP95Ms,cpuMedianMs,gpuMedianMs;
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PERF10_TenDiceSample()
        {
            const int warmup=120, frames=360;
            StartRun("114010");
            Assert.That(app.UnlockDebug("XD is god"),Is.True);
            Assert.That(app.EnterDebugWorkspace(),Is.True);Click("CloseDialog");
            var state=app.Session.State;
            var scene=Art07Fixtures.Create(app.Config,Art07FixtureKind.MaximumPool,state.nextItemSerial,state.nextDieSerial);
            scene.sourceRunId=state.sourceRunId;scene.orderedLockedIds.Clear();
            foreach(var roll in scene.currentResults)roll.isLocked=false;
            Assert.That(scene.dice,Has.Count.EqualTo(10));
            for(int i=0;i<scene.dice.Count;i++)
            {
                var die=scene.dice[i];die.isGlass=i==5;die.lifetime="permanent";die.createdStageId=null;
                foreach(var face in die.faces) {face.isGold=i<2;face.texture=i==2||i==3?"rough":i==4?"smooth":"none";}
            }
            var result=app.Send(new SessionCommand{kind=CommandKind.ApplyDebugScene,debugScene=scene});
            Assert.That(result.accepted,Is.True,result.error);
            if(HasActive("RunDebugScene"))Click("RunDebugScene");if(HasActive("CloseDialog"))Click("CloseDialog");
            app.ApplyTheme11(GameTheme.DefaultId);app.SkipVisual();yield return WaitForIdle();yield return WaitInteractionLayout07();
            Assert.That(app.table.ActiveVisualCount,Is.EqualTo(10));
            int oldRate=Application.targetFrameRate,oldSync=QualitySettings.vSyncCount;
            var wall=new double[frames];var cpu=new double[frames];var gpu=new double[frames];
            var stamp=new ulong[frames];var focused=new bool[frames];var latest=new FrameTiming[1];
            ulong previousTimestamp=0;int msaa=QualitySettings.antiAliasing;
            var rp=GraphicsSettings.currentRenderPipeline;
            var property=rp!=null?rp.GetType().GetProperty("msaaSampleCount"):null;
            if(property!=null)msaa=Convert.ToInt32(property.GetValue(rp));
            try
            {
                Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
                for(int i=0;i<warmup;i++){FrameTimingManager.CaptureFrameTimings();yield return null;}
                long previous=Stopwatch.GetTimestamp();
                for(int i=0;i<frames;i++)
                {
                    FrameTimingManager.CaptureFrameTimings();yield return null;
                    long now=Stopwatch.GetTimestamp(); wall[i]=(now-previous)*1000d/Stopwatch.Frequency;previous=now;
                    focused[i]=Application.isFocused;
                    if(FrameTimingManager.GetLatestTimings(1,latest)==0)continue;
                    stamp[i]=latest[0].frameStartTimestamp;
                    if(stamp[i]==previousTimestamp)continue;
                    previousTimestamp=stamp[i];
                    cpu[i]=latest[0].cpuFrameTime; gpu[i]=latest[0].gpuFrameTime;
                }
            }
            finally {QualitySettings.vSyncCount=oldSync;Application.targetFrameRate=oldRate;}
            Assert.That(app.table.ActiveVisualCount,Is.EqualTo(10));
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../artifacts/cache/v114/frames",
                (app.table.bodyMaterial.shader.name=="DiceCraft/Art114/Body"?"sample":"before")+"-msaa"+msaa+"-"+app.table.viewCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().antialiasing,
                Screen.width+"x"+Screen.height,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
            Directory.CreateDirectory(dir);
            double Quantile(double[] sample,double q)
            {
                var values=sample.Where(x=>x>0).OrderBy(x=>x).ToArray();
                return values.Length==0?0:values[Math.Max(0,(int)Math.Ceiling(values.Length*q)-1)];
            }
            var report=new DiceTiming114 {unity=Application.unityVersion,os=SystemInfo.operatingSystem,cpu=SystemInfo.processorType,
                gpu=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString(),shader=app.table.bodyMaterial.shader.name,
                runtimeMvid=typeof(GameApp).Module.ModuleVersionId.ToString(),config=app.Config.configVersion,source=IdentityHead20X(),
                width=Screen.width,height=Screen.height,msaa=msaa,canvasScale=app.canvas.scaleFactor,cameraSize=app.table.viewCamera.orthographicSize,
                frameTimingEnabled=FrameTimingManager.IsFeatureEnabled(),warmup=warmup,frames=frames,focused=focused.Count(x=>x),
                cpuSamples=cpu.Count(x=>x>0),gpuSamples=gpu.Count(x=>x>0),wallMedianMs=Quantile(wall,.5),wallP95Ms=Quantile(wall,.95),
                cpuMedianMs=Quantile(cpu,.5),gpuMedianMs=Quantile(gpu,.5),qualityLevel=QualitySettings.GetQualityLevel(),
                quality=QualitySettings.names[QualitySettings.GetQualityLevel()]};
            var csv=new StringBuilder("frame,focused,wall_ms,timing_stamp,cpu_ms,gpu_ms\n");
            for(int i=0;i<frames;i++)csv.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2:F6},{3},{4:F6},{5:F6}\n",i,focused[i]?1:0,wall[i],stamp[i],cpu[i],gpu[i]);
            File.WriteAllText(Path.Combine(dir,"frames.csv"),csv.ToString());
            File.WriteAllText(Path.Combine(dir,"sample.json"),JsonUtility.ToJson(report,true));
            TestContext.WriteLine("V114_PERF10 "+dir+"; median="+report.wallMedianMs);
#if UNITY_EDITOR
            try {yield return ReadDiceAa114(report,dir);}
            finally {File.WriteAllText(Path.Combine(dir,"sample.json"),JsonUtility.ToJson(report,true));}
            Assert.That(report.aaMode,Is.Not.EqualTo("unverified"),"AA render graph, neutral color or UI RT mismatch; raw timings retained.");
#endif
            Assert.That(wall.All(x=>x>0),Is.True);
        }
    }
}
