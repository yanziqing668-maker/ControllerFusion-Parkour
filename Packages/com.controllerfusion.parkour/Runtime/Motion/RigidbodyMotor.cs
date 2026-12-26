using System;
using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Applies requests at their call site, preserving Unity's force and rotation semantics.</summary>
    public sealed class RigidbodyMotor
    {
        private readonly Rigidbody body;
        private bool drivingPose;
        private bool previousIsKinematic;
        private bool previousUseGravity;

        public RigidbodyMotor(Rigidbody body)
        {
            if (body == null)
            {
                throw new ArgumentNullException(nameof(body));
            }
            this.body = body;
        }

        public void Execute(MotionCommand command)
        {
            if (drivingPose && command.Kind != MotionCommandKind.MovePose)
                return;

            switch (command.Kind)
            {
                case MotionCommandKind.None:
                    break;
                case MotionCommandKind.SetVelocity:
                    body.velocity = command.Vector;
                    break;
                case MotionCommandKind.ChangeVelocity:
                    body.AddForce(command.Vector, ForceMode.VelocityChange);
                    break;
                case MotionCommandKind.Accelerate:
                    body.AddForce(command.Vector, ForceMode.Acceleration);
                    break;
                case MotionCommandKind.RotateTo:
                    body.MoveRotation(command.Rotation);
                    break;
                case MotionCommandKind.MovePose:
                    if (drivingPose)
                    {
                        body.MovePosition(command.Vector);
                        body.MoveRotation(command.Rotation);
                    }
                    break;
            }
        }

        public bool TryResetPreviewPose(Vector3 position, Quaternion rotation)
        {
            if (drivingPose || body.isKinematic) return false;
            body.velocity = body.angularVelocity = Vector3.zero;
            body.position = position;
            body.rotation = rotation;
            return true;
        }

        public bool BeginPoseControl()
        {
            if (drivingPose)
                return false;

            previousIsKinematic = body.isKinematic;
            previousUseGravity = body.useGravity;

            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.useGravity = false;
            body.isKinematic = true;
            drivingPose = true;
            return true;
        }

        public void EndPoseControl()
        {
            if (!drivingPose)
                return;

            drivingPose = false;
            body.isKinematic = previousIsKinematic;
            body.useGravity = previousUseGravity;

            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        public MotionSnapshot CaptureSnapshot()
        {
            return new MotionSnapshot(body.position, body.velocity, body.rotation);
        }
    }
}
