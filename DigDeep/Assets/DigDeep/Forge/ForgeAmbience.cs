using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Forge
{
    // Six tiny reusable embers, drawn under the controls. No particles or textures per frame.
    public sealed class ForgeAmbience : MonoBehaviour
    {
        readonly Image[] embers=new Image[6];
        public void Initialize(RectTransform parent)
        {
            for(int i=0;i<embers.Length;i++)
            {
                var image=new GameObject("Forge ember "+i,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                image.rectTransform.SetParent(parent,false);image.rectTransform.anchorMin=image.rectTransform.anchorMax=new Vector2(0,1);
                image.rectTransform.sizeDelta=Vector2.one*(i%2==0?2:3);image.raycastTarget=false;image.color=Color.clear;embers[i]=image;
            }
        }
        void LateUpdate()
        {
            for(int i=0;i<embers.Length;i++)
            {
                if(embers[i]==null)continue;float t=Mathf.Repeat(Time.unscaledTime*.34f+i*.167f,1);
                embers[i].rectTransform.anchoredPosition=new Vector2(182+i*23+Mathf.Sin(t*5+i)*5,-(457-t*78));
                embers[i].color=new Color(1,.58f+.06f*(i%3),.16f,Mathf.Sin(t*Mathf.PI)*.58f);
            }
        }
    }
}
