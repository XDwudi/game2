using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DiceCraft.Editor
{
    public static class V114Setup
    {
        private const string ArtRoot = "Assets/Art/Art114";
        private const string ScenePath = "Assets/Game/Scenes/Bootstrap.unity";

        [MenuItem("DiceCraft/V1.1.4/Bind default dice sample")]
        public static void Integrate()
        {
            if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Finish Play Mode and save existing scene edits before binding.");
            string source=ArtRoot+"/Dice/dice_body_v114.fbx";
            Directory.CreateDirectory(ArtRoot+"/Materials");
            AssetDatabase.Refresh();
            var importer=(ModelImporter)AssetImporter.GetAtPath(source);
            if(importer == null) throw new FileNotFoundException("Generate the Blender master and FBX first.",source);
            importer.globalScale=1; importer.useFileScale=true; importer.bakeAxisConversion=true;
            importer.importCameras=false; importer.importLights=false; importer.addCollider=false; importer.importAnimation=false;
            importer.SaveAndReimport();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(source);
            var mesh=prefab.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).Single();
            var ceramic=Material114("ceramic","Body");
            var glass=Material114("glass","Body");
            glass.SetFloat("_Glass",1);
            glass.SetFloat("_GlassOpacity",.30f);
            glass.SetColor("_BaseColor",new Color(.31f,.66f,.90f));
            var contour=Material114("ink_contour","Contour");
            var enamel=Material114("enamel","Enamel");
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var table=UnityEngine.Object.FindAnyObjectByType<GameApp>().table;
            table.printedAppearance114=new DiceAppearance114 {mesh=mesh,ceramic=ceramic,glass=glass,contour=contour,enamel=enamel};
            foreach(var material in new[]{ceramic,glass,contour,enamel}) EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(table);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("DiceCraft/V1.1.4/Unbind default dice sample")]
        public static void RevertSample()
        {
            if(EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Finish Play Mode and save existing scene edits before changing the binding.");
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var table=UnityEngine.Object.FindAnyObjectByType<GameApp>().table;
            table.printedAppearance114=null;
            EditorUtility.SetDirty(table); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static Material Material114(string name,string shaderName)
        {
            string path=ArtRoot+"/Materials/"+name+".mat";
            var shader=Shader.Find("DiceCraft/Art114/"+shaderName);
            if(shader==null || (SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null && !shader.isSupported)) throw new InvalidOperationException("Missing or unsupported dice shader: "+shaderName);
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null)
            {
                material=new Material(shader){name=name};
                AssetDatabase.CreateAsset(material,path);
            }
            else material.shader=shader;
            return material;
        }
    }
}
