using UnityEngine;
using UnityEngine.UI;
namespace DigDeep
{
    // Pixel-cut paper and workshop surfaces share the default UI material. No textures or per-frame allocations.
    public sealed class JournalImage : Image
    {
        [SerializeField] JournalKind kind;
        bool pressed,disabled;
        public JournalKind Kind {get=>kind;set{if(kind==value)return;kind=value;SetVerticesDirty();}}
        public bool Pressed {get=>pressed;set{if(pressed==value)return;pressed=value;SetVerticesDirty();}}
        public bool Disabled {get=>disabled;set{if(disabled==value)return;disabled=value;SetVerticesDirty();}}
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();Rect r=rectTransform.rect;float w=r.width,h=r.height;if(w<1||h<1)return;
            bool select=(color.g>color.r*1.3f&&color.b>color.r*1.2f&&color.r>.2f)||(color.r>.7f&&color.g>.5f&&color.b<.55f);
            bool off=disabled||(kind==JournalKind.Primary&&color.r<.5f&&color.g<.5f);
            bool paper=kind==JournalKind.Book||kind==JournalKind.Sheet||kind==JournalKind.Slot||kind==JournalKind.PaperButton||kind==JournalKind.Tab;
            Color fill=paper?JournalUi.Paper:JournalUi.Steel;
            if(kind==JournalKind.Slot||kind==JournalKind.PaperButton||kind==JournalKind.Tab)fill=JournalUi.PaperShade;
            if(kind==JournalKind.Tab&&select)fill=new Color32(196,219,199,255);
            if(kind==JournalKind.Primary)fill=off?new Color32(186,180,158,255):color.r>color.g*1.5f&&color.g<.35f?JournalUi.Danger:JournalUi.Amber;
            if(off&&paper)fill=new Color32(211,204,184,255);
            if(pressed)fill=Color.Lerp(fill,Color.black,.13f);
            float cut=kind==JournalKind.Book?8:kind==JournalKind.Slot?3:5;
            float drop=pressed?1:4;
            Poly(0,-drop,w,h,cut,new Color32(12,20,22,115));
            Poly(0,0,w,h,cut,paper?new Color32(125,102,65,255):new Color32(12,26,27,255));
            Poly(2,2,w-4,h-4,Mathf.Max(1,cut-1),fill);
            RectFill(5,h-4,w-10,1,paper?new Color32(255,250,226,255):new Color32(99,123,111,255));
            if(kind==JournalKind.Book)
            {
                RectFill(7,8,3,h-16,new Color32(186,157,108,255));RectFill(12,8,1,h-16,new Color32(213,190,145,255));
                for(float y=26;y<h-20;y+=38)RectFill(3,y,6,2,new Color32(123,94,56,255));
                RectFill(w-15,h-14,10,10,new Color32(220,197,154,255));
                for(float y=44;y<h-12;y+=30)RectFill(22,y,w-42,1,new Color(0.47f,.37f,.22f,.055f));
            }
            if(kind==JournalKind.Slot){RectFill(7,7,w-14,1,new Color32(199,174,127,255));if(select)RectFill(3,5,3,h-10,JournalUi.Teal);}
            if(kind==JournalKind.Tab)RectFill(7,3,w-14,select?4:1,select?JournalUi.Teal:new Color32(179,153,107,255));
            if(kind==JournalKind.Button||kind==JournalKind.Primary)
            {
                RectFill(6,4,w-12,pressed?1:3,kind==JournalKind.Primary?new Color32(154,98,34,255):new Color32(12,31,31,255));
                RectFill(5,h*.5f-2,2,4,kind==JournalKind.Primary?new Color32(255,232,159,255):new Color32(185,156,102,255));
                RectFill(w-7,h*.5f-2,2,4,kind==JournalKind.Primary?new Color32(255,232,159,255):new Color32(185,156,102,255));
            }
            void RectFill(float x,float y,float width,float height,Color c)
            {if(width<=0||height<=0)return;int n=v.currentVertCount;c.a*=color.a;v.AddVert(new Vector3(r.x+x,r.y+y),c,Vector2.zero);v.AddVert(new Vector3(r.x+x,r.y+y+height),c,Vector2.zero);v.AddVert(new Vector3(r.x+x+width,r.y+y+height),c,Vector2.zero);v.AddVert(new Vector3(r.x+x+width,r.y+y),c,Vector2.zero);v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);}
            void Poly(float x,float y,float width,float height,float c,Color ink)
            {
                if(width<1||height<1)return;c=Mathf.Min(c,Mathf.Min(width,height)*.3f);int n=v.currentVertCount;ink.a*=color.a;
                Add(x,y+c);Add(x+c,y);Add(x+width-c,y);Add(x+width,y+c);Add(x+width,y+height-c);Add(x+width-c,y+height);Add(x+c,y+height);Add(x,y+height-c);
                for(int i=1;i<7;i++)v.AddTriangle(n,n+i,n+i+1);
                void Add(float xx,float yy)=>v.AddVert(new Vector3(r.x+xx,r.y+yy),ink,Vector2.zero);
            }
        }
    }
}
