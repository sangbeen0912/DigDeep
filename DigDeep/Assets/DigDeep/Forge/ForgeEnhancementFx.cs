using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Forge
{
    // Reusable UI mesh and two labels. The sword's pose is never animated.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ForgeEnhancementFx : MaskableGraphic
    {
        public const float Duration=1.15f;
        const float Reveal=.16f;
        Graphic sword;
        Color swordColor,tint;
        Text title,detail;
        SwordEnhancementResult result;
        float started,elapsed;
        bool playing;
        public void Initialize(Graphic target,Font font)
        {
            raycastTarget=false;sword=target;swordColor=target.color;
            title=MakeLabel("Result title",new Rect(25,315,430,58),font,38);
            detail=MakeLabel("Result change",new Rect(35,502,410,38),font,25);
            gameObject.SetActive(false);
        }
        Text MakeLabel(string label,Rect area,Font font,int size)
        {
            var rt=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(transform,false);rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
            rt.anchoredPosition=new Vector2(area.x,-area.y);rt.sizeDelta=area.size;
            var text=rt.gameObject.AddComponent<Text>();text.font=font;text.fontSize=size;
            text.fontStyle=FontStyle.Bold;text.alignment=TextAnchor.MiddleCenter;
            text.raycastTarget=false;text.horizontalOverflow=HorizontalWrapMode.Overflow;
            var outline=rt.gameObject.AddComponent<Outline>();outline.effectColor=new Color(0,0,0,.95f);
            outline.effectDistance=new Vector2(2,-2);return text;
        }
        public void Play(SwordEnhancementResult value)
        {
            result=value;started=Time.unscaledTime;playing=true;gameObject.SetActive(true);
            bool success=value.outcome==EnhancementOutcome.Success;
            tint=value.protectedResult?new Color32(92,231,243,255):success?new Color32(255,211,92,255):
                value.outcome==EnhancementOutcome.Destroy?new Color32(255,83,74,255):
                value.outcome==EnhancementOutcome.Damage?new Color32(255,155,65,255):new Color32(174,194,210,255);
            title.text=value.protectedResult?"보호 성공!":success?(value.after-value.before>1?"대성공!":"강화 성공!"):
                value.outcome==EnhancementOutcome.Destroy?"검 파괴!":value.outcome==EnhancementOutcome.Damage?"강화 손상!":"강화 실패";
            detail.text=value.protectedResult?"스크롤 발동 · +"+value.after+" 유지":
                value.outcome==EnhancementOutcome.Maintain?"단계 유지 · +"+value.after:
                "+"+value.before+" → +"+value.after;
            Render(0);
        }
        void Update(){if(playing)Render(Time.unscaledTime-started);}
        // Explicit time also lets editor verification inspect every result without spending currency.
        public void Render(float age)
        {
            elapsed=Mathf.Max(0,age);
            if(elapsed>=Duration){Stop();return;}
            float t=Mathf.Max(0,elapsed-Reveal),fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,Duration,elapsed));
            bool revealed=elapsed>=Reveal;
            title.enabled=detail.enabled=revealed;
            title.color=new Color(tint.r,tint.g,tint.b,fade);detail.color=new Color(1,1,1,fade);
            // Only the result text settles into place; the weapon stays anchored at the exact same pose.
            float settle=1-Mathf.Clamp01(t/.18f);settle*=settle;
            title.rectTransform.anchoredPosition=new Vector2(25,-315-10*settle);
            float flash=revealed?Mathf.Pow(1-Mathf.Clamp01(t/.35f),2):0;
            sword.color=Color.Lerp(swordColor,tint,flash*.65f);
            if(revealed&&result.outcome==EnhancementOutcome.Destroy&&!result.protectedResult)
                sword.color=new Color(.5f,.3f,.3f,Mathf.Lerp(.12f,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,.85f,t))));
            SetVerticesDirty();
        }
        void Stop()
        {
            playing=false;if(sword!=null)sword.color=swordColor;
            gameObject.SetActive(false);
        }
        protected override void OnDisable(){base.OnDisable();playing=false;if(sword!=null)sword.color=swordColor;}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(result==null)return;
            float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,Duration,elapsed));
            Quad(vh,new Vector2(0,0),new Vector2(480,854),new Color(.025f,.035f,.055f,.46f*fade));
            var center=new Vector2(240,427);
            if(elapsed<Reveal)
            {
                Ring(vh,center,74-32*elapsed/Reveal,2,new Color(.85f,.93f,1,.65f));return;
            }
            float t=elapsed-Reveal,p=Mathf.Clamp01(t/.55f),burst=Mathf.Pow(1-p,2);
            bool success=result.outcome==EnhancementOutcome.Success,protect=result.protectedResult;
            Color ink=tint;ink.a=fade*(.75f*burst+.15f);
            // A broad, fast ring reads as an impact; protection gets a second enclosing ring.
            Ring(vh,center,54+92*p,Mathf.Lerp(9,2,p),ink);
            if(success||protect)Ring(vh,center,44+74*p,2,ink);
            if(!success&&!protect)
            {
                // Failure is a visible X, with a distinct title for maintain, damage and destruction.
                Color cross=tint;cross.a=.8f*fade*(1-Mathf.Clamp01(t/.8f));
                Beam(vh,center+new Vector2(-24,-24),center+new Vector2(24,24),5,cross);
                Beam(vh,center+new Vector2(-24,24),center+new Vector2(24,-24),5,cross);
            }
            int count=success?16:protect?12:10;
            for(int i=0;i<count;i++)
            {
                float angle=(i*360f/count+11)*Mathf.Deg2Rad;
                var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float distance=success?48+100*p:protect?82+24*p:40+70*p;
                var start=center+direction*distance;
                if(!success&&!protect)start.y+=65*p*p;
                Color spark=tint;spark.a=fade*(1-p);
                Beam(vh,start,start+direction*(success?18*(1-p)+4:7),i%3==0?4:2,spark);
            }
            if(burst>0)
            {
                Color flash=tint;flash.a=burst*.75f;
                Beam(vh,center-new Vector2(165*burst,0),center+new Vector2(165*burst,0),3,flash);
            }
        }
        static void Quad(VertexHelper vh,Vector2 top,Vector2 size,Color color)
        {
            int n=vh.currentVertCount;
            Add(vh,top,color);Add(vh,top+new Vector2(size.x,0),color);
            Add(vh,top+size,color);Add(vh,top+new Vector2(0,size.y),color);
            vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
        }
        static void Add(VertexHelper vh,Vector2 p,Color color)=>vh.AddVert(new Vector3(p.x,-p.y,0),color,Vector2.zero);
        static void Beam(VertexHelper vh,Vector2 from,Vector2 to,float width,Color color)
        {
            var d=(to-from).normalized;var normal=new Vector2(-d.y,d.x)*width*.5f;int n=vh.currentVertCount;
            Add(vh,from-normal,color);Add(vh,from+normal,color);Add(vh,to+normal,color);Add(vh,to-normal,color);
            vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
        }
        static void Ring(VertexHelper vh,Vector2 center,float radius,float width,Color color)
        {
            const int segments=48;
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2/segments,b=(i+1)*Mathf.PI*2/segments;
                var da=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var db=new Vector2(Mathf.Cos(b),Mathf.Sin(b));int n=vh.currentVertCount;
                Add(vh,center+da*radius,color);Add(vh,center+da*(radius+width),color);
                Add(vh,center+db*(radius+width),color);Add(vh,center+db*radius,color);
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
        }
    }
}
