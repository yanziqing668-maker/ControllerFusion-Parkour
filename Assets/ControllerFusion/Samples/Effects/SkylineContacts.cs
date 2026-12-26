using UnityEngine;

namespace ControllerFusion.Samples
{
    // Sample after pelvis, feet and wall lean. The generated track owns this material.
    [DefaultExecutionOrder(36)]
    public sealed class SkylineContacts : MonoBehaviour
    {
        private static readonly int Runner = Shader.PropertyToID("_SkylineRunner");
        private static readonly int Left = Shader.PropertyToID("_SoleL");
        private static readonly int Right = Shader.PropertyToID("_SoleR");
        private static readonly int Torso = Shader.PropertyToID("_Chest");
        private Material surface;
        private ControllerFusionPlayer player;
        private Transform leftFoot, rightFoot, chest;
        private float wall;

        public void Bind(ControllerFusionPlayer runner, Material material)
        {
            player = runner;
            surface = material;
            var rig = runner.GetComponentInChildren<Animator>();
            leftFoot = rightFoot = chest = null;
            if (rig && rig.isHuman)
            {
                leftFoot = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = rig.GetBoneTransform(HumanBodyBones.RightFoot);
                chest = rig.GetBoneTransform(HumanBodyBones.Chest);
            }
            wall = 0;
        }

        private void LateUpdate()
        {
            if (!player || !surface) return;
            var root = player.transform.position;
            var center = root + Vector3.up * .22f;
            var torso = chest ? chest.position : root + Vector3.up * 1.2f;
            wall = Mathf.MoveTowards(wall, player.CurrentPose == MotionPose.WallRunning ? 1 : 0,
                Time.deltaTime * 12);
            surface.SetVector(Runner, new Vector4(center.x, center.y, center.z, 1));
            surface.SetVector(Torso, new Vector4(torso.x, torso.y, torso.z, wall));
            surface.SetVector(Left, leftFoot ? leftFoot.position : center);
            surface.SetVector(Right, rightFoot ? rightFoot.position : center);
        }

        private void OnDisable()
        {
            if (surface) surface.SetVector(Runner, Vector4.zero);
        }
    }
}
