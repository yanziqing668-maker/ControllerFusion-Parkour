using C = ControllerFusion.ClipCore;
using G = ControllerFusion.GeometryCore;
using ControllerFusion.RouteCore;
using UnityEngine;

namespace ControllerFusion.Samples
{
    // One query at takeoff. No course coordinates, tags, or per-frame clip reselection.
    internal sealed class AirStyleProbe
    {
        private readonly G.Sample[] samples = new G.Sample[(int)G.Probe.Count];
        private static C.Clip Make(BlendPose slot, C.Semantic semantic, float speed, float room) =>
            new C.Clip { Id = (int)slot, Action = semantic, Minimum = 7.2f, Maximum = 10,
                Nominal = speed, Heading = 0, Tolerance = 23.1f, Seconds = .78f, Clearance = room };
        private static readonly C.ClipIndex index = new C.ClipIndex(new[]
        {
            Make(BlendPose.FrontAir, C.Semantic.FrontJump, 9.5f, 2.8f),
            Make(BlendPose.Layout, C.Semantic.FrontJump, 9.2f, 3.6f),
            Make(BlendPose.SideAir, C.Semantic.SideJump, 9.5f, 2.8f),
            Make(BlendPose.SideTwist, C.Semantic.SideJump, 9.35f, 2.95f)
        });
        private int lastFront, lastSide;
        private bool manualFront, manualSide;

        internal BlendPose Manual(bool front)
        {
            if (front)
            {
                manualFront = !manualFront;
                return manualFront ? BlendPose.FrontAir : BlendPose.Layout;
            }
            manualSide = !manualSide;
            return manualSide ? BlendPose.SideAir : BlendPose.SideTwist;
        }

        // The survey operates in a frame whose origin is the leading edge.
        // Preserve the existing full sweep and reject unsupported landing corners.
        private G.Finding CheckGeometry(Vector3 edge, Quaternion facing, float top, int mask)
        {
            static Vector3 Unity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
            var scene = new G.Scene
            {
                Now = Time.timeAsDouble, Velocity = new System.Numerics.Vector3(0, 0, Entry),
                Landing = new System.Numerics.Vector3(0, top, Landing - Feature)
            };
            for (int i = 0; i < samples.Length; i++)
            {
                var ray = G.Survey.Request((G.Probe)i, scene.Landing);
                var direction = facing * Unity(ray.Direction);
                bool found = Physics.Raycast(edge + facing * Unity(ray.Origin), direction,
                    out var hit, ray.Length, mask, QueryTriggerInteraction.Ignore);
                samples[i] = new G.Sample(scene.Now, found, hit.distance,
                    Mathf.Clamp(Vector3.Dot(-direction, hit.normal), -1, 1));
                if (i == (int)G.Probe.Center && found && hit.rigidbody)
                {
                    var v = Quaternion.Inverse(facing) * hit.rigidbody.GetPointVelocity(hit.point);
                    scene.PlatformVelocity = new System.Numerics.Vector3(v.x, v.y, v.z);
                }
            }
            return G.Survey.Evaluate(scene, samples);
        }

        internal string Reason { get; private set; } = "Ready";
        internal float Entry { get; private set; }
        internal float Clearance { get; private set; }
        internal float Feature { get; private set; }
        internal float Landing { get; private set; }

        internal void ResetSample(float speed)
        {
            Entry = speed;
            Feature = Clearance = Landing = 0;
        }

        private BlendPose Plain(string why)
        {
            Reason = why;
            return BlendPose.None;
        }

        internal BlendPose Choose(ControllerFusionPlayer player, Vector3 approach)
        {
            ResetSample(approach.magnitude);
            if (Entry < 7.2f) return Plain("Jog");
            var motion = player.Motion;
            Vector3 origin = motion.Position;
            Vector3 forward = approach.normalized;
            if (Vector3.Dot(forward, motion.Rotation * Vector3.forward) < .92f) return Plain("Turning");
            int mask = player.LayerData.GroundLayer;
            const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
            var orientation = Quaternion.LookRotation(forward);
            // Estimate the level-ground footfall from the current preview's measured 60 Hz arc.
            Landing = Mathf.Min(Entry, player.Momentum.jumpLimit) * .78f;
            bool Floor(float distance, out float height)
            {
                var start = origin + forward * distance + Vector3.up * 1.35f;
                bool found = Physics.Raycast(start, Vector3.down, out var hit, 1.85f, mask, ignore);
                height = hit.point.y - origin.y;
                return found && hit.normal.y >= .75f;
            }
            if (!Floor(Landing, out var top) || Mathf.Abs(top) > .32f ||
                !Floor(Landing + .75f, out var runout) || Mathf.Abs(runout - top) > .25f)
                return Plain("No runout");

            bool wall = Physics.Raycast(origin + Vector3.up * .48f, forward, out var face,
                Landing - .8f, mask, ignore);
            float lip = 0, beyond = 0, thickness;
            if (wall)
            {
                Feature = face.distance;
                if (Feature < 2.25f || Feature > 4.65f || Vector3.Dot(-face.normal, forward) < .87f ||
                    !Floor(Feature + .1f, out lip) || lip < .45f || lip > .96f ||
                    !Floor(Feature + .95f, out beyond) || Mathf.Abs(beyond) > .28f)
                    return Plain("Wall geometry");
                var back = new Ray(face.point + forward, -forward);
                if (!face.collider.Raycast(back, out var rear, 1f)) return Plain("Unknown depth");
                thickness = 1 - rear.distance;
            }
            else
            {
                // Require an actual break in support, not a decorative seam.
                if (Floor(Landing * .44f, out _) || Floor(Landing * .56f, out _)) return Plain("Flat");
                float near = Landing * .44f, far = Landing * .56f;
                while (near > .1f && !Floor(near - .1f, out _)) near -= .1f;
                while (far < Landing && !Floor(far + .1f, out _)) far += .1f;
                Feature = near;
                thickness = far - near + .1f;
            }

            var center = origin + forward * (Landing * .5f);
            // Conservative corridor for arms, head and the next running step.
            if (Physics.CheckBox(center + Vector3.up * 1.91f, new Vector3(.73f, .87f, Landing * .5f),
                orientation, mask, ignore)) return Plain("Blocked");
            if (Physics.CheckBox(origin + forward * Landing + Vector3.up * 1.22f,
                new Vector3(.36f, .84f, .45f), orientation, mask, ignore)) return Plain("Landing blocked");

            var under = origin + forward * (Feature + (wall ? .12f : 0));
            Clearance = Physics.Raycast(under + Vector3.up * 1.05f, Vector3.up, out var lintel,
                3.95f, mask, ignore) ? lintel.point.y - origin.y : 5;
            // Supply measured lower bounds from the swept clearance boxes.
            if (!Floor(Landing - .35f, out var prior) || Mathf.Abs(prior - top) > .25f ||
                !Floor(Landing + .35f, out var after) || Mathf.Abs(after - top) > .25f)
                return Plain("Short landing");
            var choice = AirChoice.Recommend(new Takeoff
            {
                Source = Launch.GroundJump, FrontAvailable = true, SideAvailable = true,
                Speed = Entry, Angle = Vector3.Angle(forward, motion.Rotation * Vector3.forward),
                JumpLimit = player.Momentum.jumpLimit, Distance = Feature, Thickness = thickness,
                Feature = wall ? RouteCore.Feature.Wall : RouteCore.Feature.Gap,
                WallHeight = lip, FaceDot = Mathf.Clamp01(Vector3.Dot(-face.normal, forward)), BeyondHeight = beyond,
                LandingHeight = top, RunoutHeight = runout, LandingMargin = .35f, LandingFree = true,
                Head = Mathf.Min(Clearance, 2.8f), Left = .73f, Right = .73f, Lintel = Clearance,
                SampleDistance = Landing, SampleSeconds = 0, Uncertainty = wall ? .01f : .1f
            });
            if (choice.Style == AirStyle.Plain) return Plain(choice.Reason.ToString());
            var finding = CheckGeometry(origin + forward * Feature, orientation, top, mask);
            if (finding.Reason != G.Reason.Ready || (finding.Shape == G.Shape.Gap) == wall)
                return Plain("Survey " + finding.Reason);
            bool side = choice.Style == AirStyle.Side;
            var pick = index.Choose(new C.Query
            {
                Action = side ? C.Semantic.SideJump : C.Semantic.FrontJump,
                Speed = Entry, Available = .78f, Clearance = Clearance,
                LastId = side ? lastSide : lastFront,
                PreferredId = !wall ? (int)BlendPose.Layout : 0
            });
            if (pick.Fallback) return Plain("No fit");
            if (side) lastSide = pick.First.Id;
            else lastFront = pick.First.Id;
            Reason = choice.Reason.ToString();
            return (BlendPose)pick.First.Id;
        }
    }
}
