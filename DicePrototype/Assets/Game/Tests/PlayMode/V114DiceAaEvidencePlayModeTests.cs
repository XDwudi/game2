#if UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        // Uses Unity 6000.6's Render Graph Viewer snapshot. It is acquired only after the 360
        // measured frames. The graph's execution ID is the real Camera's EntityId.
        private sealed class DiceGraph114 : IDisposable
        {
            private const string NS="UnityEngine.Rendering.RenderGraphModule.";
            private readonly Type session;
            private static Type Find(string type)=>Type.GetType(NS+type+", Unity.RenderPipelines.Core."+
                (type=="RenderGraphEditorLocalDebugSession"?"Editor":"Runtime"),true);
            public DiceGraph114()
            {
                session=Find("RenderGraphDebugSession");
                Assert.That(session.GetProperty("currentDebugSession").GetValue(null),Is.Null,"A separate Render Graph Viewer session is active");
                session.GetMethod("Create",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(Type)},null)
                    .Invoke(null,new object[]{Find("RenderGraphEditorLocalDebugSession")});
            }
            public void Dispose()=>session.GetMethod("EndSession").Invoke(null,null);
            private static T Field<T>(object v,string key)=>(T)v.GetType().GetField(key).GetValue(v);
            private static IList Textures(object lists)=>(IList)lists.GetType().GetProperty("Item").GetValue(lists,new object[]{0});
            private static string Key(string s)=>new string(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
            private static void ReadColorPass(Camera cam, object[] live, IList textures, string passKey, DicePassAa114 output)
            {
                var pass = live.Single(p => Key(Field<string>(p, "name")) == passKey);
                var nrp = Field<object>(pass, "nrpInfo");
                output.pass = Field<string>(pass, "name");
                output.nativeSamples = Field<int>(nrp, "samples");
                string label = cam.name + " / " + output.pass;
                Assert.That(Field<int>(nrp, "width"), Is.EqualTo(cam.pixelWidth), label);
                Assert.That(Field<int>(nrp, "height"), Is.EqualTo(cam.pixelHeight), label);
                var native = Field<object>(nrp, "nativePassInfo");
                Assert.That(native, Is.Not.Null, label + " native raster pass");
                var names = Field<IList>(native, "attachmentInfos").Cast<object>()
                    .Select(a => Field<string>(a, "resourceName")).ToArray();
                // resourceWriteLists contains unversioned ResourceHandle.index. Its index is local to this
                // camera's single graph snapshot. Native attachment names further exclude non-attachment writes.
                var written = Textures(Field<object>(pass, "resourceWriteLists")).Cast<int>().Distinct();
                var colors = written.Where(i =>
                {
                    var resource = textures[i];
                    var t = Field<object>(resource, "textureData");
                    if (t == null || Field<int>(t, "width") != cam.pixelWidth || Field<int>(t, "height") != cam.pixelHeight ||
                        !names.Contains(Field<string>(resource, "name"))) return false;
                    var fmt = Field<GraphicsFormat>(t, "format");
                    return fmt != GraphicsFormat.None && !GraphicsFormatUtility.IsDepthStencilFormat(fmt) &&
                        !GraphicsFormatUtility.IsDepthFormat(fmt) && !GraphicsFormatUtility.IsStencilFormat(fmt);
                }).ToArray();
                Assert.That(colors.Length, Is.EqualTo(1), label + " unique full-size color attachment");
                output.resourceIndex = colors[0];
                var color = textures[output.resourceIndex];
                var desc = Field<object>(color, "textureData");
                output.colorName = Field<string>(color, "name");
                output.format = Field<GraphicsFormat>(desc, "format").ToString();
                output.width = Field<int>(desc, "width"); output.height = Field<int>(desc, "height");
                output.colorSamples = Field<int>(desc, "samples");
                Assert.That(output.colorSamples, Is.EqualTo(output.nativeSamples), label + " attachment/native samples");
            }

            public int Read(Camera cam, DicePassAa114 opaque, DicePassAa114 transparent, out bool smaa, out string attachment)
            {
                var data=session.GetMethod("GetDebugData").Invoke(null,new object[]{"URPRenderGraph",cam.GetEntityId()});
                Assert.That(Field<bool>(data,"valid"),Is.True,cam.name+" render graph");
                var passes=Field<IList>(data,"passList").Cast<object>().ToArray();
                var textures=Textures(Field<object>(data,"resourceLists"));
                var live=passes.Where(p=>!Field<bool>(p,"culled")).ToArray();
                ReadColorPass(cam, live, textures, "drawopaqueobjects", opaque);
                ReadColorPass(cam, live, textures, "drawtransparentobjects", transparent);
                Assert.That(transparent.resourceIndex, Is.EqualTo(opaque.resourceIndex), cam.name + " shared opaque/transparent color resource");
                Assert.That(transparent.nativeSamples, Is.EqualTo(opaque.nativeSamples), cam.name + " transparent pass samples");
                int samples = transparent.nativeSamples;
                attachment = transparent.colorName;
                bool Active(string name)=>live.Any(p=>Key(Field<string>(p,"name"))==Key(name));
                var blend=live.Where(p=>Key(Field<string>(p,"name"))=="smaaneighborhoodblend").ToArray();
                smaa=blend.Length==1 && Active("Blit SMAA Edge Detection") && Active("Blit SMAA Blend Weights") &&
                    Textures(Field<object>(blend[0],"resourceWriteLists")).Cast<int>().Select(i=>textures[i])
                    .Any(r=>Field<string>(r,"name")=="CameraColorSMAA" && Field<IList>(r,"consumerList").Cast<int>().Any(i=>!Field<bool>(passes[i],"culled")));
                Assert.That(samples,Is.GreaterThan(0));return samples;
            }
        }
        private static string CameraPoseAa114(Camera c)
        {
            var culture=CultureInfo.InvariantCulture;
            return string.Join("|",c.worldToCameraMatrix.ToString("R",culture),c.projectionMatrix.ToString("R",culture),
                c.pixelRect.ToString("R",culture),c.orthographic,c.cullingMask,c.targetDisplay,c.allowHDR,c.allowDynamicResolution);
        }
        private static string HashAa114(byte[] bytes)
        {
            using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        private string DieShadersAa114(out string[] manifest)
        {
            var renderers=app.table.GetComponentsInChildren<Renderer>(false).Where(r=>r.enabled && r.gameObject.activeInHierarchy).ToArray();
            Assert.That(renderers.Count(r=>r.name=="Body"),Is.EqualTo(10),"Visible world die bodies");
            var shaders=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Select(m=>m.shader).Distinct().ToArray();
            Assert.That(shaders,Does.Contain(app.table.bodyMaterial.shader));
            manifest=shaders.Select(s=>
            {
                string path=AssetDatabase.GetAssetPath(s);
                var pkg=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
                string disk=pkg!=null&&path.StartsWith(pkg.assetPath+"/",StringComparison.Ordinal)
                    ?Path.Combine(pkg.resolvedPath,path.Substring(pkg.assetPath.Length+1)):path;
                string raw=File.Exists(disk)?HashAa114(File.ReadAllBytes(disk)):"builtin:"+Application.unityVersion;
                Assert.That(File.Exists(disk)||!path.StartsWith("Assets/",StringComparison.Ordinal),Is.True,path);
                return s.name+"|"+path+"|"+AssetDatabase.AssetPathToGUID(path)+"|"+AssetDatabase.GetAssetDependencyHash(path)+"|"+raw;
            }).OrderBy(line=>line,StringComparer.Ordinal).ToArray();
            return HashAa114(Encoding.UTF8.GetBytes(string.Join("\n",manifest)));
        }
        private static bool NeutralAa114(VolumeStack v) => v!=null && !v.GetComponent<Bloom>().IsActive() &&
            !v.GetComponent<Vignette>().IsActive() && !v.GetComponent<Tonemapping>().IsActive() &&
            !v.GetComponent<MotionBlur>().IsActive() && !v.GetComponent<ColorAdjustments>().IsActive() &&
            !v.GetComponent<ColorLookup>().IsActive() && !v.GetComponent<ChannelMixer>().IsActive() &&
            !v.GetComponent<WhiteBalance>().IsActive() && !v.GetComponent<LiftGammaGain>().IsActive() &&
            !v.GetComponent<ShadowsMidtonesHighlights>().IsActive() && !v.GetComponent<SplitToning>().IsActive();
        private IEnumerator ReadDiceAa114(DiceTiming114 r,string dir)
        {
            var cam=app.table.viewCamera;
            Assert.That(cam,Is.SameAs(Camera.main));Assert.That(cam.targetTexture,Is.Null);
            var data=cam.GetComponent<UniversalAdditionalCameraData>();
            var rp=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Assert.That(rp,Is.Not.Null);r.pipelineGuid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(rp));
            var pipe=new SerializedObject(rp);
            int index=new SerializedObject(data).FindProperty("m_RendererIndex").intValue;
            var renderer=pipe.FindProperty("m_RendererDataList").GetArrayElementAtIndex(index<0?pipe.FindProperty("m_DefaultRendererIndex").intValue:index).objectReferenceValue;
            r.rendererGuid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(renderer));r.cameraPath=ScenePath114(cam.transform);
            Assert.That(r.pipelineGuid,Is.EqualTo("4b83569d67af61e458304325a23e5dfd"),"Desktop PC pipeline");
            Assert.That(r.rendererGuid,Is.EqualTo("f288ae1f4751b564a96ac7587541f7a2"),"Desktop PC renderer");
            r.cameraPose=CameraPoseAa114(cam);r.cameraAllowMSAA=cam.allowMSAA;r.cameraPost=data.renderPostProcessing;
            r.dieShaderSha256=DieShadersAa114(out r.dieShaders);
            r.cameraAA=data.antialiasing.ToString();r.cameraAAQuality=data.antialiasingQuality.ToString();
            bool visited=false;
            void Inspect(ScriptableRenderContext context,Camera rendered)
            {
                if(rendered!=cam)return;
                visited=true;r.toneNeutral=!r.cameraPost||NeutralAa114(VolumeManager.instance.stack);
            }
            using(var graph=new DiceGraph114())
            {
                RenderPipelineManager.endCameraRendering+=Inspect;
                try { yield return new WaitForEndOfFrame();yield return new WaitForEndOfFrame(); }
                finally { RenderPipelineManager.endCameraRendering-=Inspect; }
                Assert.That(visited,Is.True,"Main camera executed");
                r.worldSamples=graph.Read(cam, r.worldOpaque, r.worldTransparent, out r.smaaOutput, out r.worldAttachment);
                string image=Path.Combine(dir,"world.png");
                GrabTextPixels114(image);
                using(var file=File.OpenRead(image))using(var sha=System.Security.Cryptography.SHA256.Create())
                    r.worldPngSha256=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
                Click("ViewDice");yield return Art073Settle();yield return new WaitForEndOfFrame();
                var layer=app.UiDiceLayer073;
                Assert.That(layer.View.targetTexture,Is.SameAs(layer.Texture));Assert.That(layer.Texture.antiAliasing,Is.EqualTo(4));
                Assert.That(layer.Texture.IsCreated() && layer.View.allowMSAA && layer.View.enabled,Is.True);
                r.uiCameraPath=ScenePath114(layer.View.transform);
                r.uiSamples=graph.Read(layer.View, r.uiOpaque, r.uiTransparent, out bool uiSmaa, out r.uiAttachment);
                Assert.That(uiSmaa,Is.False,"Independent UI camera obtained world SMAA");
                Click("CloseDialog");
            }
            r.aaMode="unverified";
            if(r.cameraAllowMSAA && r.uiSamples==4 && r.toneNeutral)
            {
                if(r.msaa==1 && r.worldSamples==1 && !r.cameraPost && !r.smaaOutput && r.cameraAA=="None")r.aaMode="off";
                if(r.msaa==4 && r.worldSamples==4 && !r.cameraPost && !r.smaaOutput && r.cameraAA=="None")r.aaMode="msaa4";
                if(r.msaa==1 && r.worldSamples==1 && r.cameraPost && r.smaaOutput && data.antialiasing==AntialiasingMode.SubpixelMorphologicalAntiAliasing)r.aaMode="smaa";
            }
        }
    }
}
#endif
