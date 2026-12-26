using UnityEngine;

namespace ControllerFusion.Samples
{
    // The coat is one open sheet. The two shortest chains are its front edges.
    // Joint indices are sparse, so follow the actual parents below each belt root.
    internal sealed class CoatRig
    {
        internal const int Columns = 12;
        readonly Joint[] joints;
        readonly Vector3 first;
        internal readonly float Side;
        internal readonly Vector3 RestTip;

        readonly struct Joint
        {
            readonly Transform bone;
            readonly Quaternion bind, toLocal, toHip;
            readonly float bend, tail;
            readonly Vector3 along;

            internal Joint(Transform bone, Quaternion hip, float depth)
            {
                this.bone = bone;
                bind = bone.localRotation;
                toLocal = Quaternion.Inverse(bone.rotation) * hip;
                toHip = Quaternion.Inverse(toLocal);
                along = bone.childCount > 0 ? toHip * bone.GetChild(0).localPosition : Vector3.zero;
                bend = Mathf.SmoothStep(0, 1, depth / .48f);
                tail = Mathf.SmoothStep(0, 1, (depth - .24f) / .69f);
            }

            internal Quaternion Apply(Vector2 upper, Vector2 lower, Quaternion parent,
                Vector3 up, ref float height)
            {
                // Absolute deflection at this depth. Subtract the inherited
                // rotation once, regardless of the number of links in this strip.
                var angle = Vector2.LerpUnclamped(upper, lower, tail) * bend;
                var turn = Quaternion.Euler(angle.x, 0, angle.y);
                if (height < .65f)
                {
                    // Approach the ground over the last few links. Keep segment
                    // length and let the fabric lie along the runner's support plane.
                    if (along == Vector3.zero && height < .09f) turn = parent;
                    var delta = turn * along;
                    float dy = Vector3.Dot(up, delta);
                    float limit = -Mathf.Max(0, height - .034f) * Mathf.Min(1, delta.magnitude / .094f);
                    if (dy < limit)
                    {
                        var tangent = delta - up * dy;
                        if (tangent.sqrMagnitude > .0000001f)
                        {
                            float length = Mathf.Sqrt(Mathf.Max(0, delta.sqrMagnitude - limit * limit));
                            var corrected = tangent.normalized * length + up * limit;
                            var projected = Quaternion.FromToRotation(delta, corrected) * turn;
                            turn = Quaternion.RotateTowards(parent, projected, 27f);
                            dy = Vector3.Dot(up, turn * along);
                        }
                    }
                    height += dy;
                }
                bone.localRotation = bind * (toLocal * (Quaternion.Inverse(parent) * turn) * toHip);
                return turn;
            }

            internal void Restore()
            {
                if (bone) bone.localRotation = bind;
            }
        }

        internal static CoatRig[] Bind(Transform hip)
        {
            var strips = new CoatRig[Columns];
            for (int i = 0; i < Columns; ++i)
            {
                var belt = hip.Find("Q_0_" + i);
                if (!belt) return null;
                var tip = belt;
                int count = 0;
                float length = 0;
                while (tip.childCount != 0)
                {
                    if (tip.childCount != 1) return null;
                    var next = tip.GetChild(0);
                    if (!next.name.StartsWith("Q_", System.StringComparison.Ordinal)) return null;
                    length += (next.position - tip.position).magnitude;
                    tip = next;
                    count++;
                }
                if (count < 2 || length < .001f) return null;
                strips[i] = new CoatRig(hip, belt, count, length);
            }
            return strips;
        }

        CoatRig(Transform hip, Transform belt, int count, float length)
        {
            Side = Mathf.Clamp(hip.InverseTransformPoint(belt.position).x / .125f, -1, 1);
            first = hip.InverseTransformPoint(belt.GetChild(0).position);
            joints = new Joint[count];
            var bone = belt;
            float distance = 0;
            for (int i = 0; i < count; ++i)
            {
                var child = bone.GetChild(0);
                distance += (child.position - bone.position).magnitude;
                joints[i] = new Joint(child, hip.rotation, distance / length);
                bone = child;
            }
            RestTip = hip.InverseTransformPoint(bone.position);
        }

        internal void Apply(Vector2 upper, Vector2 lower, Vector3 up = default, float height = 2)
        {
            var turn = Quaternion.identity;
            height += Vector3.Dot(up, first);
            for (int i = 0; i < joints.Length; ++i)
                turn = joints[i].Apply(upper, lower, turn, up, ref height);
        }

        internal void Restore()
        {
            for (int i = 0; i < joints.Length; ++i) joints[i].Restore();
        }
    }
}
