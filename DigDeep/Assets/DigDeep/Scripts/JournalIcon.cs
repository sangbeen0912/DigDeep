using UnityEngine;
using UnityEngine.UI;
namespace DigDeep
{
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class JournalIcon : MaskableGraphic
    {
        public string Kind;
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();var r=rectTransform.rect;
            void B(float x,float y,float w,float h)
            {int n=v.currentVertCount;Vector3 P(float xx,float yy)=>new Vector3(r.x+xx*r.width/16,r.y+(16-yy)*r.height/16);v.AddVert(P(x,y),color,Vector2.zero);v.AddVert(P(x,y+h),color,Vector2.zero);v.AddVert(P(x+w,y+h),color,Vector2.zero);v.AddVert(P(x+w,y),color,Vector2.zero);v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);}
            switch(Kind)
            {
                case "shop":B(2,5,12,2);B(4,2,8,2);B(3,4,10,2);B(3,7,2,7);B(11,7,2,7);B(3,12,10,2);B(7,8,2,4);break;
                case "inventory":case "items":B(3,5,10,9);B(5,2,6,2);B(4,4,8,2);B(5,8,6,1);B(7,10,2,2);break;
                case "upgrade":case "forge":B(2,5,12,3);B(4,8,8,2);B(6,10,4,2);B(3,13,10,2);B(1,4,4,1);break;
                case "codex":B(2,2,2,12);B(4,2,9,2);B(12,3,2,11);B(3,12,10,2);B(6,6,5,1);B(6,9,4,1);break;
                case "back":B(2,7,12,2);B(2,6,2,4);B(4,4,2,2);B(4,10,2,2);B(6,2,2,2);B(6,12,2,2);break;
                case "hunt":B(7,2,2,10);B(5,9,6,2);B(7,12,2,3);B(6,2,4,2);B(6,4,1,4);break;
                case "map":B(2,3,4,10);B(6,4,4,10);B(10,2,4,10);B(7,6,1,5);break;
                case "reset":B(3,3,10,2);B(5,1,6,2);B(4,5,8,9);B(6,7,1,5);B(9,7,1,5);break;
                case "energy":B(8,1,4,3);B(6,4,4,3);B(4,7,8,2);B(7,9,3,3);B(6,12,2,3);break;
                case "coin":B(4,2,8,2);B(2,4,2,8);B(12,4,2,8);B(4,12,8,2);B(7,5,2,6);break;
                default:B(3,3,10,3);B(7,5,2,9);B(2,5,2,3);B(12,5,2,2);break;
            }
        }
    }
}
