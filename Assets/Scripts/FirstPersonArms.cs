using UnityEngine;

// Local pose for the FPS Arms rig. The camera stays independent of the gait.
internal sealed class FirstPersonArms
{
    private sealed class Arm
    {
        public Transform shoulder, elbow, wrist;
        public Quaternion forearmPose, wristPose;
        public float side;
    }

    private readonly Arm[] arms;
    private readonly Transform eye;
    private float phase, stride, sprint, duck, landing, lift, reachTime = 1f;
    private Vector2 sway;

    private FirstPersonArms(Transform camera, Arm left, Arm right)
    {
        eye = camera;
        arms = new[] { left, right };
    }

    public static FirstPersonArms Create(Animator animator, Transform eye)
    {
        var bones = animator.GetComponentsInChildren<Transform>(true);
        Transform Find(string name) => System.Array.Find(bones, t => t.name == name);
        if (!Find("Hand_1.L") || !Find("Hand_1.R") || !Find("Arm_1.L") || !Find("Arm_1.R") ||
            !Find("Arm_2.L") || !Find("Arm_2.R")) return null;

        animator.enabled = false;
        // Undo the exaggerated horizontal stretch of the original prefab instance.
        animator.transform.localScale = new Vector3(1.32f, 1, 1);
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.updateWhenOffscreen = true;
        }

        Arm Bind(string suffix, float sign)
        {
            var arm = new Arm
            {
                shoulder = Find("Arm_1." + suffix), elbow = Find("Arm_2." + suffix),
                wrist = Find("Hand_1." + suffix), side = sign
            };
            arm.forearmPose = arm.elbow.localRotation;
            arm.wristPose = arm.wrist.localRotation;
            // Relax the fingers, with a little more flex toward the little finger.
            for (int i = 2; i <= 5; i++)
            {
                Transform joint = Find($"Finger_{i}_2.{suffix}");
                if (joint) joint.localRotation *= Quaternion.Euler(0, 0, sign * (5 + i));
            }
            return arm;
        }

        var result = new FirstPersonArms(eye, Bind("L",-1), Bind("R",1));
        result.Animate(0,true,false,false,0,Vector2.zero,0);
        return result;
    }

    public void Reach() => reachTime = 0f;

    public void Animate(float speed, bool grounded, bool landed, bool crouching,
                        float vertical, Vector2 look, float scale)
    {
        float dt = Time.deltaTime;
        float ease = 1f - Mathf.Exp(-10f * dt);
        stride = Mathf.Lerp(stride, grounded ? Mathf.Clamp01(speed / 3.5f) : 0, ease);
        sprint = Mathf.Lerp(sprint, grounded ? Mathf.InverseLerp(3.8f,6f,speed) : 0, ease);
        duck = Mathf.Lerp(duck,crouching ? 1 : 0,ease);
        phase += dt * Mathf.Lerp(4.2f,9.3f,Mathf.Clamp01(speed/6f)) * stride;
        sway = Vector2.Lerp(sway,Vector2.ClampMagnitude(look / Mathf.Max(.001f,dt),240f)/240f,ease);
        lift = Mathf.Lerp(lift,grounded ? 0 : Mathf.Clamp(-vertical/7f,-1,1),ease);
        if (landed) landing = 1;
        landing *= Mathf.Exp(-10*dt);
        reachTime += dt;
        float reach = Mathf.Sin(Mathf.PI*Mathf.Clamp01(reachTime/.48f));
        float breath = Mathf.Sin(Time.time*1.65f);
        float width = Mathf.Clamp(eye.GetComponent<Camera>().aspect / 1.6f,.62f,1.05f);

        foreach (var arm in arms)
        {
            float side = arm.side;
            float swing = side * Mathf.Sin(phase) * stride;
            float forward = side > 0 ? reach : 0;
            float rise = breath*.005f + swing*(.024f+sprint*.025f) + .027f*lift - landing*.041f;
            Vector3 rest = new Vector3(side*.30f*width, -.385f + side*.014f, .565f);
            Vector3 motion = new Vector3(-sway.x*.033f - side*sprint*.024f - forward*.16f,
                rise - sway.y*.02f + sprint*.034f - duck*.014f + forward*.19f,
                swing*(.036f+sprint*.035f) - sprint*.036f + forward*.19f);

            arm.elbow.localRotation = arm.forearmPose * Quaternion.Euler(4*swing*scale,0,side*sprint*9*scale);
            arm.wrist.localRotation = arm.wristPose * Quaternion.Euler(-6f+scale*(swing*5+forward*12),
                side*scale*sway.x*5,side*(6f+scale*(swing*6-forward*14)));
            var target = eye.TransformPoint(rest + motion*scale);
            arm.shoulder.position += target - arm.wrist.position;
        }
    }
}
