using UnityEngine;
using UnityEngine.UI;
namespace DigDeep
{
    public enum JournalKind { Book, Sheet, Slot, Steel, Button, PaperButton, Primary, Tab }
    public static class JournalUi
    {
        public static readonly Color Ink = new Color32(48,45,39,255), MutedInk = new Color32(113,102,82,255);
        public static readonly Color Paper = new Color32(244,231,201,255), PaperShade = new Color32(229,211,176,255);
        public static readonly Color Steel = new Color32(31,48,48,255), Light = new Color32(255,243,216,255);
        public static readonly Color Amber = new Color32(234,175,71,255), Ochre = new Color32(135,84,29,255);
        public static readonly Color Teal = new Color32(44,108,94,255), Success = new Color32(45,113,68,255), Danger = new Color32(165,61,46,255);
        public static readonly Color DisabledMask = new Color32(91,93,87,255), Selected = new Color32(68,108,112,255);
        static Font titleFont;
        public static Font Heading(Font fallback) => titleFont != null ? titleFont : (titleFont = Resources.Load<Font>("DigDeep/JournalTitle")) ?? fallback;
        public static Image Surface(RectTransform node, JournalKind kind, Color source)
        {
            var image=node.gameObject.AddComponent<JournalImage>();image.Kind=kind;image.color=source;image.raycastTarget=false;return image;
        }
        public static Image Picture(RectTransform node,Color tint,Sprite sprite)
        {var i=node.gameObject.AddComponent<Image>();i.color=tint;i.sprite=sprite;i.raycastTarget=false;return i;}
        public static Color PaperText(Color original)
        {
            if(original.a<.01f)return original;
            if(original==Amber)return Ochre;
            if(original==Ink||original==MutedInk||original==Teal||original==Success||original==Danger||original==Ochre)return original;
            Color result=Ink;
            if(original.r>.8f&&original.g<.7f&&original.b<.7f)result=Danger;
            else if(original.r>.7f&&original.g>.45f&&original.b<.6f)result=Ochre;
            else if(original.g>.6f&&original.b>.6f&&original.r<.6f)result=Teal;
            else if(original.g>.75f&&original.r<.8f&&original.b<.8f)result=Success;
            else if(Mathf.Max(original.r,original.g,original.b)<.85f&&Mathf.Max(original.r,original.g,original.b)>.4f)result=MutedInk;
            result.a=original.a;return result;
        }
        public static void Press(Image image,bool value){if(image is JournalImage j)j.Pressed=value;}
        public static RectTransform Node(Transform parent,string name,Rect r)
        {var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();t.SetParent(parent,false);t.anchorMin=t.anchorMax=t.pivot=new Vector2(0,1);t.anchoredPosition=new Vector2(r.x,-r.y);t.sizeDelta=r.size;return t;}
        public static JournalIcon Icon(Transform parent,string kind,Rect r,Color tint)
        {var g=Node(parent,"Journal icon "+kind,r).gameObject.AddComponent<JournalIcon>();g.Kind=kind;g.color=tint;g.raycastTarget=false;g.SetAllDirty();return g;}
    }
}
