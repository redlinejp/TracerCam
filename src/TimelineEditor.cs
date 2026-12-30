using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TracerCam
{
    // This is a rehearsal of an Auto sequence. The scrubber and playback clock
    // live in the menu, never in the camera director or the player's flight.
    internal sealed partial class CameraOptions
    {
        const int Timeline=3;
        static readonly int[] flags={TargetShot,Launch,FlightShot,ImpactShot};
        static readonly string[] sceneNames={"Target","Launch","Flight","Impact"};
        static readonly float[] travels={1.2f,8,14};
        static readonly int[] triggers={Guns,Missiles,Bombs};
        static readonly Color[] tints={MenuKit.Good,MenuKit.Accent,new Color(.63f,.69f,1),MenuKit.Warning};
        readonly Button[] clips=new Button[4],switches=new Button[4],examples=new Button[3];
        readonly TMP_Text[] lengths=new TMP_Text[4];
        readonly RectTransform[] segments=new RectTransform[4];
        readonly float[] starts=new float[4],ends=new float[4];
        MenuSection previewPanel,boardPanel;
        TMP_Text phaseTitle,timecode,inspector,sceneHelp,adjustTitle,adjustValue,variantTitle,hint;
        Button transport,variant,less,more,autoButton;
        Slider scrub;
        ShotBoard board;
        RectTransform cursor;
        int focus=1,example=1;
        float clock,endTime,hitAt,playedAt;
        bool running;

        void OpenTimeline()
        {
            group=Timeline;onLanding=false;
            Refresh();
            clips[focus].Select();
        }
        void BuildTimeline()
        {
            var s=boardPanel=section.Group("Shot editor",28,0,734,778);
            s.Panel("Shot preview",0,0,734,778);
            s.Text("Sequence preview",24,12,394,56,30,MenuKit.Accent);
            transport=s.Button("TC Play","Play sequence",446,14,264,55,()=>{
                running=!running;
                if(running && (clock>=endTime || clock==starts[focus]))clock=0;
                playedAt=Time.unscaledTime-clock;
                ShowFrame();
            });
            board=MenuKit.Node(s.Root,"Storyboard",24,82,686,290).gameObject.AddComponent<ShotBoard>();
            board.raycastTarget=false;
            phaseTitle=s.Text("",24,380,390,54,30,Color.white);
            timecode=s.Text("",418,380,292,54,28,MenuKit.Muted,TextAlignmentOptions.Right);
            MenuKit.Bar(s.Root,"Cuts",36,446,662,28,MenuKit.Ink);
            for(int i=0;i<4;i++)segments[i]=MenuKit.Bar(s.Root,sceneNames[i]+" clip",36,446,0,28,tints[i]).rectTransform;
            cursor=MenuKit.Bar(s.Root,"Current time",36,439,4,42,Color.white).rectTransform;
            scrub=MenuKit.Track(s.Root,"TC Scrub",24,482,686);
            // Clicking a colored clip seeks just like dragging the handle.
            MenuKit.Paint(MenuKit.Node(scrub.transform,"Seek",0,-44,686,49),Color.clear,true);
            scrub.minValue=0;scrub.maxValue=1;
            scrub.onValueChanged.AddListener(t=>{running=false;clock=t*endTime;ShowFrame();});
            s.Text("Choose a sample weapon",24,546,674,48,28,MenuKit.Accent);
            string[] names={"Shell  1.2 s","Missile  8 s","Bomb  14 s"};
            for(int i=0;i<3;i++){
                int n=i;
                examples[i]=s.Button("TC Sample "+i,names[i],24+232*i,600,222,56,()=>{
                    example=n;RefreshTimeline();
                });
            }
            hint=s.Text("",24,676,686,84,28,MenuKit.Muted);

            var p=groups[Timeline];
            p.Text("Scenes in Auto",0,0,362,56,30,MenuKit.Accent);
            autoButton=p.Button("TC Auto inset","Start Auto in a window",374,0,370,54,()=>{
                draft[StartMode]=Director.Mode.Auto;draft[Inset]=true;Edit();
            });
            for(int i=0;i<4;i++){
                int n=i,y=68+72*i;
                MenuKit.Bar(p.Root,"Clip "+i,0,y,8,56,tints[i]);
                clips[i]=p.Button("TC Clip "+i,sceneNames[i],18,y,170,56,()=>{
                    focus=n;RefreshTimeline();
                });
                lengths[i]=p.Text("",199,y,420,56,28,MenuKit.Muted);
                switches[i]=p.Button("TC Scene "+i,"",631,y,113,56,()=>{
                    focus=n;int key=flags[n];
                    draft[key]=!SceneEnabled(n);
                    if(n==0 && IsOn(key) && ValueAt(TargetSeconds)==0)draft[TargetSeconds]=entries[TargetSeconds].DefaultValue;
                    if(n==3 && IsOn(key) && ValueAt(Lead)==0 && ValueAt(After)==0){
                        draft[Lead]=entries[Lead].DefaultValue;
                        draft[After]=entries[After].DefaultValue;
                    }
                    Edit();
                });
            }
            MenuKit.Bar(p.Root,"Inspector divider",0,362,744,2,MenuKit.Control);
            inspector=p.Text("",0,370,744,53,29,MenuKit.Accent);
            sceneHelp=p.Text("",0,424,744,78,28,MenuKit.Muted);
            adjustTitle=p.Text("",0,514,302,60,28,Color.white);
            less=p.Button("TC Shorter","-",324,514,92,60,()=>Nudge(-1));
            adjustValue=p.Text("",424,514,214,60,28,Color.white,TextAlignmentOptions.Center);
            more=p.Button("TC Longer","+",652,514,92,60,()=>Nudge(1));
            variantTitle=p.Text("",0,592,398,60,28,Color.white);
            variant=p.Button("TC Option","",408,592,336,60,()=>{
                if(focus==0)draft[Pod]=!IsOn(Pod);
                else if(focus==1)draft[Side]=(ReleaseSide)(((int)(ReleaseSide)draft[Side]+1)%3);
                else if(focus==2)draft[Angle]=(Director.Angle)(((int)(Director.Angle)draft[Angle]+1)%3);
                else{group=2;Refresh();sliders[Lead].Select();return;}
                Edit();
            });
        }
        bool SceneEnabled(int i)
        {
            if(!IsOn(flags[i]))return false;
            if(i==0)return ValueAt(TargetSeconds)>0;
            if(i==3)return ValueAt(Lead)>0 || ValueAt(After)>0;
            return true;
        }
        int DurationIndex {get{return focus==0?TargetSeconds:focus==1?Preview:After;}}
        void Nudge(int direction)
        {
            int key=DurationIndex;
            var slider=sliders[key];
            slider.value=ValueAt(key)+(focus==1?.05f:.25f)*direction;
        }
        string SecondsText(int index){return ValueAt(index).ToString("0.##")+" s";}
        void RefreshTimeline()
        {
            running=false;
            bool auto=(Director.Mode)draft[StartMode]==Director.Mode.Auto && IsOn(Inset);
            autoButton.gameObject.SetActive(!auto);
            bool armed=IsOn(triggers[example]);
            bool target=SceneEnabled(0);
            bool look=armed && SceneEnabled(1),flight=armed && SceneEnabled(2),hit=armed && SceneEnabled(3);
            float travel=travels[example];
            var plan=ShotPlan.For(travel,look,flight,hit,ValueAt(Preview),ValueAt(Lead));
            starts[0]=0;
            ends[0]=starts[1]=target?ValueAt(TargetSeconds):0;
            hitAt=starts[1]+travel;
            ends[1]=starts[2]=starts[1]+plan.releaseEnd;
            starts[3]=starts[1]+plan.approachAt;
            ends[2]=flight?starts[3]:starts[2];
            ends[3]=hit?hitAt+ValueAt(After):starts[3];
            endTime=0;
            for(int i=0;i<4;i++)if(ends[i]>starts[i])endTime=ends[i];
            for(int i=0;i<4;i++){
                MenuKit.Choose(clips[i],focus==i);
                bool on=SceneEnabled(i);
                MenuKit.Choose(switches[i],on);
                MenuKit.Caption(switches[i]).text=on?"On":"Off";
                bool visible=ends[i]>starts[i];
                segments[i].gameObject.SetActive(visible);
                if(visible)MenuKit.Place(segments[i],36+662*starts[i]/endTime,446,
                    Mathf.Max(1,662*(ends[i]-starts[i])/endTime-2),28);
            }
            for(int i=0;i<3;i++)MenuKit.Choose(examples[i],example==i);
            lengths[0].text=target?SecondsText(TargetSeconds)+" on selection":"On selection";
            lengths[1].text="Up to "+SecondsText(Preview);
            lengths[2].text="Follow weapon";
            lengths[3].text=SecondsText(Lead)+" before · "+SecondsText(After)+" after";
            inspector.text=focus==0?"Targeting camera":focus==1?"Look back at aircraft":focus==2?"Follow the weapon":"Watch the impact";
            inspector.color=tints[focus];
            sceneHelp.text=focus==0?"See each target as you select it.\nFiring starts the weapon sequence.":
                focus==1?"Look back at your aircraft. Auto uses the\nside the weapon launched from.":
                focus==2?"Follow the weapon until it nears impact.\nShort flights may skip this scene.":
                "See where the weapon lands, even if it misses.";
            bool timed=focus!=2;
            less.gameObject.SetActive(timed);more.gameObject.SetActive(timed);
            adjustValue.gameObject.SetActive(timed);
            adjustTitle.text=focus==0?"Preview time":focus==1?"Launch view duration":focus==2?"Time in sample":"After impact";
            adjustValue.text=SecondsText(DurationIndex);
            if(timed){
                var range=sliders[DurationIndex];
                MenuKit.Choose(less,false,ValueAt(DurationIndex)>range.minValue+.001f);
                MenuKit.Choose(more,false,ValueAt(DurationIndex)<range.maxValue-.001f);
            }else{
                adjustValue.gameObject.SetActive(true);
                adjustValue.text=(ends[2]-starts[2]).ToString("0.##")+" s";
            }
            variantTitle.text=focus==0?"Cockpit target preview":focus==1?"Launch camera side":focus==2?"Weapon camera angle":"Before impact";
            MenuKit.Caption(variant).text=focus==0?Value(Pod):focus==1?Value(Side):focus==2?Value(Angle):"Edit timing";
            bool any=endTime>0;
            hint.text=!auto?"This sequence needs Auto in a window.\nChoose Start Auto in a window to set it up.":
                !armed?"This weapon is off in Events.\nTurn it on there to preview its shots.":
                !any?"No scenes to play. Turn on a scene\nor increase its time to preview it.":
                "Choose a scene to edit. Drag the slider\nto preview a different moment.";
            MenuKit.Choose(transport,false,any);
            scrub.interactable=any;
            cursor.gameObject.SetActive(any);
            clock=ends[focus]>starts[focus]?starts[focus]:0;
            ShowFrame();
        }
        void TickTimeline()
        {
            if(!running)return;
            clock=Mathf.Min(endTime,Time.unscaledTime-playedAt);
            if(clock>=endTime)running=false;
            ShowFrame();
        }
        void ShowFrame()
        {
            float fraction=endTime>0?clock/endTime:0;
            scrub.SetValueWithoutNotify(fraction);
            MenuKit.Place(cursor,34+662*fraction,439,4,42);
            MenuKit.Caption(transport).text=running?"Pause":clock>=endTime && endTime>0?"Replay":"Play sequence";
            int active=-1;
            for(int i=0;i<4;i++)if(ends[i]>starts[i] && clock>=starts[i] &&
                (clock<ends[i] || (clock==endTime && ends[i]==endTime)))active=i;
            phaseTitle.text=active<0?"Window closed":active==0?"Target selected":active==1?"Launch":active==2?"In flight":clock<hitAt?"Approach":"Impact";
            phaseTitle.color=active>=0?tints[active]:MenuKit.Muted;
            timecode.text=clock.ToString("0.0")+" / "+endTime.ToString("0.0")+" s";
            float t=active<0?0:Mathf.InverseLerp(starts[active],ends[active],clock);
            board.Show(active,t,clock-hitAt,example,(ReleaseSide)draft[Side],(Director.Angle)draft[Angle]);
        }
    }
}
