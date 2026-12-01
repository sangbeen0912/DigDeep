using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Forge
{
    // Small code-native UI glyphs for the framework. No temporary bitmap assets.
    public enum ForgeGlyphKind { Sword, Scroll, Unknown }
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ForgeGlyph : MaskableGraphic
    {
        public ForgeGlyphKind kind;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            void Quad(float x,float y,float w,float h,Color tint)
            {
                int n=vh.currentVertCount;var c=tint*color;
                vh.AddVert(new Vector3(r.x+x*r.width,r.y+y*r.height),c,Vector2.zero);
                vh.AddVert(new Vector3(r.x+x*r.width,r.y+(y+h)*r.height),c,Vector2.zero);
                vh.AddVert(new Vector3(r.x+(x+w)*r.width,r.y+(y+h)*r.height),c,Vector2.zero);
                vh.AddVert(new Vector3(r.x+(x+w)*r.width,r.y+y*r.height),c,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
            if(kind==ForgeGlyphKind.Sword)
            {
                Quad(.44f,.1f,.12f,.25f,new Color32(112,67,39,255));Quad(.40f,.08f,.2f,.06f,new Color32(181,137,67,255));
                Quad(.25f,.32f,.50f,.065f,new Color32(177,137,67,255));
                Quad(.40f,.385f,.20f,.49f,new Color32(123,143,159,255));Quad(.40f,.385f,.08f,.49f,new Color32(224,235,240,255));
                Quad(.44f,.875f,.12f,.045f,new Color32(206,221,230,255));Quad(.48f,.92f,.04f,.04f,Color.white);
            }
            else if(kind==ForgeGlyphKind.Scroll)
            {
                Quad(.2f,.15f,.6f,.7f,new Color32(224,200,149,255));Quad(.15f,.10f,.7f,.12f,new Color32(158,111,57,255));
                Quad(.15f,.8f,.7f,.12f,new Color32(184,141,79,255));Quad(.34f,.35f,.32f,.04f,new Color32(116,92,63,255));
                Quad(.34f,.5f,.32f,.04f,new Color32(116,92,63,255));Quad(.34f,.65f,.22f,.04f,new Color32(116,92,63,255));
            }
            else
            {
                var shade=new Color32(64,78,87,255);Quad(.25f,.30f,.5f,.45f,shade);Quad(.35f,.75f,.30f,.12f,shade);Quad(.15f,.15f,.7f,.15f,shade);
            }
        }
    }
}
