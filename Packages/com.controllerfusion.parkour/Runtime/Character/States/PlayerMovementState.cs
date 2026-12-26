namespace ControllerFusion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerMovementState : IState
    {
        protected PlayerMovementStateMachine stateMachine;

        protected PlayerGroundedData movementData;
        protected PlayerAirborneData airborneData;

        // Reuse the same delegates across state transitions.
        private readonly System.Action mouseMovementStartedCallback;
        private readonly System.Action movementPerformedCallback;
        private readonly System.Action movementCanceledCallback;

        public PlayerMovementState(PlayerMovementStateMachine playerMovementStateMachine)
        {
            mouseMovementStartedCallback = OnMouseMovementStarted;
            movementPerformedCallback = OnMovementPerformed;
            movementCanceledCallback = OnMovementCanceled;
            stateMachine = playerMovementStateMachine;

            movementData = stateMachine.Player.Data.GroundedData;
            airborneData = stateMachine.Player.Data.AirborneData;

            SetBaseCameraRecenteringData();

            InitializeData();
        }

        private void InitializeData()
        {
            SetBaseRotationData();
        }

        public virtual void Enter()
        {

            AddInputActionsCallbacks();
        }

        public virtual void Exit()
        {
            RemoveInputActionsCallbacks();
        }

        public virtual void HandleInput()
        {
            // Optional state-specific input processing after the shared sample.
        }

        public virtual void PhysicsUpdate()
        {
            Move();
        }

        public virtual void Update()
        {

        }

        public virtual void OnAnimationEnterEvent()
        {

        }

        public virtual void OnAnimationExitEvent()
        {

        }

        public virtual void OnAnimationTransitionEvent()
        {

        }

        public virtual void OnTriggerEnter(Collider collider)
        {
            if (collider.isTrigger && collider.TryGetComponent<SwingBar>(out _)) return;
            if (stateMachine.Player.LayerData.IsGroundLayer(collider.gameObject.layer))
            {
                OnContactWithGround(collider);
            }
        }

        public void OnTriggerExit(Collider collider)
        {
            if (collider.isTrigger && collider.TryGetComponent<SwingBar>(out _)) return;
            if (stateMachine.Player.LayerData.IsGroundLayer(collider.gameObject.layer))
            {
                OnContactWithGroundExit(collider);

                return;
            }
        }

        private void Move()
        {
            if (stateMachine.ReusableData.MovementInput == Vector2.zero || stateMachine.ReusableData.MovementSpeedModifier == 0f)
            {
                return;
            }

            Vector3 movementDirection = GetMovementInputDirection();

            float targetRotationYAngle = UpdateTargetRotation(movementDirection);

            Vector3 targetRotationDirection = GetTargetRotationDirection(targetRotationYAngle);

            float movementSpeed = GetMovementSpeed();
            if (this is PlayerRollingState roll) movementSpeed = roll.CarrySpeed(movementSpeed);

            Vector3 currentPlayerHorinzontalVelocity = GetPlayerHorizontalVelocity();

            var change = movementSpeed * targetRotationDirection - currentPlayerHorinzontalVelocity;
            if (this is PlayerDashingState && stateMachine.Player.GroundPreview != null)
            {
                change = Vector3.ClampMagnitude(change, 46f * Time.fixedDeltaTime);
                RotateTowardsTargetRotation();
            }
            else if (this is PlayerMovingState && stateMachine.Player.GroundPreview is { } preview)
            {
                change = preview.VelocityChange(this, currentPlayerHorinzontalVelocity,
                    movementSpeed * targetRotationDirection, out float? yaw);
                if (yaw.HasValue)
                {
                    stateMachine.ReusableData.DampedTargetRotationCurrentVelocity.y = 0;
                    stateMachine.ReusableData.DampedTargetRotationPassedTime.y = 0;
                    stateMachine.Player.Motor.Execute(MotionCommand.RotateTo(Quaternion.Euler(0, yaw.Value, 0)));
                }
                else RotateTowardsTargetRotation();
            }
            else
                RotateTowardsTargetRotation();
            stateMachine.Player.Motor.Execute(MotionCommand.ChangeVelocity(change));
        }

        private void UpdateTargetRotationData(float targetAngle)
        {
            stateMachine.ReusableData.CurrentTargetRotation.y = targetAngle;

            stateMachine.ReusableData.DampedTargetRotationPassedTime.y = 0f;
        }

        private float GetDirectionAngle(Vector3 direction)
        {
            float directionAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

            if (directionAngle < 0)
            {
                directionAngle += 360f;
            }

            return directionAngle;
        }
        private float AddCameraRotationToAngle(float angle)
        {
            angle += stateMachine.Player.ViewYaw;

            if (angle > 360f)
            {
                angle -= 360f;
            }

            return angle;
        }

        protected void StartAnimation(AnimationFlag flag)
        {
            stateMachine.Player.Animation.SetFlag(flag, true);
        }
        protected void StopAnimation(AnimationFlag flag)
        {
            stateMachine.Player.Animation.SetFlag(flag, false);
        }
        protected void SetBaseCameraRecenteringData()
        {
            stateMachine.ReusableData.BackwardsCameraRecenteringData = movementData.BackwardsCameraRecenteringData;
            stateMachine.ReusableData.SidewaysCameraRecenteringData = movementData.SidewaysCameraRecenteringData;
        }
        protected Vector3 GetMovementInputDirection()
        {
            return new Vector3(stateMachine.ReusableData.MovementInput.x, 0f, stateMachine.ReusableData.MovementInput.y);
        }

        protected float GetMovementSpeed(bool shouldConsiderSlopes = true)
        {
            float movementSpeed = movementData.BaseSpeed * stateMachine.ReusableData.MovementSpeedModifier;

            if (shouldConsiderSlopes)
            {
                movementSpeed *= stateMachine.ReusableData.MovementOnSlopesSpeedModifier;
            }

            return movementSpeed;
        }

        protected Vector3 GetPlayerHorizontalVelocity()
        {
            Vector3 playerHorizontalVelocity = stateMachine.Player.Motion.Velocity;

            playerHorizontalVelocity.y = 0f;

            return playerHorizontalVelocity;
        }

        protected Vector3 GetPlayerVerticalVelocity()
        {
            return new Vector3(0f, stateMachine.Player.Motion.Velocity.y, 0f);
        }

        protected void RotateTowardsTargetRotation()
        {
            float currentYAngle = stateMachine.Player.Motion.Rotation.eulerAngles.y;

            if (Mathf.Abs(Mathf.DeltaAngle(currentYAngle, stateMachine.ReusableData.CurrentTargetRotation.y)) < 0.1f)
            {
                return;
            }

            float smoothYAngle = Mathf.SmoothDampAngle(currentYAngle, stateMachine.ReusableData.CurrentTargetRotation.y, ref stateMachine.ReusableData.DampedTargetRotationCurrentVelocity.y, stateMachine.ReusableData.TimeToReachTargetRotation.y - stateMachine.ReusableData.DampedTargetRotationPassedTime.y);

            stateMachine.ReusableData.DampedTargetRotationPassedTime.y += Time.deltaTime;

            Quaternion targetRotation = Quaternion.Euler(0f, smoothYAngle, 0f);

            stateMachine.Player.Motor.Execute(MotionCommand.RotateTo(targetRotation));
        }

        protected float UpdateTargetRotation(Vector3 direction, bool shouldConsiderCameraRotation = true)
        {
            float directionAngle = GetDirectionAngle(direction);
            if (shouldConsiderCameraRotation)
            {
                directionAngle = AddCameraRotationToAngle(directionAngle);
            }

            if (directionAngle != stateMachine.ReusableData.CurrentTargetRotation.y)
            {
                UpdateTargetRotationData(directionAngle);
            }

            return directionAngle;
        }
        protected Vector3 GetTargetRotationDirection(float targetAngle)
        {
            return Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward;
        }

        protected void ResetVelocity()
        {
            stateMachine.Player.Motor.Execute(MotionCommand.SetVelocity(Vector3.zero));
        }

        protected void ResetVerticalVelocity()
        {
            Vector3 playerHorizontalVelocity = GetPlayerHorizontalVelocity();

            stateMachine.Player.Motor.Execute(MotionCommand.SetVelocity(playerHorizontalVelocity));
        }

        protected virtual void AddInputActionsCallbacks()
        {
            stateMachine.Player.Input.LookStarted += mouseMovementStartedCallback;

            stateMachine.Player.Input.MovementPerformed += movementPerformedCallback;

            stateMachine.Player.Input.MovementCanceled += movementCanceledCallback;

        }

        protected virtual void RemoveInputActionsCallbacks()
        {
            stateMachine.Player.Input.LookStarted -= mouseMovementStartedCallback;

            stateMachine.Player.Input.MovementPerformed -= movementPerformedCallback;

            stateMachine.Player.Input.MovementCanceled -= movementCanceledCallback;
        }

        protected void SetBaseRotationData()
        {
            stateMachine.ReusableData.RotationData = movementData.BaseRotationData;

            stateMachine.ReusableData.TimeToReachTargetRotation = stateMachine.ReusableData.RotationData.TargetRotationReachTime;
        }

        protected void DecelerateHrizontally()
        {
            Vector3 playerHorizontalVelocity = GetPlayerHorizontalVelocity();

            stateMachine.Player.Motor.Execute(MotionCommand.Accelerate(-playerHorizontalVelocity * stateMachine.ReusableData.MovementDecelerationForce));
        }
        protected void DecelerateVertically()
        {
            Vector3 playerVerticalVelocity = GetPlayerVerticalVelocity();

            stateMachine.Player.Motor.Execute(MotionCommand.Accelerate(-playerVerticalVelocity * stateMachine.ReusableData.MovementDecelerationForce));
        }

        protected bool IsMovingHorizontally(float miniumMagnitude = 0.1f)
        {
            Vector3 playerHorizontalVelocity = GetPlayerHorizontalVelocity();

            Vector2 playerHhorizontalMovement = new Vector2(playerHorizontalVelocity.x, playerHorizontalVelocity.z);

            return playerHhorizontalMovement.magnitude > miniumMagnitude;
        }

        protected bool IsMovingUp(float miniumVelocity = 0.1f)
        {
            return GetPlayerVerticalVelocity().y > miniumVelocity;
        }
        protected bool IsMovingDown(float miniumVelocity = 0.1f)
        {
            return GetPlayerVerticalVelocity().y < -miniumVelocity;
        }

        protected virtual void OnContactWithGround(Collider collider)
        {

        }
        protected virtual void OnContactWithGroundExit(Collider collider)
        {

        }

        protected void UpdateCameraRecenteringState(Vector2 movementInput)
        {
            if(movementInput ==  Vector2.zero) return;

            if(movementInput == Vector2.up)
            {
                DisableCameraRecentering();

                return;
            }

            float cameraVerticalAngle = stateMachine.Player.ViewPitch;

            if(cameraVerticalAngle >= 270f)
            {
                cameraVerticalAngle -= 360f;
            }

            cameraVerticalAngle = Mathf.Abs(cameraVerticalAngle);

            if(movementInput == Vector2.down)
            {
                SetCameraRecenteringState(cameraVerticalAngle, stateMachine.ReusableData.BackwardsCameraRecenteringData);

                return;
            }
            SetCameraRecenteringState(cameraVerticalAngle, stateMachine.ReusableData.SidewaysCameraRecenteringData);
        }

        protected void EnableCameraRecentering(float waitTime = -1f, float recenteringTime = -1f)
        {
            float movementSpeed = GetMovementSpeed();

            if(movementSpeed == 0f)
            {
                movementSpeed = movementData.BaseSpeed;
            }

            stateMachine.Player.CameraRig?.EnableRecentering(waitTime, recenteringTime, movementData.BaseSpeed, movementSpeed);
        }

        protected void DisableCameraRecentering()
        {
            stateMachine.Player.CameraRig?.DisableRecentering();
        }

        protected void SetCameraRecenteringState(float cameraVerticalAngle, List<PlayerCameraRecenteringData> cameraRecenteringData)
        {
            foreach (PlayerCameraRecenteringData recenteringData in cameraRecenteringData)
            {
                if (!recenteringData.IsWithinRange(cameraVerticalAngle))
                {
                    continue;
                }
                EnableCameraRecentering(recenteringData.WaitTime, recenteringData.RecenteringTime);

                return;
            }

            DisableCameraRecentering();
        }

        protected virtual void OnMovementCanceled()
        {
            DisableCameraRecentering();
        }

        private void OnMouseMovementStarted()
        {
            UpdateCameraRecenteringState(stateMachine.ReusableData.MovementInput);
        }

        protected virtual void OnMovementPerformed()
        {
            UpdateCameraRecenteringState(stateMachine.Player.Input.Movement);
        }

    }
}
