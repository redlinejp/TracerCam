using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using System.Linq;
using Rewired;
using UnityEngine;

namespace TracerCam
{
    internal struct Shortcut
    {
        internal KeyboardShortcut Keyboard;
        internal ControllerButton Button, Alternate;
        internal ControllerButton Device(int slot){return slot==1?Button:Alternate;}
        internal void SetDevice(int slot,ControllerButton value)
        {
            if(slot==1)Button=value;
            else Alternate=value;
        }
        internal bool Same(Shortcut other)
        {
            return Keyboard.Equals(other.Keyboard) &&
                ControllerButton.Same(Button,other.Button) && ControllerButton.Same(Alternate,other.Alternate);
        }
    }

    internal sealed partial class FlightShortcuts
    {
        private readonly ConfigFile file;
        internal Func<KeyboardShortcut,ControllerButton,string> Reserved {get;set;}
        internal Func<int,string> Hint {get;set;}
        internal string Description(int i){return Hint==null?Also[i]:Hint(i);}
        internal const string Primary="Controller buttons",Secondary="Controller buttons 2";
        private readonly ConfigEntry<KeyboardShortcut>[] keys=new ConfigEntry<KeyboardShortcut>[Count];
        private readonly ConfigEntry<string>[,] buttons=new ConfigEntry<string>[Count,2];
        private readonly ControllerButton[,] devices=new ControllerButton[Count,2];
        private readonly Chord[] chords=new Chord[Count];
        internal static readonly KeyCode[] Modifiers={KeyCode.LeftControl,KeyCode.RightControl,KeyCode.LeftShift,
            KeyCode.RightShift,KeyCode.LeftAlt,KeyCode.RightAlt,KeyCode.LeftCommand,KeyCode.RightCommand};

        // BepInEx's menu shortcut test also rejects held flight keys and stick
        // buttons. Match the chord's modifiers precisely, leaving unrelated
        // steering and fire inputs alone. Cache the key list outside Update.
        private struct Chord
        {
            private readonly KeyCode main;
            private readonly KeyCode[] additional;
            private readonly int required;
            internal Chord(KeyboardShortcut key)
            {
                main=key.MainKey;
                additional=key.Modifiers.ToArray();
                required=0;
                for(int i=0;i<Modifiers.Length;i++)
                    if(main==Modifiers[i] || Array.IndexOf(additional,Modifiers[i])>=0)required|=1<<i;
            }
            internal bool Active(IInputSystem input,bool held)
            {
                if(main==KeyCode.None || !(held?input.GetKey(main):input.GetKeyDown(main)))return false;
                for(int i=0;i<additional.Length;i++)if(!input.GetKey(additional[i]))return false;
                if(held)return true;
                for(int i=0;i<Modifiers.Length;i++)
                    if((required & (1<<i))==0 && input.GetKey(Modifiers[i]))return false;
                return true;
            }
        }
        private readonly bool[] down=new bool[Count],held=new bool[Count];
        private int lastSample=-1;
        private bool suspended;

        // A seed supplies initial values only. ConfigFile.Bind always gives a
        // player's saved entry (including an explicit clear) priority over it.
        internal FlightShortcuts(ConfigFile config,Func<int,Shortcut> seed=null)
        {
            file=config;
            bool auto=file.SaveOnConfigSet;
            file.SaveOnConfigSet=false;
            try{
                for(int i=0;i<Count;i++){
                    int row=i;
                    var initial=seed==null?new Shortcut{Keyboard=Default(i)}:seed(i);
                    var key=file.Bind("Controls",Names[i],initial.Keyboard,Titles[i]+". Set under Controls.");
                    keys[i]=key;
                    chords[i]=new Chord(key.Value);
                    key.SettingChanged+=delegate{chords[row]=new Chord(key.Value);};
                    for(int j=0;j<2;j++){
                        int column=j;
                        var existing=initial.Device(j+1);
                        var item=file.Bind(j==0?Primary:Secondary,Names[i],existing==null?"":existing.Save(),
                            "Assign a gamepad or joystick button under Controls.");
                        buttons[i,j]=item;
                        devices[i,j]=ControllerButton.Read(item.Value);
                        item.SettingChanged+=delegate{devices[row,column]=ControllerButton.Read(item.Value);};
                    }
                }
            }
            finally{file.SaveOnConfigSet=auto;}
        }
        internal Shortcut[] Snapshot()
        {
            var snapshot=new Shortcut[Count];
            for(int i=0;i<Count;i++)
                snapshot[i]=new Shortcut{Keyboard=keys[i].Value,Button=devices[i,0],Alternate=devices[i,1]};
            return snapshot;
        }
        private void Apply(Shortcut[] changes)
        {
            for(int i=0;i<Count;i++){
                keys[i].Value=changes[i].Keyboard;
                for(int j=0;j<2;j++){
                    var device=changes[i].Device(j+1);
                    buttons[i,j].Value=device==null?"":device.Save();
                }
            }
        }
        internal void Save(Shortcut[] changes)
        {
            if(changes==null || changes.Length!=Count)throw new ArgumentException("Incomplete shortcut list");
            var before=Snapshot();
            bool auto=file.SaveOnConfigSet;
            file.SaveOnConfigSet=false;
            try{Apply(changes);file.Save();}
            catch{Apply(before);throw;}
            finally{file.SaveOnConfigSet=auto;}
        }

        // Sample once. Multiple alternatives on the same frame are one press.
        // A held chord must start in flight to resume a camera hold.
        internal void Sample(bool active,int frame)
        {
            if(!active){
                Array.Clear(down,0,Count); Array.Clear(held,0,Count);
                suspended=true; lastSample=frame; return;
            }
            if(lastSample==frame)return;
            lastSample=frame;
            var player=GameManager.playerInput;
            var input=UnityInput.Current;
            IList<Joystick> sticks=ReInput.isReady && player!=null ? player.controllers.Joysticks:null;
            for(int i=0;i<Count;i++){
                var key=chords[i];
                bool press=key.Active(input,false);
                bool continuous=Continuous(i);
                bool level=continuous && key.Active(input,true);
                for(int j=0;j<2;j++){
                    var device=devices[i,j];
                    if(device==null)continue;
                    var stick=device.Assigned(sticks);
                    if(stick==null)continue;
                    press|=stick.GetButtonDownById(device.Element);
                    if(continuous)level|=stick.GetButtonById(device.Element);
                }
                down[i]=!suspended && press;
                held[i]=level && (held[i] || down[i]);
            }
            suspended=false;
        }
        internal bool Pressed(Command command){return down[(int)command];}
        internal bool Held(Command command){return held[(int)command];}
    }
}
