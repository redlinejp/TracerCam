using UnityEngine;
using UnityEngine.UI;

namespace TracerCam
{
    // Small schematic drawn in the menu's local coordinates. No game camera,
    // render texture, active target or simulated ordnance is needed to edit.
    internal sealed class ShotBoard:MaskableGraphic
    {
        int scene,example;
        float progress,fromHit;
        ReleaseSide side;
        Director.Angle angle;
        static readonly Color ice=new Color(.78f,.94f,1);
        static readonly Color teal=new Color(.20f,.45f,.53f);
        static readonly Color dark=new Color(.07f,.16f,.21f);
        static readonly Color smoke=new Color(.31f,.42f,.53f,.84f);

        internal void Show(int index,float time,float sinceImpact,int sample,ReleaseSide launchSide,Director.Angle flight)
        {
            scene=index;progress=time;fromHit=sinceImpact;example=sample;side=launchSide;angle=flight;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            Box(v,0,0,686,290,MenuKit.Ink);
            for(int i=1;i<17;i++)Box(v,i*40+3,0,1,290,dark);
            for(int j=1;j<8;j++)Box(v,0,j*36,686,1,dark);
            if(scene==-1){
                Line(v,331,145,355,145,3,teal);
                Line(v,343,133,343,157,3,teal);
                return;
            }
            bool ground=scene==0 || scene==3;
            if(ground){
                for(int i=0;i<2;i++)Line(v,0,145+i*80,686,63+i*80,3,teal);
                for(int i=0;i<8;i++)Line(v,i*88,185-i*10.5f,i*88+41,180-i*10.5f,3,teal);
                Truck(v,342,145);
                if(scene==0)Viewfinder(v);
                else Strike(v);
            }else{
                int horizon=angle==Director.Angle.Overhead && scene==2?135:218;
                for(int i=0;i<14;i++){
                    float a=i*49;
                    float off=progress*4;
                    Line(v,a,horizon+24*Mathf.Sin(i+off),a+49,horizon+24*Mathf.Sin(i+1+off),3,teal);
                }
                if(scene==1)Release(v);
                else Flight(v);
            }
        }

        void Viewfinder(VertexHelper v)
        {
            float d=110-30*Mathf.SmoothStep(0,1,Mathf.Min(1,progress*4));
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                float x=343+i*d,y=145+j*d*.72f;
                Line(v,x,y,x-24*i,y,4,MenuKit.Good);
                Line(v,x,y,x,y-24*j,4,MenuKit.Good);
            }
            Line(v,237,145,267,145,3,MenuKit.Good);
            Line(v,419,145,449,145,3,MenuKit.Good);
            Line(v,343,51,343,86,3,MenuKit.Good);
            Line(v,343,204,343,239,3,MenuKit.Good);
        }
        void Release(VertexHelper v)
        {
            float s=side==ReleaseSide.Left?-1:1;
            float x=335-38*s*progress;
            float y=121-12*progress;
            float k=1-.17f*progress;
            // Foreshortened far wing, fins and a three-quarter nose.
            Tri(v,x-109*s*k,y-11,x-26*s*k,y-39,x+166*s*k,y-10,teal);
            Tri(v,x-120*s*k,y-20,x-121*s*k,y-80,x-53*s*k,y-12,ice);
            Tri(v,x-161*s*k,y-16,x-90*s*k,y-28,x-90*s*k,y-5,ice);
            Line(v,x-128*s*k,y-18,x+63*s*k,y+9,25*k,ice);
            Tri(v,x+22*s*k,y-14,x+134*s*k,y+26,x+68*s*k,y+28,ice);
            Disc(v,x+43*s*k,y+3,25*k,ice);
            Disc(v,x+47*s*k,y-6,16*k,MenuKit.Blue);
            Tri(v,x-12*s*k,y+6,x+43*s*k,y+19,x-229*s*k,y+63,ice);
            Tri(v,x-69*s*k,y+2,x+23*s*k,y+9,x-196*s*k,y+48,teal);
            Disc(v,x+15*s*k,y+20,12*k,MenuKit.Ink);
            Disc(v,x+89*s*k,y+20,9*k,MenuKit.Ink);
            float a=x-99*s*k+278*s*progress,b=y+51+84*progress;
            Line(v,a-99*s*progress,b-30*progress,a,b,4,MenuKit.Warning);
            Line(v,a-15*s,b-3,a+13*s,b+3,8,Color.white);
        }
        void Flight(VertexHelper v)
        {
            bool top=angle==Director.Angle.Overhead;
            float dx=angle==Director.Angle.Chase?103:189;
            float dy=top?0:angle==Director.Angle.Side?14:-63;
            if(example==2)dy=top?0:62;
            float x=225+49*progress,y=144-dy*.5f;
            for(int i=0;i<6;i++){
                float a=15+(i*145+(1-progress)*613)%576;
                float b=30+i*44;
                Line(v,a,b,a+53,b+dy*.15f,3,teal);
            }
            if(example==0){
                Line(v,x-103,y-dy*.7f,x+dx*.6f,y+dy*.6f,6,MenuKit.Warning);
                Disc(v,x+dx*.6f,y+dy*.6f,9,Color.white);
                return;
            }
            if(example==1){
                Line(v,x-174,y-dy*1.5f,x,y,15,smoke);
                Line(v,x-61,y-dy*.48f,x,y,9,MenuKit.Warning);
            }
            for(int i=-1;i<=1;i+=2){
                Tri(v,x+dx*.18f,y+dy*.18f,x-19,y+i*39,x-1,y,teal);
                Tri(v,x+dx*.30f,y+dy*.30f,x+dx*.39f,y+dy*.39f+i*35,x+dx*.58f,y+dy*.58f,ice);
            }
            Line(v,x,y,x+dx,y+dy,example==1?18:31,ice);
            Disc(v,x+dx,y+dy,example==1?9:16,ice);
            Disc(v,x,y,example==1?10:14,MenuKit.Blue);
        }
        void Strike(VertexHelper v)
        {
            if(fromHit<0){
                float t=Mathf.Clamp01(-fromHit);
                Line(v,339-t*267,144-t*93,315-t*267,136-t*93,6,MenuKit.Warning);
                return;
            }
            float size=Mathf.Clamp01(fromHit*5),age=Mathf.Clamp01(fromHit/2);
            for(int i=0;i<7;i++){
                float a=i*2.4f;
                Disc(v,344+Mathf.Sin(a)*size*61,135+Mathf.Cos(a)*size*41-age*44,15+size*33,smoke);
            }
            Disc(v,342,140,19+size*45-age*47,MenuKit.Warning);
            Disc(v,342,140,12+size*27-age*36,Color.white);
        }
        static void Truck(VertexHelper v,float x,float y)
        {
            Box(v,x-57,y-24,70,39,ice);
            Box(v,x+17,y-15,35,30,ice);
            Box(v,x+30,y-11,17,12,teal);
            Box(v,x-49,y-16,54,23,teal);
            for(int i=0;i<3;i++){
                float p=x+(i==2?36:-44+i*27);
                Disc(v,p,y+15,12,MenuKit.Ink);
                Disc(v,p,y+15,6,ice);
            }
        }
        static void Disc(VertexHelper v,float x,float y,float r,Color c)
        {
            const float arc=2*Mathf.PI/24;
            for(int i=0;i<24;i++)
                Tri(v,x,y,x+r*Mathf.Cos(i*arc),y+r*Mathf.Sin(i*arc),
                    x+r*Mathf.Cos((i+1)*arc),y+r*Mathf.Sin((i+1)*arc),c);
        }
        static void Box(VertexHelper v,float x,float y,float w,float h,Color c)
        {
            Tri(v,x,y,x+w,y,x,y+h,c);
            Tri(v,x+w,y,x+w,y+h,x,y+h,c);
        }
        static void Line(VertexHelper v,float x,float y,float a,float b,float w,Color c)
        {
            var n=new Vector2(b-y,x-a).normalized*(w*.5f);
            Tri(v,x+n.x,y+n.y,a+n.x,b+n.y,x-n.x,y-n.y,c);
            Tri(v,a+n.x,b+n.y,a-n.x,b-n.y,x-n.x,y-n.y,c);
        }
        static void Tri(VertexHelper v,float x,float y,float a,float b,float i,float j,Color c)
        {
            int n=v.currentVertCount;
            v.AddVert(new Vector3(x,-y,0),c,Vector2.zero);
            v.AddVert(new Vector3(a,-b,0),c,Vector2.zero);
            v.AddVert(new Vector3(i,-j,0),c,Vector2.zero);
            v.AddTriangle(n,n+1,n+2);
        }
    }
}
