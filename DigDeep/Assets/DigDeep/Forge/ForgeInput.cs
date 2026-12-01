using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace DigDeep.Forge
{
    [DefaultExecutionOrder(-100)]
    public sealed class ForgeInput : MonoBehaviour
    {
        ForgeScreen screen;TouchControl touch;bool active,dragged;Vector2 origin;string action;
        public void Initialize(ForgeScreen owner)=>screen=owner;
        void Update()
        {
            if(screen==null)return;
            if(touch!=null)
            {
                if(touch.phase.ReadValue()==UnityEngine.InputSystem.TouchPhase.Canceled){Cancel();return;}
                if(!touch.press.isPressed){Up(touch.position.ReadValue());touch=null;}else Move(touch.position.ReadValue());return;
            }
            var device=Touchscreen.current;
            if(device!=null)
            {
                foreach(var t in device.touches)if(t.press.wasPressedThisFrame&&!active){touch=t;Down(t.position.ReadValue());return;}
                foreach(var t in device.touches)if(t.press.isPressed)return;
            }
            var mouse=Mouse.current;if(mouse==null)return;var point=mouse.position.ReadValue();
            float wheel=mouse.scroll.ReadValue().y;
            if(!active&&wheel!=0)screen.Wheel(screen.Local(point),wheel*.35f);
            if(mouse.leftButton.wasPressedThisFrame)Down(point);
            else if(active&&mouse.leftButton.isPressed)Move(point);
            if(active&&mouse.leftButton.wasReleasedThisFrame)Up(point);
        }
        public void Down(Vector2 point)
        {if(active||screen.Busy)return;active=true;dragged=false;origin=screen.Local(point);action=screen.ActionAt(origin);screen.SetPressed(action);screen.BeginScroll(origin);}
        public void Move(Vector2 point)
        {if(!active)return;var local=screen.Local(point);if(Vector2.Distance(local,origin)>10)dragged=true;if(dragged){screen.SetPressed(null);screen.DragScroll(local.y-origin.y);}}
        public void Up(Vector2 point)
        {
            if(!active)return;var id=action;bool execute=!dragged&&id!=null&&id==screen.ActionAt(screen.Local(point));
            active=false;action=null;screen.SetPressed(null);screen.EndScroll();if(execute)screen.Handle(id);
        }
        public void Cancel(){active=false;touch=null;action=null;if(screen!=null){screen.SetPressed(null);screen.EndScroll();}}
        void OnApplicationFocus(bool value){if(!value)Cancel();}
        void OnApplicationPause(bool value){if(value)Cancel();}
        void OnDisable()=>Cancel();
    }
}
