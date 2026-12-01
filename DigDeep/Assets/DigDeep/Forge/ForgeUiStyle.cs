using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Forge
{
    public static class ForgeUiStyle
    {
        // Match DigDeep's existing metal/gold skins and compensate for texture downscaling.
        public static void Slice(Image image,Sprite skin,float referenceHeight=56)
        {
            if(skin==null)return;
            image.sprite=skin;image.type=Image.Type.Sliced;
            image.pixelsPerUnitMultiplier=skin.rect.height/referenceHeight*100f/skin.pixelsPerUnit;
            image.color=Color.white;
        }
    }
}
