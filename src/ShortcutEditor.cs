using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using Rewired;
using UnityEngine;

namespace TracerCam
{
    // A page-local draft. Neither capture nor Revert writes into a controller map.
    internal sealed class ShortcutEditor
    {
        private static KeyCode[] Modifiers{get{return FlightShortcuts.Modifiers;}}
        private readonly FlightShortcuts live;
        private Shortcut[] saved;
        internal Shortcut[] Items {get;private set;}
        internal string Status {get;private set;}
        internal bool Warning {get;private set;}
        internal int Listening {get;private set;}
        internal int Column {get;private set;}
        private int started;
        private float deadline;
        private KeyCode pending;
        internal bool Dirty
        {
            get{
                for(int i=0;i<Items.Length;i++)if(!Items[i].Same(saved[i]))return true;
                return false;
            }
        }
        internal ShortcutEditor(FlightShortcuts source)
        {
            live=source;
            Revert();
        }
        private void End(string text,bool issue=false)
        {
            Listening=-1;
            Status=text;
            Warning=issue;
            pending=KeyCode.None;
        }
        internal void Revert()
        {
            Items=live.Snapshot();
            saved=(Shortcut[])Items.Clone();
            End("Choose a slot, then press a key, mouse button or controller button.");
            // Two independent setups can be installed together later. Show a
            // collision without deleting either player's saved assignment.
            for(int i=0;i<Items.Length;i++){
                if(live.Description(i)==null)continue;
                for(int j=0;j<3;j++){
                    if(!Conflict(i,j,Items[i]))continue;
                    End(FlightShortcuts.Titles[i]+" / "+(j==0?"Key":"Button "+j)+". "+Status,true);
                    return;
                }
            }
        }
        internal void Defaults()
        {
            for(int i=0;i<Items.Length;i++)
                if(live.Description(i)!=null)Items[i]=new Shortcut{Keyboard=FlightShortcuts.Default(i)};
            End("Defaults selected for this page. Save to apply.");
        }
        internal void Save()
        {
            if(Listening>=0 || !Dirty)return;
            // The other page can save its own draft while these changes are pending.
            var now=live.Snapshot();
            for(int i=0;i<Items.Length;i++){
                if(!now[i].Same(saved[i])){
                    End("Controls changed elsewhere. Revert to load the current bindings.",true);return;
                }
                if(live.Description(i)==null)continue;
                for(int col=0;col<3;col++){
                    bool changed=col==0?!SameChord(saved[i].Keyboard,Items[i].Keyboard):
                        !ControllerButton.Same(saved[i].Device(col),Items[i].Device(col));
                    if(changed && Conflict(i,col,Items[i]))return;
                }
            }
            live.Save(Items);
            saved=(Shortcut[])Items.Clone();
            End("Controls saved. The game’s own bindings are unchanged.");
        }
        internal void Clear(int index,int column)
        {
            if(column!=0)Items[index].SetDevice(column,null);
            else Items[index].Keyboard=KeyboardShortcut.Empty;
            End("Cleared "+FlightShortcuts.Titles[index]+". Save to apply.");
        }
        internal void Cancel(){End("Capture cancelled. Your previous binding is intact.");}

        internal void Begin(int index,int column,int frame,float time)
        {
            Listening=index; Column=column; pending=KeyCode.None;
            Warning=false; started=frame; deadline=time+12;
            Status=(column!=0?"Press a gamepad or joystick button.":"Press a key or mouse button. Release a modifier to use it alone.")+
                "   Esc cancels. Capture ends after 12 seconds.";
        }
        internal static string Caption(KeyboardShortcut key)
        {
            if(key.MainKey==KeyCode.None)return "Unbound";
            string name=key.MainKey.ToString();
            if(key.MainKey>=KeyCode.Mouse0 && key.MainKey<=KeyCode.Mouse6)
                name="Mouse "+((int)key.MainKey-(int)KeyCode.Mouse0+1);
            string chord="";
            foreach(var k in key.Modifiers)chord+=ModifierName(k)+" + ";
            return chord+(Modifier(key.MainKey)?ModifierName(key.MainKey):name.Replace("Alpha",""));
        }
        private static string ModifierName(KeyCode k)
        {
            return k.ToString().Replace("Control","Ctrl").Replace("Left","L ").Replace("Right","R ");
        }
        private static bool Modifier(KeyCode k){return Array.IndexOf(Modifiers,k)>=0;}
        private bool ReadKeys(IInputSystem input,out KeyboardShortcut keys)
        {
            keys=KeyboardShortcut.Empty;
            foreach(var k in Modifiers)if(input.GetKeyDown(k))pending=k;
            if(input.anyKeyDown){
                foreach(var k in input.SupportedKeyCodes){
                    if(k==KeyCode.None || k==KeyCode.Escape || (int)k>(int)KeyCode.Mouse6 ||
                        Modifier(k) || !input.GetKeyDown(k))continue;
                    keys=new KeyboardShortcut(k,Modifiers.Where(x=>input.GetKey(x)).ToArray()); return true;
                }
            }
            if(pending==KeyCode.None || !input.GetKeyUp(pending))return false;
            keys=new KeyboardShortcut(pending,Modifiers.Where(x=>x!=pending && input.GetKey(x)).ToArray());
            return true;
        }
        internal void Poll(int frame,float time)
        {
            if(Listening<0 || frame<=started)return;
            var input=UnityInput.Current;
            if(time>=deadline || input.GetKeyDown(KeyCode.Escape)){Cancel();return;}
            string warning=null;
            var candidate=Items[Listening];
            if(Column!=0)
            {
                if(!ReInput.isReady)return;
                var device=ControllerButton.Capture(ReInput.controllers.Joysticks,out warning);
                if(warning!=null){End(warning,true);return;}
                if(device==null)return;
                candidate.SetDevice(Column,device);
            }
            else if(!ReadKeys(input,out candidate.Keyboard))return;
            if(Conflict(Listening,Column,candidate))return;
            string command=FlightShortcuts.Titles[Listening];
            try{
                string name=NativeUse(candidate,Column);
                if(name!=null)warning="Also bound in Nuclear Option to "+name+". Both actions can run. Choose another input or save to keep it.";
            }
            catch(InvalidOperationException){
                warning="Check your device assignment in Nuclear Option > Controls before flying.";
            }
            catch(Exception){
                warning="The native controls are unavailable. Check for conflicts before saving.";
            }
            Items[Listening]=candidate;
            End(warning ?? command+" set. Save controls to apply.",warning!=null);
        }

        private bool Conflict(int row,int column,Shortcut candidate)
        {
            var button=column==0?null:candidate.Device(column);
            var key=column==0?candidate.Keyboard:KeyboardShortcut.Empty;
            if(key.MainKey==KeyCode.None && button==null)return false;
            for(int i=0;i<Items.Length;i++){
                if(live.Description(i)==null)continue;
                bool duplicate=column==0 ? i!=row && SameChord(key,Items[i].Keyboard) :
                    ((i!=row || column!=1) && button.Conflicts(Items[i].Button)) ||
                    ((i!=row || column!=2) && button.Conflicts(Items[i].Alternate));
                if(!duplicate)continue;
                End("Already assigned to "+FlightShortcuts.Titles[i]+". Clear that slot first.",true);
                return true;
            }
            string other=live.Reserved==null?null:live.Reserved(key,button);
            if(string.IsNullOrEmpty(other))return false;
            End("Already used by "+other+". Clear that slot or choose another input.",true);
            return true;
        }

        internal static bool SameChord(KeyboardShortcut left,KeyboardShortcut right)
        {
            return left.MainKey==right.MainKey && !left.Modifiers.Except(right.Modifiers).Any() &&
                !right.Modifiers.Except(left.Modifiers).Any();
        }

        // Look through the player's own maps, including flight maps disabled by Options.
        // The editor has no authority to unbind, replace or persist native actions.
        private static string NativeUse(Shortcut item,int column)
        {
            var player=GameManager.playerInput;
            if(!ReInput.isReady || player==null)throw new InvalidOperationException();
            bool stick=column!=0;
            var key=item.Keyboard.MainKey;
            bool mouse=key>=KeyCode.Mouse0 && key<=KeyCode.Mouse6;
            var type=stick?ControllerType.Joystick:mouse?ControllerType.Mouse:ControllerType.Keyboard;
            var device=stick ? item.Device(column).Assigned(player.controllers.Joysticks) : null;
            if(stick && device==null)throw new InvalidOperationException("Controller is not assigned to this pilot.");
            foreach(var map in player.controllers.maps.GetAllMaps()){
                if(map.controllerType!=type || (stick && map.controllerId!=device.id))continue;
                foreach(var control in map.ElementMaps){
                    if(!control.enabled || control.elementType!=ControllerElementType.Button)continue;
                    bool match=stick?control.elementIdentifierId==item.Device(column).Element:
                        mouse?control.elementIndex==(int)key-(int)KeyCode.Mouse0:control.keyCode==key;
                    if(!match)continue;
                    var action=ReInput.mapping.GetAction(control.actionId);
                    if(action!=null)return action.name;
                }
            }
            return null;
        }
    }
}
