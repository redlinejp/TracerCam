using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        // Limit motion relative to the live subject. Filtering the world
        // coordinates directly would leave a fast projectile out of frame.
        Vector3 flightAxis,arm,focusOffset;
        void StabilizeLive(Vector3 center,bool continuous,ref Vector3 eye,ref Vector3 look,ref float fov)
        {
            var offset=eye-center;
            var focus=look-center;
            float dt=CameraDelta;
            if(continuous){
                float t=1-Mathf.Exp(-12*dt);
                float span=Mathf.Max(arm.magnitude,1);
                offset=Vector3.RotateTowards(arm,Vector3.Lerp(arm,offset,t),75*Mathf.Deg2Rad*dt,span*1.15f*dt);
                focus=Vector3.MoveTowards(focusOffset,Vector3.Lerp(focusOffset,focus,t),span*.8f*dt);
                fov=Mathf.MoveTowards(previousFov,fov,24*dt);
            }
            eye=center+offset;
            eye.y=Mathf.Max(eye.y,SurfaceY(eye)+.65f);
            arm=eye-center;
            focusOffset=focus;
            look=center+focus;
            previousFov=fov;
        }
        void FrameLive(CameraStateManager cam,Aircraft ac,Candidate c,bool continuous)
        {
            Vector3 eye,look;
            float fov;
            if(c.step==CameraScene.Launch){
                var body=ac.transform;
                var aim=body.forward;
                var side=Vector3.Cross(Vector3.up,aim);
                if(side.sqrMagnitude<.01f)side=body.right;
                float sign=releaseSide.Value==ReleaseSide.Auto?c.side:releaseSide.Value==ReleaseSide.Left?-1:1;
                float size=Mathf.Clamp(ac.maxRadius,6f,36f);
                float t=Mathf.Clamp01(c.elapsed/launchSeconds.Value);
                // Ahead of the wing and slightly below, looking back across the
                // firing station. Keep the plane prominent as the store exits.
                look=body.position+aim*size*(.12f+.15f*t)-Vector3.up*size*.06f;
                eye=body.position+size*(aim*(1.86f+.24f*t)+side.normalized*sign*(1.22f+.25f*t)
                    -Vector3.up*(ac.radarAlt>size?.30f:-.28f));
                fov=38;
            }else{
                var axis=c.direction.sqrMagnitude>.01f?c.direction:ac.transform.forward;
                flightAxis=continuous?Vector3.RotateTowards(flightAxis,axis,90*Mathf.Deg2Rad*CameraDelta,0).normalized:axis;
                var lateral=Vector3.Cross(Vector3.up,flightAxis);
                if(lateral.sqrMagnitude<.01f)lateral=ac.transform.right;
                lateral.Normalize();
                var up=Vector3.Cross(flightAxis,lateral);
                float scale=c.gun?2.25f:1f;
                float aft=angle==Angle.Chase?9:angle==Angle.Side?3:5;
                float side=angle==Angle.Chase?3.8f:angle==Angle.Side?10:1;
                float height=angle==Angle.Overhead?11:2.2f;
                eye=c.position+scale*(-flightAxis*aft+lateral*side+up*height);
                eye.y=Mathf.Max(c.position.y+scale,eye.y);
                look=c.position+flightAxis*(c.gun?10:1.5f);
                eye=Clear(c.position,eye);
                fov=angle==Angle.Overhead?41:35;
            }
            StabilizeLive(c.step==CameraScene.Launch?ac.transform.position:c.position,continuous,ref eye,ref look,ref fov);
            tracking=c.id;renderedAt=Time.frameCount;
            ShowEvent(cam,eye,look,fov,continuous);
        }
    }
}
