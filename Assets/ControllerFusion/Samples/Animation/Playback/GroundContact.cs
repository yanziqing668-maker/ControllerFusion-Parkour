using UnityEngine;

namespace ControllerFusion.Samples
{
    // Works on the final humanoid pose only. Root and capsule remain under Motor control.
    internal sealed partial class GroundContact
    {
        internal const float CrossbarHalfSpan = .24f;
        private CrossbarTwist leftTwist, rightTwist;
        private readonly Transform root, hips, spine, chest, head, neck;
        private float loadLean, releaseHeight, releaseLean, releaseTime;
        private readonly Leg left, right;
        private readonly Transform leftHand, rightHand, leftKnuckle, rightKnuckle, leftIndex, rightIndex;
        private readonly Transform leftArm, leftElbow, rightArm, rightElbow;
        private float approach, flightAge;
        private Vector3 plant, rear;
        private Vector3 previousLeft, previousRight, previousRoot;
        private bool trackedStride;
        private bool planted, rearPlanted;
        private float release;

        private readonly FlowProfile profile;
        private readonly MotionArt art;
        internal GroundContact(Animator animator, FlowProfile profile, MotionArt art)
        {
            this.profile = profile;
            this.art = art;
            root = animator.transform;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightElbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftKnuckle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            rightKnuckle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            leftIndex = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            rightIndex = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            left = new Leg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            right = new Leg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        }

        internal void Reset()
        {
            ResetWallDrive();
            grappleWeight = 0;
            stride = default;
            trackedGrip = trackedStride = false;
            leftTwist = rightTwist = default;
            releaseTime = releaseHeight = releaseLean = loadLean = 0;
            releaseAge = approach = flightAge = 0;
            swingOffset = Vector3.zero;
            ResetFeet();
        }

        internal void ResetFeet()
        {
            planted = rearPlanted = false;
            release = 0;
        }

        // Ease the wide aerial balance pose towards the body before a short landing.
        internal void Approach(bool freeJump, bool canRelease, float verticalSpeed)
        {
            flightAge = freeJump ? flightAge + Time.deltaTime : 0;
            if (!freeJump && !canRelease) { approach = 0; return; }
            float open = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.55f, -4.1f, verticalSpeed));
            float late = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, .66f, flightAge));
            float unfold = Mathf.Max(open, late);
            float target = freeJump ? Mathf.Lerp(1, .88f, unfold) : 0;
            approach = Mathf.MoveTowards(approach, target, Time.deltaTime / .13f);
            if (approach <= 0) return;
            float weight = Mathf.SmoothStep(0, 1, approach);
            // Keep ankles on separate tracks. Open the legs before contact, while
            // the descending clip is still playing, instead of dropping the IK at impact.
            float gather = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4.5f, 1.15f, verticalSpeed));
            // Unfold into a split stance; the underlying fall loop also holds its knees high.
            float tuck = freeJump ? .56f * gather * (1 - unfold) : 0;

            if (weight > 0)
            {
                spine.rotation = Quaternion.AngleAxis((7 + 16 * tuck) * weight, root.right) * spine.rotation;
                left.Tuck(root, -1, tuck, weight, verticalSpeed);
                right.Tuck(root, 1, tuck, weight, verticalSpeed);
            }
            weight *= Mathf.Lerp(1, .25f, unfold);
            Fold(leftArm, leftElbow, leftHand, -1, weight, tuck);
            Fold(rightArm, rightElbow, rightHand, 1, weight, tuck);
        }

        private void Fold(Transform arm, Transform elbow, Transform hand, float side, float weight, float tuck)
        {
            if (!arm || !elbow || !hand) return;
            // Frame the knees with bent elbows instead of spreading both arms on descent.
            var goal = arm.position + root.right * (.09f * side)
                + root.forward * (.22f + .14f * tuck) - root.up * (.35f - .16f * tuck);
            var pole = root.right * side - root.forward - root.up * .45f;
            SolveChain(arm, elbow, hand, Vector3.Lerp(hand.position, goal, weight * .92f), false, pole, weight);
        }

        // A brake plant is temporary. Let the forward shoe return first, then the support shoe.
        internal void Support(bool braking, bool moving, float time, float delay)
        {
            if (!braking && !moving) { ResetFeet(); return; }
            if (braking)
            {
                if (time < delay) return;
                if (!planted && left.Foot.position.y - root.position.y < .17f)
                {
                    plant = left.Foot.position;
                    planted = true;
                }
                if (!rearPlanted && right.Foot.position.y - root.position.y < .15f)
                {
                    rear = right.Foot.position;
                    rearPlanted = true;
                }
                release = 0;
            }
            else if ((release += Time.deltaTime) >= .105f) { ResetFeet(); return; }

            float weight = Mathf.SmoothStep(1, 0, release / .105f);
            float front = braking ? Mathf.SmoothStep(1, 0, (time - delay - .045f) / .28f) : weight;
            float back = braking ? Mathf.SmoothStep(1, 0, (time - delay - .14f) / .28f) : weight;
            bool leftAhead = !rearPlanted || Vector3.Dot(plant - rear, root.forward) >= 0;
            float leftWeight = leftAhead ? front : back;
            float rightWeight = leftAhead ? back : front;
            if (planted && (left.Foot.position - plant).sqrMagnitude > .25f) planted = false;
            if (rearPlanted && (right.Foot.position - rear).sqrMagnitude > .25f) rearPlanted = false;
            if (planted)
            {
                // Make the extra reach of a staggered stance possible without stretching the leg.
                float reach = Mathf.Abs(Vector3.Dot(plant - root.position, root.forward));
                float crouch = Mathf.Clamp((reach - .12f) * .29f, 0, .07f);
                float drop = Mathf.Clamp(hips.position.y - root.position.y - (.90f - crouch), 0, crouch);
                hips.position -= Vector3.up * (drop * leftWeight);
                left.Solve(Vector3.Lerp(left.Foot.position, plant, leftWeight));
            }
            if (rearPlanted) right.Solve(Vector3.Lerp(right.Foot.position, rear, rightWeight));
        }

        // Limit the brief swing spike when the sprint loop hands off to hard stop.
        // Follow the authored feet again before the independent stance locks engage.
        internal void TrackStride(bool moving, bool hardStop, float time)
        {
            if (trackedStride && hardStop && time < .20f &&
                (root.position - previousRoot).sqrMagnitude < 1f)
            {
                float limit = Mathf.Lerp(12f, 26f, Mathf.SmoothStep(0, 1, (time - .10f) / .10f)) * Time.deltaTime;
                LimitSwing(left, previousLeft, limit);
                LimitSwing(right, previousRight, limit);
            }
            trackedStride = moving || (trackedStride && hardStop && time < .20f);
            previousLeft = left.Foot.position;
            previousRight = right.Foot.position;
            previousRoot = root.position;
        }

        private static void LimitSwing(Leg leg, Vector3 previous, float limit)
        {
            Vector3 delta = leg.Foot.position - previous;
            if (delta.sqrMagnitude > limit * limit)
                leg.Solve(previous + delta.normalized * limit);
        }

        // MatchTarget drives the approach to .24. Keep the wrist on the same
        // world anchor through support, then release before the landing match.
        internal void PlantVaultHand(Vector3 anchor, float phase)
        {
            if (!rightArm || !rightElbow || !rightHand || phase <= .17f || phase >= .56f) return;
            float load = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.17f, .255f, phase));
            float release = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.412f, .56f, phase));
            Vector3 error = anchor - rightHand.position;
            // A replaced clip or interrupted traversal must not pull the shoulder
            // toward a distant rail. Preserve the authored wrist orientation.
            float reach = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.18f, .36f, error.magnitude));
            float weight = load * release * reach;
            if (weight <= 0) return;
            var goal = rightHand.position + Vector3.ClampMagnitude(error, .14f) * weight;
            SolveChain(rightArm, rightElbow, rightHand, goal, true);
        }

        // Higher rails use a staggered second press. Do not stretch beyond
        // the elbow chain or place the supporting hand outside the collider.
        internal void AssistVault(Vector3 anchor, float phase, LayerMask animatorLayers)
        {
            if (!leftArm || !leftElbow || !leftHand || phase <= .13f || phase >= .57f) return;
            Vector3 goal = anchor - root.right * .39f + root.forward * .08f;
            if (!Physics.Raycast(goal + Vector3.up * .12f, Vector3.down, out var hit, .2f,
                animatorLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < .8f) return;
            float w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.13f, .32f, phase))
                * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.40f, .57f, phase));
            SolveChain(leftArm, leftElbow, leftHand, leftHand.position +
                Vector3.ClampMagnitude(goal - leftHand.position, .35f) * w, true);
        }

        internal void FreeVaultArm(float time)
        {
            // Clear the free hand while the right hand matches the sill.
            float weight = Mathf.SmoothStep(0, 1, time / .13f) * Mathf.SmoothStep(1, 0, (time - .22f) / .20f);
            if (weight <= 0 || !leftArm || !leftElbow || !leftHand) return;
            Vector3 goal = leftArm.position - root.right * .38f - root.forward * .23f;
            SolveChain(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position, goal, weight * .75f), false);
        }

        internal void StepOnWall(PlayerHangingState hang)
        {
            if (hang == null) return;
            float t = hang.Progress;
            float press = FlowProfile.Envelope(profile.handPress, t);
            // Reach, load both palms, then bring the chest over the edge before toe support.
            float drive = Mathf.SmoothStep(0, 1, t / .32f) * Mathf.SmoothStep(1, 0, (t - .42f) / .34f);
            spine.rotation = Quaternion.AngleAxis(9f * drive, root.right) * spine.rotation;
            ShiftPelvis(-.065f * drive);
            Vector3 edge = hang.Edge + Vector3.up * .055f;
            // Put the lead shoe over the lip before the trailing leg starts its run cycle.
            float plant = FlowProfile.Envelope(profile.leadFoot, t);
            if (plant > 0)
            {
                Vector3 toe = hang.Edge + root.right * .14f - hang.WallNormal * .13f + Vector3.up * .115f;
                ShiftPelvis(-.13f * plant);
                spine.rotation = Quaternion.AngleAxis(8 * plant, root.right) * spine.rotation;
                right.Solve(Vector3.Lerp(right.Foot.position, toe, plant));
            }
            // Solve hands last so moving the pelvis cannot drag them off the ledge.
            SolveChain(rightArm, rightElbow, rightHand,
                Vector3.Lerp(rightHand.position, edge + root.right * .20f, press), false);
            SolveChain(leftArm, leftElbow, leftHand,
                Vector3.Lerp(leftHand.position, edge - root.right * .20f, press * .88f), false);
            ClearWallFoot(left, hang);
            ClearWallFoot(right, hang);
        }

        private static void ClearWallFoot(Leg leg, PlayerHangingState hang)
        {
            Vector3 foot = leg.Foot.position;
            float gap = Vector3.Dot(foot - hang.Edge, hang.WallNormal);
            if (gap < .11f && foot.y < hang.Edge.y + .1f)
            {
                if (hang.Progress < .67f) foot += hang.WallNormal * (.11f - gap);
                else foot.y = hang.Edge.y + .1f;
                leg.Solve(foot);
            }
        }

        internal void Corner(float bank, float brake)
        {
            // A brief low sweep at the pivot. Keep the arc turn upright.
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, .97f, brake));
            if (spine)
                spine.rotation = Quaternion.AngleAxis(-bank * (19f + 26f * reach), root.forward)
                    * Quaternion.AngleAxis(brake * 16f + reach * 24f, root.right) * spine.rotation;
            float extra = Mathf.Clamp(hips.position.y - root.position.y - .56f, 0, .26f);
            ShiftPelvis(-.115f * brake - .045f * Mathf.Abs(bank) - extra * reach);
            if (reach <= 0) return;
            Transform shoulder = bank > 0 ? rightArm : leftArm;
            Transform elbow = bank > 0 ? rightElbow : leftElbow;
            Transform wrist = bank > 0 ? rightHand : leftHand;
            if (!shoulder || !elbow || !wrist) return;
            Vector3 target = shoulder.position + root.right * (Mathf.Sign(bank) * .09f);
            target.y = root.position.y + .10f;
            SolveChain(shoulder, elbow, wrist, Vector3.Lerp(wrist.position, target, reach), false);
        }

        internal void ResumeRun()
        {
            // Use the final pose captured in LateUpdate before Animator rebinds.
            releaseLean = loadLean;
            releaseTime = .17f;
        }

        internal void Release(bool moving)
        {
            if (!moving) releaseTime = 0;
            if (releaseTime <= 0) return;
            releaseTime = Mathf.Max(0, releaseTime - Time.deltaTime);
            float weight = Mathf.SmoothStep(0, 1, releaseTime / .17f);
            ShiftPelvis(Mathf.Clamp(releaseHeight - (hips.position.y - root.position.y), -.2f, .1f) * weight);
            Lean(releaseLean * weight);
        }

        private void Lean(float degrees)
        {
            loadLean = degrees;
            if (spine) spine.rotation = Quaternion.AngleAxis(degrees, root.right) * spine.rotation;
        }

        private void ShiftPelvis(float distance)
        {
            if (Mathf.Abs(distance) < .0001f) return;
            var l = left.Foot.position;
            var r = right.Foot.position;
            hips.position += Vector3.up * distance;
            left.Solve(l);
            right.Solve(r);
        }

        internal void Absorb(float time, float speed)
        {
            if (time >= .60f) { loadLean = 0; return; }
            float load = Mathf.InverseLerp(1, 8.6f, speed);
            float compression = Mathf.SmoothStep(0, 1, time / .15f);
            float extension = Mathf.SmoothStep(0, 1, (time - .19f) / .41f);
            float depth = Mathf.Lerp(.125f, .245f, load) * compression * (1 - extension);
            // Shape one continuous dip across the native landing and the idle fade.
            float height = hips.position.y - root.position.y;
            float correction = Mathf.Clamp(.899f - depth - height, -.19f, .14f);
            float envelope = Mathf.SmoothStep(0, 1, time / .09f)
                * Mathf.SmoothStep(1, 0, (time - .48f) / .12f);
            ShiftPelvis(correction * envelope);
            Lean(Mathf.Lerp(7, 22, load) * compression * (1 - extension));
            releaseHeight = hips.position.y - root.position.y;
        }

        internal void Drive(float age, float power)
        {
            float load = Mathf.SmoothStep(0, 1, age / .09f);
            float extend = Mathf.SmoothStep(1, 0, (age - .105f) / .285f);
            float drive = power * load * extend;
            ShiftPelvis(-.085f * drive);
            if (spine) spine.rotation = Quaternion.AngleAxis(14f * drive, root.right) * spine.rotation;
        }

        internal void Cushion(float weight)
        {
            float height = hips.position.y - root.position.y;
            ShiftPelvis(Mathf.Clamp(.705f - height, -.20f, 0f) * weight);
            if (spine) spine.rotation = Quaternion.AngleAxis(10f * weight, root.right) * spine.rotation;
        }

        // Feet keep their authored sole orientation. Wrists follow the forearm.
        private static Vector3 ReachError(Transform shoulder, Transform elbow, Transform wrist, Vector3 goal)
        {
            float length = Vector3.Distance(shoulder.position, elbow.position) +
                Vector3.Distance(elbow.position, wrist.position) - .018f;
            var delta = goal - shoulder.position;
            return delta - Vector3.ClampMagnitude(delta, length);
        }

        Vector3 previousLeftWrist, previousRightWrist;
        bool trackedGrip;

        // Carry the release in root-relative world space. The body can rotate freely
        // while each wrist catches up to its animation without stretching the arm.
        float releaseAge;
        internal void ReleaseHands(bool attached, bool inAir)
        {
            releaseAge = attached ? 0 : releaseAge + Time.deltaTime;
            if (!attached && (!trackedGrip || !inAir || releaseAge >= .27f))
            {
                trackedGrip = false;
                return;
            }
            if (!attached)
            {
                float limit = Time.deltaTime * Mathf.Lerp(16, 32, Mathf.InverseLerp(.14f, .27f, releaseAge));
                FollowWrist(leftArm, leftElbow, leftHand, root.position + previousLeftWrist, limit);
                FollowWrist(rightArm, rightElbow, rightHand, root.position + previousRightWrist, limit);
            }
            previousLeftWrist = leftHand.position - root.position;
            previousRightWrist = rightHand.position - root.position;
            trackedGrip = true;
        }

        static void FollowWrist(Transform arm, Transform elbow, Transform hand, Vector3 last, float limit)
        {
            if ((hand.position - last).sqrMagnitude <= limit * limit) return;
            SolveChain(arm, elbow, hand, Vector3.MoveTowards(last, hand.position, limit), true);
        }

        internal void PreparePole(Vector3 target, bool rightSide, float weight)
        {
            // A distant target can fully extend a short arm at a small position weight.
            // Blend the solved rotations instead, including the elbow hint.
            var arm = rightSide ? rightArm : leftArm;
            var elbow = rightSide ? rightElbow : leftElbow;
            var startArm = arm.localRotation;
            var startElbow = elbow.localRotation;
            ReachPole(target, rightSide, 1);
            arm.localRotation = Quaternion.Slerp(startArm, arm.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(startElbow, elbow.localRotation, weight);
        }

        private void ReachPole(Vector3 target, bool rightSide, float weight)
        {
            var hand = rightSide ? rightHand : leftHand;
            SolveChain(rightSide ? rightArm : leftArm, rightSide ? rightElbow : leftElbow,
                hand, Vector3.Lerp(hand.position, target, weight), false, -root.forward, .8f);
        }

        // Unwind the last part of the twist before attachment. The shoulder line and
        // spine define the visible torso frame even when the rig's local axes differ.
        internal void PrepareCrossbar(Vector3 anchor, Vector3 rightAxis, float weight)
        {
            var chest = (leftArm.position + rightArm.position) * .5f - hips.position;
            var front = Vector3.Cross(rightArm.position - leftArm.position, chest);
            if (spine && front.sqrMagnitude > .00001f)
            {
                var forward = Vector3.Cross(rightAxis, Vector3.up);
                var ready = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(14, 0, 0);
                var turn = ready * Quaternion.Inverse(Quaternion.LookRotation(front, chest));
                turn = Quaternion.RotateTowards(Quaternion.identity, turn, 105f);
                hips.rotation = Quaternion.Slerp(Quaternion.identity, turn, .55f * weight) * hips.rotation;
                spine.rotation = Quaternion.Slerp(Quaternion.identity, turn, .45f * weight) * spine.rotation;
            }
            PrepareHand(leftArm, leftElbow, leftHand, -1);
            PrepareHand(rightArm, rightElbow, rightHand, 1);

            // Aim within the available arm length. Reaching straight at a distant
            // point would collapse both wrists onto the centre of a side-on torso.
            void PrepareHand(Transform arm, Transform elbow, Transform hand, int side)
            {
                float length = Vector3.Distance(arm.position, elbow.position)
                    + Vector3.Distance(elbow.position, hand.position);
                var delta = anchor + rightAxis * (side * CrossbarHalfSpan) - arm.position;
                float lateral = Mathf.Clamp(Vector3.Dot(delta, rightAxis), -.45f * length, .45f * length);
                var lift = Vector3.ProjectOnPlane(delta, rightAxis).normalized;
                var offset = lift * Mathf.Sqrt(length * length - lateral * lateral) + rightAxis * lateral;
                var goal = arm.position + offset;
                SolveChain(arm, elbow, hand, Vector3.Lerp(hand.position, goal, weight), false,
                    (-root.forward + rightAxis * (.3f * side)).normalized, .8f);
            }
        }

        // Lead with the support shoulder while the pelvis still follows the jump.
        internal void SecurePole(Vector3 grip, bool rightSide, float age)
        {
            var arm = rightSide ? rightArm : leftArm;
            var elbow = rightSide ? rightElbow : leftElbow;
            var hand = rightSide ? rightHand : leftHand;
            var inward = Vector3.ProjectOnPlane(grip - root.position, Vector3.up).normalized;
            var wrist = grip - inward * .085f - root.forward * .06f;
            float take = Mathf.SmoothStep(0, 1, age / .066f);
            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .185f, age));
            var delta = ReachError(arm, elbow, hand, wrist);
            var lean = Quaternion.FromToRotation(arm.position - spine.position,
                arm.position - spine.position + delta);
            spine.rotation = Quaternion.RotateTowards(Quaternion.identity, lean, 24 * take * fade) * spine.rotation;
            hips.position += Vector3.ClampMagnitude(ReachError(arm, elbow, hand, wrist), .26f) * (take * fade);
            PoleHand(arm, elbow, hand, rightSide ? rightKnuckle : leftKnuckle,
                wrist, grip - root.forward * .06f, (.72f + .28f * take) * fade);
        }

        internal void PrepareRoll(float load,float side)
        {
            // Gather over the leading shoulder, keeping both feet free until impact.
            hips.rotation=Quaternion.AngleAxis(12*load,root.right)*hips.rotation;
            spine.localRotation*=Quaternion.Euler(9*load,side*6*load,0);
            var reach=root.forward*.33f-Vector3.up*.47f;
            ReachPole(leftArm.position+reach-root.right*.15f,false,load*.62f);
            ReachPole(rightArm.position+reach+root.right*.15f,true,load*.62f);
        }

        internal void OpenDive(float weight, float side)
        {
            // Straighten both legs and sweep the arms back. Mirror the shoulder lead.
            hips.rotation = Quaternion.AngleAxis(27 * weight, root.right) * hips.rotation;
            spine.localRotation *= Quaternion.Euler(-13 * weight, 12 * side * weight, 0);
            var trail = -Vector3.up - root.forward * .53f;
            left.Trail((trail - root.right * .14f).normalized, root.forward, weight, .035f);
            right.Trail((trail + root.right * .14f).normalized, root.forward, weight, .035f);
            ReachPole(leftArm.position - root.right * .48f - root.forward * .40f + Vector3.up * (.14f * side), false, weight);
            ReachPole(rightArm.position + root.right * .48f - root.forward * .40f - Vector3.up * (.14f * side), true, weight);
        }

        internal void DriveOut(float weight, float side)
        {
            spine.localRotation *= Quaternion.Euler(16 * weight, side * 15 * weight, 0);
            var lead = side > 0 ? leftArm : rightArm;
            ReachPole(lead.position + root.forward * .39f - Vector3.up * .34f, side < 0, weight * .85f);
            var rear = side > 0 ? rightArm : leftArm;
            ReachPole(rear.position - root.forward * .52f - Vector3.up * .15f, side > 0, weight * .85f);
        }

        internal void FlightAccent(float weight, float side)
        {
            // Open into a split, then gather before the landing solver takes over.
            float yaw = side * weight;
            hips.rotation = Quaternion.AngleAxis(25 * yaw, Vector3.up) * hips.rotation;
            spine.localRotation *= Quaternion.Euler(17 * weight, -12 * yaw, 0);
            left.Trail((-Vector3.up + root.forward * (.58f * side) - root.right * .43f).normalized,
                root.forward, weight, side > 0 ? .18f : .04f);
            right.Trail((-Vector3.up - root.forward * (.58f * side) + root.right * .43f).normalized,
                root.forward, weight, side < 0 ? .18f : .04f);
            ReachPole(leftArm.position - root.right * .63f + Vector3.up * (.22f * side), false, weight);
            ReachPole(rightArm.position + root.right * .63f - Vector3.up * (.22f * side), true, weight);
        }

        internal void HoldPole(Vector3 leftGoal, Vector3 rightGoal, float weight, float age, float phase, float drive)
        {
            var mid = (leftGoal + rightGoal) * .5f;
            var inward = Vector3.ProjectOnPlane(mid - root.position, Vector3.up).normalized;
            var shoulders = (leftArm.position + rightArm.position) * .5f;
            var origin = hips.position;
            // The pole-side arm carries the load. Opposite shoulder and knee counterbalance.
            bool useRight = Vector3.Dot(root.right, inward) > 0;
            float side = useRight ? 1 : -1;
            // Shoulder leads the trailing legs, with a quick load even on a short orbit.
            float cycle = phase + .45f * Mathf.Sin(phase);
            float load = Mathf.Sin(cycle - .35f);
            float sweep = Mathf.Cos(cycle);
            float gather = 1 - Mathf.SmoothStep(0, 1, age / .31f);
            float coil = Mathf.Sin(drive * Mathf.PI);
            var axis = (inward + Vector3.up * (.30f + .12f * load + .27f * gather - .12f * drive)
                + root.forward * (.13f + .15f * sweep + .08f * coil)).normalized;
            var lean = Quaternion.FromToRotation(shoulders - origin, axis);
            hips.rotation = Quaternion.Slerp(Quaternion.identity, lean, weight) * hips.rotation;
            hips.position = Vector3.Lerp(origin, mid - axis * (1.02f - .08f * load - .16f * gather), weight);
            if (spine) spine.rotation = Quaternion.AngleAxis(side * (11 + 8 * sweep) * weight, axis) * spine.rotation;

            if (neck && head)
            {
                // Move the head away from the supporting shoulder while preserving gaze.
                var gaze = head.rotation;
                var away = head.position - (useRight ? rightArm : leftArm).position;
                var tilt = Quaternion.FromToRotation(head.position - neck.position, away);
                neck.rotation = Quaternion.RotateTowards(Quaternion.identity, tilt, 15f * weight) * neck.rotation;
                head.rotation = Quaternion.Slerp(gaze, head.rotation, .22f);
            }
            if (head)
                head.rotation *= Quaternion.Euler(-5 * weight, -side * 3 * weight, side * 4 * weight);
            var arm = useRight ? rightArm : leftArm;
            var elbow = useRight ? rightElbow : leftElbow;
            var hand = useRight ? rightHand : leftHand;
            var grip = useRight ? rightGoal : leftGoal;
            var wrist = grip - inward * .085f - root.forward * .06f;
            hips.position += ReachError(arm, elbow, hand, wrist) * weight;
            swingOffset = hips.position - origin;
            PoleHand(arm, elbow, hand, useRight ? rightKnuckle : leftKnuckle, wrist, grip - root.forward * .06f, weight);

            var freeArm = useRight ? leftArm : rightArm;
            var freeElbow = useRight ? leftElbow : rightElbow;
            var freeHand = useRight ? leftHand : rightHand;
            float reach = Vector3.Distance(freeArm.position, freeElbow.position) + Vector3.Distance(freeHand.position, freeElbow.position);
            // Keep the reaching arm outside the torso. Sweep a small cone at the shoulder.
            float swing = cycle - .85f;
            var direction = (-inward * .26f + root.forward * (.48f * Mathf.Cos(swing) - .62f + .36f * drive)
                + Vector3.up * (.90f + .32f * Mathf.Sin(swing))).normalized;
            var target = freeArm.position + direction * reach * (.985f + .01f * sweep);
            SolveChain(freeArm, freeElbow, freeHand, Vector3.Lerp(freeHand.position, target, weight),
                false, -root.forward, .94f);

            // Keep the legs in separate lanes even when the ankle arcs reverse.
            float pump = Mathf.Sin(cycle - 1.3f);
            var lower = (-inward - Vector3.up * (.49f + .29f * pump + .32f * gather) - root.forward * (.21f + .19f * sweep - .29f * drive)).normalized;
            var upper = (-inward + Vector3.up * (.10f + .22f * sweep - .38f * gather) + root.forward * (.22f + .14f * pump + .22f * drive)).normalized;
            PoleOrbit(useRight, inward, age, phase, drive, weight, lower, upper,
                .10f + .065f * sweep + .20f * coil + .10f * gather,
                .12f - .075f * pump + .13f * coil + .13f * gather);
        }

        static void PoleHand(Transform arm, Transform elbow, Transform hand, Transform finger,
            Vector3 wrist, Vector3 goal, float weight)
        {
            SolveChain(arm, elbow, hand, Vector3.Lerp(hand.position, wrist, weight), false, Vector3.down, .92f * weight);
            if (finger)
            {
                var turn = Quaternion.FromToRotation(finger.position - hand.position, goal - wrist);
                hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * hand.rotation;
            }
        }

        Vector3 swingOffset;

        internal void ReleaseSwing(float weight)
        {
            if (weight <= 0) swingOffset = Vector3.zero;
            else hips.position += swingOffset * Mathf.SmoothStep(0, 1, weight);
        }

        // Blender-authored ankle coordinates in the moving tangent/down plane.
        // Each column is normalised to leg length, so the same timing fits different avatars.
        [System.Serializable]
        sealed class BarKick
        {
            public Vector4[] keys=null;
            public static BarKick Load()
            {
                var asset=Resources.Load<TextAsset>("BarKick");
                var data=asset ? JsonUtility.FromJson<BarKick>(asset.text) : null;
                return data?.keys?.Length==142 ? data : null;
            }
            Vector4 Sample(float at)
            {
                int index=Mathf.FloorToInt(at);
                return Vector4.Lerp(keys[index],keys[Mathf.Min(index+1,141)],at-index);
            }
            public Vector4 Evaluate(float phase,float drive)
            {
                var swing=Sample(120*Mathf.Repeat(phase/(2*Mathf.PI),1));
                var kick=Sample(121+20*Mathf.Clamp01(drive));
                return Vector4.Lerp(swing,kick,Mathf.SmoothStep(0,1,drive/.30f));
            }
        }
        readonly BarKick kick=BarKick.Load();

        internal void SwingPose(GripTimeline.Pose pose, Vector3 pivot)
        {
            float weight = (float)pose.Load;
            float drive = (float)pose.Extension;
            float phase = (float)pose.Shoulder;
            // The Motor follows the foot arc. Align the whole body along its radius
            // before solving the arms, otherwise the shoulders lag behind at both ends.
            // Let the shoulders lead the pelvis through the bottom of each swing.
            var axis = (pivot - root.position).normalized;
            axis = Quaternion.AngleAxis((10f - 16f * drive) * Mathf.Cos(phase), root.right) * axis;
            float cycle=phase-.16f;
            float coil=Mathf.Sin(Mathf.PI*Mathf.Clamp01(drive/.65f));
            float curl=weight*(Mathf.Sin(cycle*2)*7f+11f*coil-5f*drive);
            spine.rotation=Quaternion.AngleAxis(curl,root.right)*spine.rotation;
            var shoulders = (leftArm.position + rightArm.position) * .5f;
            var rotation = Quaternion.FromToRotation(shoulders - hips.position, axis);
            hips.rotation = Quaternion.Slerp(Quaternion.identity, rotation, weight) * hips.rotation;
            var origin = hips.position;
            hips.position = Vector3.Lerp(origin, pivot - axis * 1.04f, weight);
            var l = WristGoal(pivot - root.right * CrossbarHalfSpan, leftHand, leftKnuckle);
            var r = WristGoal(pivot + root.right * CrossbarHalfSpan, rightHand, rightKnuckle);
            var offset = ReachError(leftArm, leftElbow, leftHand, l);
            offset += ReachError(rightArm, rightElbow, rightHand, r - offset);
            offset += ReachError(leftArm, leftElbow, leftHand, l - offset);
            hips.position += offset * weight;
            swingOffset = hips.position - origin;
            // Feet trail the shoulders, gather under the bar and kick through at release.
            var tangent = Vector3.Cross(root.right, axis).normalized;
            if(kick!=null)
            {
                var sample=kick.Evaluate(cycle,drive);
                left.Sweep(axis,tangent,root.right,-1,sample.x,sample.y,weight);
                right.Sweep(axis,tangent,root.right,1,sample.z,sample.w,weight);
                return;
            }
            left.Pump(axis, tangent, root.right, -1, (float)pose.LeftLeg, weight, drive);
            right.Pump(axis, tangent, root.right, 1, (float)pose.RightLeg, weight, drive);
        }

        internal void FollowThrough(float age, bool pole, float side)
        {
            // Apply locally so the legs can finish the push while the body starts its spin.
            float pulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .31f));
            float lag = Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - .05f) / .31f));
            left.Recoil(side < 0 ? pulse : lag, pole);
            right.Recoil(side < 0 ? lag : pulse, pole);
            if (spine) spine.localRotation *= Quaternion.Euler(-9 * pulse, side * 7 * lag, 0);
        }

        Vector3 WristGoal(Vector3 center, Transform hand, Transform knuckle) =>
            !knuckle ? center : center + Vector3.up * .062f -
                (root.forward + Vector3.up).normalized * Vector3.Distance(knuckle.position, hand.position);

        internal void GripCrossbar(Vector3 point, float weight, float style, long life)
        {
            Grip(leftArm, leftElbow, leftHand, leftKnuckle, leftIndex, point - root.right * CrossbarHalfSpan, 1, weight * (1 - Mathf.Max(0, style)));
            Grip(rightArm, rightElbow, rightHand, rightKnuckle, rightIndex, point + root.right * CrossbarHalfSpan, -1, weight * (1 + Mathf.Min(0, style)));
            if (Mathf.Abs(style) > .001f)
            {
                var free = style > 0 ? leftArm : rightArm;
                var elbow = style > 0 ? leftElbow : rightElbow;
                var sweep = Quaternion.FromToRotation(elbow.position - free.position,
                    -root.right * Mathf.Sign(style) - root.forward * .65f - Vector3.up * .35f);
                free.rotation = Quaternion.Slerp(Quaternion.identity, sweep, Mathf.Abs(style) * weight) * free.rotation;
            }
            if (style <= 0) leftTwist.Apply(leftArm, leftElbow, leftHand, life);
            else leftTwist = default;
            if (style >= 0) rightTwist.Apply(rightArm, rightElbow, rightHand, life);
            else rightTwist = default;
        }

        // The fitted knuckle sits 6.2 cm above the axis. Allow for the rail radius
        // and test the supporting hand only when the other arm is styling out.
        internal Vector3? CrossbarTouch(Vector3 center, float style)
        {
            var span = root.right * CrossbarHalfSpan;
            float l = style > .5f ? float.PositiveInfinity :
                ((leftKnuckle ? leftKnuckle : leftHand).position - (center - span)).sqrMagnitude;
            float r = style < -.5f ? float.PositiveInfinity :
                ((rightKnuckle ? rightKnuckle : rightHand).position - (center + span)).sqrMagnitude;
            if (Mathf.Min(l, r) > .09f * .09f) return null;
            return l <= r ? center - span : center + span;
        }

        void Grip(Transform arm, Transform elbow, Transform hand, Transform knuckle, Transform index,
            Vector3 center, float side, float weight)
        {
            if (!knuckle || !index)
            {
                SolveChain(arm, elbow, hand, Vector3.Lerp(hand.position, center, weight), false);
                return;
            }
            // Fit the knuckle over the 9 cm rail, keeping the index towards the centre.
            var palm = knuckle.position - hand.position;
            var lateral = Vector3.ProjectOnPlane(index.position - knuckle.position, palm);
            var basis = Quaternion.LookRotation(palm, lateral);
            var direction = (root.forward + Vector3.up).normalized;
            var rotation = Quaternion.LookRotation(direction, root.right * side) * Quaternion.Inverse(basis) * hand.rotation;
            var target = WristGoal(center, hand, knuckle);
            SolveChain(arm, elbow, hand, Vector3.Lerp(hand.position, target, weight), false);
            hand.rotation = Quaternion.Slerp(hand.rotation, rotation, weight);
        }

        internal void HoldBar(Vector3 point, Vector3 right, float weight)
        {
            SolveChain(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position, point - right * CrossbarHalfSpan, weight), false);
            SolveChain(rightArm, rightElbow, rightHand, Vector3.Lerp(rightHand.position, point + right * CrossbarHalfSpan, weight), false);
        }

        private static void SolveChain(Transform baseBone, Transform joint, Transform tip, Vector3 point, bool preserveRotation, Vector3 pole = default, float guidance = 0)
        {
            Vector3 upper = joint.position - baseBone.position;
            Vector3 lower = tip.position - joint.position;
            Vector3 delta = point - baseBone.position;
            float a = upper.magnitude, b = lower.magnitude;
            if (a < .001f || b < .001f || delta.sqrMagnitude < .0001f) return;
            Vector3 axis = delta.normalized;
            float reach = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            Vector3 bend = preserveRotation ? Vector3.ProjectOnPlane(upper, (tip.position - baseBone.position).normalized) : upper;
            if (guidance > 0)
                bend = Vector3.Slerp(bend.normalized, pole, guidance);
            bend = Vector3.ProjectOnPlane(bend, axis);
            if (bend.sqrMagnitude < .000001f) return;
            float along = (a * a - b * b + reach * reach) / (2 * reach);
            Vector3 knee = axis * along + bend.normalized * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            Quaternion orientation = tip.rotation;
            baseBone.rotation = Quaternion.FromToRotation(upper, knee) * baseBone.rotation;
            joint.rotation = Quaternion.FromToRotation(tip.position - joint.position, axis * reach - knee) * joint.rotation;
            if (preserveRotation) tip.rotation = orientation;
        }

        private sealed class Leg
        {
            private readonly Transform thigh, shin;
            internal Transform Thigh => thigh;
            internal readonly Transform Foot;

            internal Leg(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end)
            {
                thigh = animator.GetBoneTransform(upper);
                shin = animator.GetBoneTransform(lower);
                Foot = animator.GetBoneTransform(end);
            }

            internal void Trail(Vector3 direction, Vector3 forward, float weight, float fold)
            {
                float length = Vector3.Distance(thigh.position, shin.position) + Vector3.Distance(shin.position, Foot.position);
                var goal = thigh.position + length * direction * (1 - fold);
                SolveChain(thigh, shin, Foot, Vector3.Lerp(Foot.position, goal, weight), false, (Vector3.up + forward * .7f).normalized, .85f);
            }

            internal void Recoil(float pulse, bool pole)
            {
                thigh.localRotation *= Quaternion.Euler((pole ? 24 : 17) * pulse, 0, 0);
                shin.localRotation *= Quaternion.Euler(-24 * pulse, 0, 0);
            }

            internal void Sweep(Vector3 axis, Vector3 tangent, Vector3 right, float side,
                float forward, float down, float weight)
            {
                float length=Vector3.Distance(thigh.position,shin.position)+Vector3.Distance(shin.position,Foot.position);
                var reach=Vector3.ClampMagnitude(tangent*forward-axis*down+right*(side*.105f),.991f);
                var goal=thigh.position+reach*length;
                var pole=Vector3.ProjectOnPlane(tangent+right*(side*.14f),reach).normalized;
                SolveChain(thigh,shin,Foot,Vector3.Lerp(Foot.position,goal,weight),false,pole,weight);
            }

            internal void Pump(Vector3 axis, Vector3 tangent, Vector3 right, float side,
                float phase, float weight, float drive)
            {
                float beat = Mathf.Cos(phase - .22f);
                float coil = Mathf.Sin(Mathf.PI * drive);
                float sweep = -.46f * beat + .24f * Mathf.Sin(phase * 2) + .83f * drive;
                float spread = .15f + .105f * coil + .055f * beat * beat;
                float fold = .14f + .10f * beat + .22f * coil - .17f * drive;
                var direction = (-axis + tangent * (sweep + side * (.16f + .15f * coil)) + right * (spread * side)).normalized;
                // The swing rotates through vertical. World up can project behind the knee.
                // Guide in the moving sagittal plane, with a small outward bias per leg.
                float compression = Mathf.Clamp(fold + side * (.04f + .07f * coil), .065f, .49f);
                float length = Vector3.Distance(thigh.position, shin.position) + Vector3.Distance(shin.position, Foot.position);
                var goal = thigh.position + length * direction * (1 - compression);
                var pole = Vector3.ProjectOnPlane(tangent + right * (side * .14f), direction).normalized;
                SolveChain(thigh, shin, Foot, Vector3.Lerp(Foot.position, goal, weight), false, pole, weight);
            }

            internal void Tuck(Transform root, float side, float tuck, float weight, float verticalSpeed)
            {
                float length = Vector3.Distance(thigh.position, shin.position) + Vector3.Distance(shin.position, Foot.position);
                float descend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, -5, verticalSpeed));
                float brace = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-5, -10, verticalSpeed));
                float stride = Mathf.Lerp(side < 0 ? .16f : -.24f, side < 0 ? .32f : -.37f, descend);
                stride *= 1 - .6f * brace;
                float drop = Mathf.Lerp(side < 0 ? .90f : .78f, side < 0 ? .38f : .48f, tuck);
                drop = Mathf.Lerp(drop, side < 0 ? .91f : .86f, brace);
                var goal = thigh.position + length * (root.forward * Mathf.Lerp(stride, .06f + stride * .45f, tuck)
                    + root.right * (.055f * side) - root.up * drop);
                var pole = root.forward + root.right * (.19f * side);
                SolveChain(thigh, shin, Foot, Vector3.Lerp(Foot.position, goal, weight), true, pole, weight);
            }

            internal void Solve(Vector3 point)
            {
                SolveChain(thigh, shin, Foot, point, true);
            }

            internal void PlaceInFlight(Vector3 offset, Vector3 knee, float weight)
            {
                float length = Vector3.Distance(thigh.position, shin.position) + Vector3.Distance(shin.position, Foot.position);
                var reach = Vector3.ClampMagnitude(offset, .985f) * length;
                var to = Vector3.Slerp(Foot.position - thigh.position, reach, weight);
                SolveChain(thigh, shin, Foot, thigh.position + to, false, knee.normalized, weight);
            }
        }
    }
}
