using UnityEngine;
using F = ControllerFusion.FrameCore;
using N = System.Numerics;

namespace ControllerFusion
{
    // One producer. Render ticks follow all fixed ticks, even when no simulation ran.
    internal sealed class MotionFeed
    {
        readonly F.Board board = new F.Board(64);
        long tick, action;
        MotionPose previous;
        static F.Pose Map(MotionPose pose) => pose switch
        {
            MotionPose.Idling => F.Pose.Idle, MotionPose.Grappling => F.Pose.Grappling,
            MotionPose.Jumping => F.Pose.Jumping, MotionPose.Falling => F.Pose.Falling,
            MotionPose.Rolling => F.Pose.Rolling, MotionPose.Vault => F.Pose.Vault,
            MotionPose.Rising => F.Pose.Rising, MotionPose.Sliding => F.Pose.Sliding,
            MotionPose.Dashing => F.Pose.Dashing, MotionPose.Walking => F.Pose.Walking,
            MotionPose.Running => F.Pose.Running, MotionPose.Sprinting => F.Pose.Sprinting,
            MotionPose.HardLanding => F.Pose.HardLanding, MotionPose.LightLanding => F.Pose.LightLanding,
            MotionPose.LightStopping => F.Pose.LightStopping, MotionPose.MediumStopping => F.Pose.MediumStopping,
            MotionPose.HardStopping => F.Pose.HardStopping, _ => F.Pose.Other
        };
        public F.Pair Snapshot => board.Snapshot();
        public void Reset() { board.Reset(); previous = MotionPose.Other; }
        public void Publish(ControllerFusionPlayer player, Vector2 move, bool physics)
        {
            var f = player.Flow;
            if (previous != f.Pose) { action++; previous = f.Pose; }
            var motion = player.Motion;
            var p = motion.Position;
            var v = motion.Velocity;
            if (physics) tick++;
            // Distinguish publication phases without double-counting physics steps.
            board.Write(new F.Sample(board.Generation, 2L * Time.frameCount + (physics ? 0 : 1),
                tick, Time.timeAsDouble, F.Valid.Input | F.Valid.Motion | F.Valid.Decision | F.Valid.Presentation,
                new F.Controls(new N.Vector2(move.x, move.y), f.SprintHeld), F.Support.Unknown,
                new F.Motion(new N.Vector3(p.x,p.y,p.z), new N.Vector3(v.x,v.y,v.z), motion.Rotation.eulerAngles.y),
                new F.Decision(Map(f.Pose), action), new F.Hint((F.Carry)f.Action, f.EntrySpeed, f.Moving)));
        }
    }
}
