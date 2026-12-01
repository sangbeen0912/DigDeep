using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Forge
{
    // The route and all node discs share one UI mesh; no sprite or object per path dot.
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ForgeMapGraphic : MaskableGraphic
    {
        public static readonly Vector2[] Points={new Vector2(128,606),new Vector2(300,445),new Vector2(130,306),new Vector2(360,198)};
        public bool[] available=new bool[4],cleared=new bool[4];
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            Vector3 At(Vector2 p)=>new Vector3(r.x+p.x,r.y+r.height-p.y);
            void Disc(Vector2 p,float radius,Color tint,int sides=16)
            {
                int n=vh.currentVertCount;vh.AddVert(At(p),tint*color,Vector2.zero);
                for(int i=0;i<=sides;i++){float a=i*Mathf.PI*2/sides;vh.AddVert(At(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius),tint*color,Vector2.zero);}
                for(int i=0;i<sides;i++)vh.AddTriangle(n,n+i+1,n+i+2);
            }
            var path=new[]{Points[0],new Vector2(205,558),new Vector2(255,510),Points[1],new Vector2(278,390),new Vector2(204,350),Points[2],new Vector2(205,277),new Vector2(284,260),Points[3]};
            float carry=0;
            for(int i=1;i<path.Length;i++)
            {
                Vector2 a=path[i-1],b=path[i];float length=Vector2.Distance(a,b);
                for(float d=carry;d<length;d+=12){var p=Vector2.Lerp(a,b,d/length);Disc(p,5,new Color32(19,40,39,235),8);Disc(p,2.8f,new Color32(212,184,113,230),8);}
                carry=Mathf.Repeat(carry-length,12);
            }
            for(int i=0;i<Points.Length;i++)
            {
                bool ready=i<available.Length&&available[i],done=i<cleared.Length&&cleared[i];
                Disc(Points[i]+new Vector2(0,5),38,new Color32(12,29,32,180));
                Disc(Points[i],36,new Color32(18,39,42,255));
                Disc(Points[i],31,ready?new Color32(239,189,88,255):new Color32(90,113,114,255));
                Disc(Points[i],26,done?new Color32(41,128,162,255):ready?new Color32(43,112,70,255):new Color32(29,48,57,255));
                if(ready&&!done)Disc(Points[i]+new Vector2(-9,-11),5,new Color32(120,186,105,210),8);
            }
        }
    }
}
