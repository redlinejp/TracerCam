using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TracerCam
{
    // In the shared menu a panel belongs to its own assembly. Exchange only
    // Unity, framework and BepInEx types, never the private editor objects.
    internal sealed class MenuSection
    {
        internal readonly RectTransform Root;
        internal readonly TMP_FontAsset Face;
        internal readonly IDictionary<string,Delegate> Port;
        internal MenuSection(RectTransform root,TMP_FontAsset face,IDictionary<string,Delegate> port)
        {
            Root=root;Face=face;Port=port;
        }
        internal void Bind(Func<bool> dirty,Action save,Action discard,Action reset,Action refresh,Func<string> validate=null)
        {
            Port["Dirty"]=dirty;
            Port["Save"]=save;
            Port["Discard"]=discard;
            Port["Reset"]=reset;
            Port["Refresh"]=refresh;
            if(validate!=null)Port["Validate"]=validate;
        }
        internal void Changed(){((Action)Port["Changed"])();}
        internal void Capture(bool listening){((Action<bool>)Port["Capture"])(listening);}
        internal RectTransform Panel(string id,float x,float y,float w,float h)
        {
            return MenuKit.Panel(Root,id,x,y,w,h);
        }
        internal TMP_Text Text(string text,float x,float y,float w,float h,float size,Color color,
            TextAlignmentOptions alignment=TextAlignmentOptions.Left)
        {
            return MenuKit.Text(Root,Face,text,x,y,w,h,size,color,alignment);
        }
        internal Button Button(string id,string text,float x,float y,float w,float h,Action click,bool primary=false)
        {
            return MenuKit.Button(Root,Face,id,text,x,y,w,h,click,primary);
        }
        internal MenuSection Group(string id,float x,float y,float w,float h)
        {
            return new MenuSection(MenuKit.Node(Root,id,x,y,w,h),Face,Port);
        }
    }

    // Coordinates in the stock content area are scaled together. The 1600 x
    // 974 design leaves a 1600 x 778 work area between navigation and actions.
    internal static class MenuKit
    {
        internal static readonly Color Ink=new Color(.052f,.09f,.125f,1);
        internal static readonly Color Surface=new Color(.086f,.14f,.185f,1);
        internal static readonly Color Control=new Color(.132f,.21f,.272f,1);
        internal static readonly Color Blue=new Color(.045f,.375f,.54f,1);
        internal static readonly Color Accent=new Color(.52f,.88f,1,1);
        internal static readonly Color Muted=new Color(.75f,.84f,.89f,1);
        internal static readonly Color Warning=new Color(1,.81f,.39f,1);
        internal static readonly Color Good=new Color(.56f,.98f,.75f,1);
        internal static RectTransform Node(Transform parent,string id,float x,float y,float w,float h)
        {
            var rt=(RectTransform)new GameObject(id,typeof(RectTransform)).transform;
            rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.up;
            Place(rt,x,y,w,h);
            return rt;
        }
        internal static void Place(RectTransform node,float x,float y,float width,float height)
        {
            node.anchoredPosition=new Vector2(x,-y);
            node.sizeDelta=new Vector2(width,height);
        }
        internal static Image Paint(RectTransform node,Color color,bool intercept=false)
        {
            var image=node.gameObject.AddComponent<Image>();
            image.color=color;image.raycastTarget=intercept;
            return image;
        }
        internal static RectTransform Panel(Transform parent,string id,float x,float y,float width,float height)
        {
            var node=Node(parent,id,x,y,width,height);
            Paint(node,Surface);return node;
        }
        internal static Image Bar(Transform parent,string id,float x,float y,float w,float h,Color shade)
        {
            return Paint(Node(parent,id,x,y,w,h),shade);
        }
        internal static TMP_Text Text(Transform parent,TMP_FontAsset font,string text,float x,float y,float width,float height,
            float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.Left)
        {
            var label=Node(parent,"Label",x,y,width,height).gameObject.AddComponent<TextMeshProUGUI>();
            if(font)label.font=font;
            // The narrow 1280-wide content slot scales to about 63%. Keep
            // normal labels at an 18 px em, with room for long device names.
            size=Mathf.Max(28f,size);
            label.fontSize=size;label.fontSizeMin=27;label.fontSizeMax=size;
            label.enableAutoSizing=true;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.overflowMode=TextOverflowModes.Ellipsis;
            label.alignment=align;label.raycastTarget=false;label.richText=false;
            label.color=color;label.text=text;
            return label;
        }
        internal static Button Button(Transform parent,TMP_FontAsset font,string id,string text,float x,float y,
            float w,float h,Action action,bool primary=false)
        {
            var node=Node(parent,id,x,y,w,h);
            var image=Paint(node,Color.white,true);
            var button=node.gameObject.AddComponent<Button>();
            button.targetGraphic=image;
            Text(node,font,text,5,0,w-10,h,28,Color.white,TextAlignmentOptions.Center);
            Choose(button,primary);
            button.onClick.AddListener(()=>action());
            return button;
        }
        internal static void Choose(Button button,bool selected,bool enabled=true)
        {
            var colors=button.colors;
            colors.normalColor=selected?Blue:Control;
            colors.highlightedColor=selected?new Color(.08f,.44f,.61f,1):new Color(.19f,.325f,.42f,1);
            colors.selectedColor=colors.highlightedColor;
            colors.disabledColor=selected?Control:Surface;
            colors.pressedColor=new Color(.04f,.28f,.39f,1);
            colors.fadeDuration=.07f;
            button.colors=colors;
            button.interactable=enabled;
            Caption(button).color=enabled?Color.white:Muted;
        }
        internal static TMP_Text Caption(Button button){return button.GetComponentInChildren<TMP_Text>(true);}
        internal static Slider Track(Transform parent,string name,float x,float y,float width,Action<GameObject> beforeSlider=null)
        {
            var node=Node(parent,name,x,y,width,48);
            Paint(node,Color.clear,true);
            var track=Node(node,"Track",12,20,width-24,8);Paint(track,Control);
            var fill=Node(track,"Level",0,0,width-24,8);
            fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;
            fill.offsetMin=fill.offsetMax=Vector2.zero;
            Paint(fill,Accent);
            var thumb=Node(track,"Adjust",0,0,22,32);
            thumb.pivot=new Vector2(.5f,.5f);
            var handle=Paint(thumb,Color.white,true);
            if(beforeSlider!=null)beforeSlider(node.gameObject);
            var slider=node.gameObject.AddComponent<Slider>();
            slider.targetGraphic=handle;slider.fillRect=fill;slider.handleRect=thumb;
            return slider;
        }
    }
}
