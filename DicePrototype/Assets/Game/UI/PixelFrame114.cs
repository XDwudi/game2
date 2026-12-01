using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // Round the actual nine-slice vertices, including each inner edge. The layout and
    // its hit target keep their design-space bounds. Rotated and world canvases retain
    // their projected geometry.
    [DisallowMultipleComponent]
    public sealed class PixelFrame114 : BaseMeshEffect
    {
        public static void Attach(Image image)
        {
            var component = image.GetComponent<PixelFrame114>();
            bool sample = (ThemeRegistry.Current?.Id ?? GameTheme.DefaultId) == GameTheme.DefaultId;
            if (sample && component == null) component = image.gameObject.AddComponent<PixelFrame114>();
            if (component != null) component.enabled = sample;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            var image = graphic as Image;
            if (!IsActive() || image == null || image.type != Image.Type.Sliced || image.sprite == null) return;
            var canvas = image.canvas;
            if (canvas == null || canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) return;
            var rect = image.rectTransform;
            if (Mathf.Abs(rect.right.y) > .0001f || Mathf.Abs(rect.up.x) > .0001f) return;
            Matrix4x4 toScreen = rect.localToWorldMatrix, toLocal = rect.worldToLocalMatrix;
            var vertex = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                Vector3 physical = toScreen.MultiplyPoint3x4(vertex.position);
                physical.x = Mathf.Round(physical.x);
                physical.y = Mathf.Round(physical.y);
                vertex.position = toLocal.MultiplyPoint3x4(physical);
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
