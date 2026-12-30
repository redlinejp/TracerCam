using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TracerCam
{
    internal sealed partial class CameraOptions
    {
        int sample,screenWidth,screenHeight;
        RectTransform viewport,windowBox,cutLine,leadBar,tailBar;
        readonly Button[] samples=new Button[3];
        TMP_Text sizeText,timingStart,timingEnd,shotTitle;
        Button play;
        RectTransform playhead;
        float started,duration,impact;
        bool playing;
        string sampleTitle;
        void BuildPreview()
        {
            var s=previewPanel=section.Group("Preview pane",0,0,1600,778);
            s.Panel("Camera preview",28,0,734,778);
            s.Text("Screen preview",52,10,314,56,29,MenuKit.Accent);
            sizeText=s.Text("",368,10,370,56,24,MenuKit.Muted,TextAlignmentOptions.Right);
            viewport=MenuKit.Node(s.Root,"Screen area",52,70,686,400);
            MenuKit.Paint(viewport,MenuKit.Ink);
            foreach(int x in new[]{-1,1}){
                var line=MenuKit.Bar(viewport,"Horizon",x<0?-125:40,-1,85,2,MenuKit.Muted);
                Center(line);
            }
            var post=MenuKit.Bar(viewport,"Sight",-1,-9,2,18,MenuKit.Muted);
            Center(post);
            post=MenuKit.Bar(viewport,"Sight",-9,-1,18,2,MenuKit.Muted);
            Center(post);
            windowBox=MenuKit.Node(viewport,"Preview inset",0,0,0,0);
            MenuKit.Paint(windowBox,MenuKit.Blue);
            var inset=MenuKit.Node(windowBox,"Inset area",0,0,0,0);
            inset.anchorMin=Vector2.zero;inset.anchorMax=Vector2.one;
            inset.offsetMin=new Vector2(3,3);inset.offsetMax=new Vector2(-3,-3);
            MenuKit.Paint(inset,MenuKit.Control);
            Center(MenuKit.Bar(windowBox,"Subject",-10,-1,20,2,MenuKit.Good));
            Center(MenuKit.Bar(windowBox,"Subject",-1,-9,2,18,MenuKit.Good));
            shotTitle=s.Text("",52,484,474,48,26,MenuKit.Accent);
            play=s.Button("Play timing","Play sample",534,480,204,52,TogglePlayback);
            string[] titles={"Weapons","Nuclear","Objective"};
            for(int i=0;i<3;i++){
                int n=i;
                samples[i]=s.Button("Sample "+titles[i],titles[i],52+232*i,538,221,54,()=>{sample=n;DrawPreview();});
            }
            leadBar=MenuKit.Bar(s.Root,"Before",52,643,10,18,MenuKit.Blue).rectTransform;
            tailBar=MenuKit.Bar(s.Root,"After",52,643,10,18,MenuKit.Good).rectTransform;
            cutLine=MenuKit.Bar(s.Root,"Impact",52,628,4,48,Color.white).rectTransform;
            playhead=MenuKit.Bar(s.Root,"Playhead",49,630,6,42,MenuKit.Warning).rectTransform;
            playhead.gameObject.SetActive(false);
            timingStart=s.Text("",52,694,348,50,25,MenuKit.Muted);
            timingEnd=s.Text("",388,694,350,50,25,Color.white,TextAlignmentOptions.Right);
        }
        static void Center(Image bar)
        {
            var node=bar.rectTransform;
            node.anchorMin=node.anchorMax=new Vector2(.5f,.5f);
        }
        void Update()
        {
            if(group==Timeline){TickTimeline();return;}
            if(Screen.width!=screenWidth || Screen.height!=screenHeight)DrawPreview();
            if(!playing)return;
            float elapsed=Time.unscaledTime-started;
            if(elapsed>=duration)Playback(false);
            else{
                MenuKit.Place(playhead,49+686*elapsed/duration,630,6,42);
                if(sample!=2 && elapsed>=impact)shotTitle.text="After impact";
            }
        }
        // Demonstrate the configured window at 1x, even in the pause menu.
        // No weapon, director clock or live camera is used here.
        void TogglePlayback(){Playback(!playing);}
        void Playback(bool run)
        {
            playing=run && duration>0;
            playhead.gameObject.SetActive(playing);
            MenuKit.Caption(play).text=playing?"Stop":"Play sample";
            if(playing){
                started=Time.unscaledTime;
                MenuKit.Place(playhead,49,630,6,42);
                shotTitle.text=sample==2?"New objective":impact==0?"After impact":"Before impact";
            }else shotTitle.text=sampleTitle;
        }
        void DrawPreview()
        {
            screenWidth=Mathf.Max(1,Screen.width);screenHeight=Mathf.Max(1,Screen.height);
            float scale=Mathf.Min(686f/screenWidth,405f/screenHeight);
            float w=screenWidth*scale,h=screenHeight*scale;
            MenuKit.Place(viewport,395-w*.5f,272-h*.5f,w,h);
            Rect frame=new Rect(0,0,screenWidth,screenHeight);
            if(IsOn(Inset)){
                Rect slot=Linked && Gridded?((System.Func<Rect,Rect>)section.Port["Frame"])(frame):default(Rect);
                InsetLayout.Fit(screenWidth,screenHeight,ValueAt(Width),ValueAt(Margin),slot,out frame);
            }
            sizeText.text=IsOn(Inset)?frame.width+" x "+frame.height+" px":"Full screen";
            MenuKit.Place(windowBox,frame.x*scale,frame.y*scale,frame.width*scale,frame.height*scale);

            for(int i=0;i<3;i++)MenuKit.Choose(samples[i],sample==i);
            bool available=sample==0?IsOn(ImpactShot) && (IsOn(Guns) || IsOn(Missiles) || IsOn(Bombs)):sample==1?IsOn(Nuclear):IsOn(Objectives);
            string heading=sample==2?"New objective":sample==1?"Nuclear impact":"Impact camera";
            sampleTitle=heading+(available?"   /   Game time":"   /   Event off");
            float before=sample==2?0:ValueAt(sample==0?Lead:NuclearLead);
            float after=ValueAt(sample==2?ObjectiveSeconds:sample==0?After:NuclearAfter);
            float total=before+after;
            impact=before;duration=total;
            MenuKit.Choose(play,false,total>0 && available);
            Playback(false);
            float cut=total>0?686*before/total:0;
            MenuKit.Place(leadBar,52,640,cut,22);
            MenuKit.Place(tailBar,52+cut,640,total>0?686-cut:0,22);
            MenuKit.Place(cutLine,50+cut,625,4,52);
            cutLine.gameObject.SetActive(sample!=2);
            timingStart.text=sample==2?"Objective marked":before.ToString("0.##")+" s before";
            timingEnd.text=after.ToString("0.##")+(sample==2?" s total":" s after");
        }
    }
}
