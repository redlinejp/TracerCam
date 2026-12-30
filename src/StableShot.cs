using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        // Time spent stalled or at accelerated game speed must not be paid
        // back as one very large camera movement on the next displayed frame.
        static float CameraDelta
        {
            get { return Mathf.Clamp(Mathf.Min(Time.deltaTime,Time.unscaledDeltaTime),0,.05f); }
        }
        static float SurfaceY(Vector3 point)
        {
            RaycastHit ground;
            float sea=Datum.LocalSeaY;
            point.y=sea+10000;
            return Physics.Raycast(point,Vector3.down,out ground,10000,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)
                ? Mathf.Max(sea,ground.point.y):sea;
        }

        Vector3 siteVelocity;
        float pullVelocity,viewedBurst=-1;
        const float SiteClearance=2.5f;

        // Establish one sight line for the whole approach, hit and pullback.
        // A truck driving across the sight line may briefly obscure the scene.
        // It should never cause a cut to the other side of the road.
        Vector3 EstablishEye(Vector3 look,Vector3 eye)
        {
            var safe=Clear(look,eye);
            if((safe-look).sqrMagnitude<(eye-look).sqrMagnitude*.64f){
                var lifted=look+Vector3.up*Vector3.Distance(eye,look)*.85f+(eye-look)*.45f;
                var alternate=Clear(look,lifted);
                if((alternate-look).sqrMagnitude>(safe-look).sqrMagnitude)safe=alternate;
            }
            if((safe-look).sqrMagnitude>(eye-look).sqrMagnitude*.09f)eye=safe;
            eye.y=Mathf.Max(eye.y,SurfaceY(eye)+SiteClearance);
            return eye;
        }

        void SettleSite(ref Vector3 eye,ref Vector3 look,bool continuous)
        {
            float lift=Mathf.Max(0,SurfaceY(look)+1.4f-look.y);
            look.y+=lift;
            eye.y+=lift;
            if(!continuous){
                siteVelocity=Vector3.zero;
                pullVelocity=0;
                eye=EstablishEye(look,eye);
                return;
            }
            var oldLook=previousLook.ToLocalPosition();
            var oldEye=previousEye.ToLocalPosition();
            var offset=oldEye-oldLook;
            float range=offset.magnitude;
            float desired=(eye-look).magnitude;
            float dt=CameraDelta;
            if(dt<=0 || range<.1f){eye=oldEye;look=oldLook;return;}

            // Frame-relative limits apply at every zoom. Ease the velocity as
            // well as the position so isolated corrections cannot jerk the lens.
            float pan=range*.60f;
            float pull=range*1.15f;
            Vector3 aim=Vector3.SmoothDamp(oldLook,look,ref siteVelocity,.19f,pan,dt);
            look=Vector3.MoveTowards(oldLook,aim,pan*dt);
            float eased=Mathf.SmoothDamp(range,desired,ref pullVelocity,.16f,pull,dt);
            float distance=Mathf.MoveTowards(range,eased,pull*dt);
            eye=look+offset*(distance/range);

            // If the next step would pass through rising ground, retain the
            // last valid pose. Never teleport up a cliff to satisfy clearance.
            if(eye.y<SurfaceY(eye)+SiteClearance){
                eye=oldEye;look=oldLook;
                siteVelocity=Vector3.zero;
                pullVelocity=0;
            }
        }
    }
}
