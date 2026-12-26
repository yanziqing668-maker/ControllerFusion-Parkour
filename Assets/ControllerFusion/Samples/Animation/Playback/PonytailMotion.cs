using Unity.Profiling;
using UnityEngine;

namespace ControllerFusion.Samples
{
    // Sample the final head pose, including the upper body wall lean.
    [DefaultExecutionOrder(36)]
    internal sealed class PonytailMotion : MonoBehaviour
    {
        static readonly ProfilerMarker Sample = new ProfilerMarker(ProfilerCategory.Scripts, "ControllerFusion.Ponytail");
        Animator animator;
        ControllerFusionPlayer player;
        MotionSet settings;
        FollowStyle style;
        Transform head;
        PonytailRig rig;
        SwingSpring baseBend, middle, tip;
        Quaternion lastHead;
        Vector3 lastRoot, lastVelocity;
        bool live;
        internal Vector2 Stride { private get; set; }

        internal static PonytailMotion Attach(Animator animator, ControllerFusionPlayer player, MotionSet settings, FollowStyle style)
        {
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var rig = PonytailRig.Bind(head);
            if (rig == null) return null;
            var hair = animator.gameObject.AddComponent<PonytailMotion>();
            hair.animator = animator;
            hair.player = player;
            hair.settings = settings;
            hair.style = style;
            hair.head = head;
            hair.rig = rig;
            return hair;
        }

        internal void ClearPose()
        {
            live = false;
            baseBend = middle = tip = default;
            Stride = default;
            rig?.Restore();
        }

        void OnDisable() => ClearPose();

        void LateUpdate()
        {
            float weight = settings ? Mathf.Clamp01(settings.ponytailWeight) : 1;
            if (!animator || !animator.isActiveAndEnabled || !head || !player || weight <= 0)
            {
                if (live) ClearPose();
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            using var sample = Sample.Auto();
            Vector3 root = transform.position;
            if (live && (dt > .12f || (root - lastRoot).sqrMagnitude > 4)) ClearPose();
            var motion = player.Motion;
            var velocity = motion.Velocity;
            var current = head.rotation;
            var inverse = Quaternion.Inverse(current);
            // Carry the previous direction into the new head frame. Rotation
            // and braking still produce follow-through when the feet leave the wall.
            var lever = new Vector3(0, -.18f, -.045f);
            var lag = live ? (inverse * lastHead * lever - lever) / dt : Vector3.zero;
            var acceleration = live ? inverse * (velocity - lastVelocity) / dt : Vector3.zero;
            lastHead = current;
            lastRoot = root;
            lastVelocity = velocity;
            live = true;

            var gait = Stride * (settings ? settings.ponytailSwing : 1);
            Stride = default;
            float rush = Mathf.SmoothStep(0, 1, motion.PlanarSpeed / 10f);
            var angles = style.ponytail;
            float lift = angles.z * rush - velocity.y * 2.6f + gait.y * angles.y +
                Mathf.Clamp(acceleration.z * .13f - lag.z * 21, -24, 24);
            float side = gait.x * angles.x - motion.LocalVelocity.x * 2 +
                Mathf.Clamp(lag.x * 27 - acceleration.x * .24f, -38, 38);
            var target = new Vector2(Mathf.Clamp(lift, 0, 72), Mathf.Clamp(side, -76, 76));
            float duration = Mathf.Min(dt, .1f);
            int steps = Mathf.CeilToInt(duration * 120);
            float step = duration / steps;
            for (int j = 0; j < steps; ++j)
            {
                baseBend.Step(target, 43, .70f, step);
                middle.Step(baseBend.angle, 36, .62f, step);
                tip.Step(middle.angle, 29, .61f, step);
            }
            rig.Apply(baseBend.angle * weight, middle.angle * weight, tip.angle * weight);
        }
    }

    internal sealed class PonytailRig
    {
        readonly Joint tie, upper, lower, end;

        // The last two joints have different local axes. Express each absolute
        // bend in head space, removing the turn already inherited from its parent.
        readonly struct Joint
        {
            readonly Transform bone;
            readonly Quaternion bind, toLocal, toHead;

            internal Joint(Transform bone, Quaternion head)
            {
                this.bone = bone;
                bind = bone.localRotation;
                toLocal = Quaternion.Inverse(bone.rotation) * head;
                toHead = Quaternion.Inverse(toLocal);
            }

            internal Quaternion Apply(Vector2 angle, Quaternion parent)
            {
                var target = Quaternion.Euler(Mathf.Clamp(angle.x, 0, 76), 0, Mathf.Clamp(angle.y, -80, 80));
                var turn = Quaternion.RotateTowards(parent, target, 42);
                bone.localRotation = bind * (toLocal * (Quaternion.Inverse(parent) * turn) * toHead);
                return turn;
            }

            internal void Restore()
            {
                if (bone) bone.localRotation = bind;
            }
        }

        internal static PonytailRig Bind(Transform head)
        {
            var first = head ? head.Find("Bip31") : null;
            var second = first ? first.Find("Bip40") : null;
            var third = second ? second.Find("Bip41") : null;
            var last = third ? third.Find("Bip42") : null;
            return last ? new PonytailRig(head.rotation, first, second, third, last) : null;
        }

        PonytailRig(Quaternion head, Transform first, Transform second, Transform third, Transform last)
        {
            tie = new Joint(first, head);
            upper = new Joint(second, head);
            lower = new Joint(third, head);
            end = new Joint(last, head);
        }

        internal void Apply(Vector2 proximal, Vector2 middle, Vector2 distal)
        {
            var turn = tie.Apply(proximal * .45f, Quaternion.identity);
            turn = upper.Apply(middle * .86f, turn);
            turn = lower.Apply(Vector2.LerpUnclamped(middle, distal, .72f), turn);
            end.Apply(distal * 1.1f, turn);
        }

        internal void Restore()
        {
            tie.Restore();
            upper.Restore();
            lower.Restore();
            end.Restore();
        }
    }
}
