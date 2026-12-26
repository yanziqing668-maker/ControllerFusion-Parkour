using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ControllerFusion.Tests
{
    public sealed class RigidbodyMotorTests
    {
        private const float Tolerance = 0.0001f;
        private Scene scene;
        private GameObject owner;
        private Rigidbody body;
        private RigidbodyMotor motor;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Assert.That(scene.GetPhysicsScene(), Is.Not.EqualTo(Physics.defaultPhysicsScene),
                    "Motor tests must not simulate the user's physics scene.");
                owner = EditorUtility.CreateGameObjectWithHideFlags("Motor test body", HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(owner, scene);
                body = owner.AddComponent<Rigidbody>();
                body.useGravity = false;
                body.drag = 0f;
                body.angularDrag = 0f;
                body.mass = 7f;
                motor = new RigidbodyMotor(body);
            }
            catch
            {
                ClosePreviewScene();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            ClosePreviewScene();
        }

        [Test]
        public void HorizontalVelocityCorrection_PreservesVerticalVelocity()
        {
            body.velocity = new Vector3(1f, 4f, -2f);

            motor.Execute(MotionCommand.ChangeVelocity(new Vector3(2f, 0f, 7f)));
            Simulate(0.02f);

            AssertVector(body.velocity, new Vector3(3f, 4f, 5f));
        }

        [Test]
        public void MovementAndLiftInSameStep_AccumulateWithoutOverwritingEachOther()
        {
            body.velocity = new Vector3(1f, -3f, 2f);

            motor.Execute(MotionCommand.ChangeVelocity(new Vector3(4f, 0f, -3f)));
            motor.Execute(MotionCommand.ChangeVelocity(new Vector3(0f, 5f, 0f)));
            Simulate(0.02f);

            AssertVector(body.velocity, new Vector3(5f, 2f, -1f));
        }

        [Test]
        public void SetVelocity_ReplacesAllComponentsImmediately()
        {
            body.velocity = new Vector3(2f, 6f, -3f);

            motor.Execute(MotionCommand.SetVelocity(new Vector3(0f, 0f, 10f)));

            AssertVector(body.velocity, new Vector3(0f, 0f, 10f));
        }

        [Test]
        public void JumpThenReset_ClearsAllVelocityBeforeTheNextSimulation()
        {
            motor.Execute(MotionCommand.ChangeVelocity(new Vector3(1f, 8f, -2f)));
            Simulate(0.02f);
            AssertVector(body.velocity, new Vector3(1f, 8f, -2f));

            motor.Execute(MotionCommand.SetVelocity(Vector3.zero));

            AssertVector(body.velocity, Vector3.zero);
            Simulate(0.02f);
            AssertVector(body.velocity, Vector3.zero);
        }

        [TestCase(0.01f)]
        [TestCase(0.04f)]
        public void Acceleration_UsesTheSimulatedTimeStepAndIgnoresMass(float timeStep)
        {
            body.velocity = new Vector3(1f, 2f, 3f);
            Vector3 acceleration = new Vector3(-5f, -10f, 2f);

            motor.Execute(MotionCommand.Accelerate(acceleration));
            Simulate(timeStep);

            AssertVector(body.velocity, new Vector3(1f, 2f, 3f) + acceleration * timeStep);
        }

        [Test]
        public void RotateTo_ChangesBodyRotationWhenPhysicsIsSimulated()
        {
            Quaternion target = Quaternion.Euler(0f, 75f, 0f);

            motor.Execute(MotionCommand.RotateTo(target));
            Simulate(0.02f);

            Assert.That(Quaternion.Angle(body.rotation, target), Is.LessThan(Tolerance));
        }

        [Test]
        public void Snapshot_ReportsCurrentWorldAndLocalMotionWithoutChangingEarlierSnapshots()
        {
            body.position = new Vector3(7f, 8f, 9f);
            body.velocity = new Vector3(3f, -4f, 0f);
            body.rotation = Quaternion.identity;
            MotionSnapshot beforeTurning = motor.CaptureSnapshot();

            body.rotation = Quaternion.Euler(0f, 90f, 0f);
            MotionSnapshot afterTurning = motor.CaptureSnapshot();

            AssertVector(afterTurning.Position, new Vector3(7f, 8f, 9f));
            AssertVector(afterTurning.Velocity, new Vector3(3f, -4f, 0f));
            AssertVector(beforeTurning.LocalVelocity, new Vector3(3f, -4f, 0f));
            AssertVector(afterTurning.LocalVelocity, new Vector3(0f, -4f, 3f));
            Assert.That(afterTurning.PlanarSpeed, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(afterTurning.VerticalSpeed, Is.EqualTo(-4f).Within(Tolerance));
            Assert.That(Quaternion.Angle(beforeTurning.Rotation, Quaternion.identity),
                Is.LessThan(Tolerance));
            Assert.That(Quaternion.Angle(afterTurning.Rotation, body.rotation),
                Is.LessThan(Tolerance));
        }

        private void Simulate(float timeStep)
        {
            scene.GetPhysicsScene().Simulate(timeStep);
        }

        private void ClosePreviewScene()
        {
            try
            {
                if (owner != null)
                {
                    Object.DestroyImmediate(owner);
                }
            }
            finally
            {
                try
                {
                    if (scene.IsValid())
                    {
                        EditorSceneManager.ClosePreviewScene(scene);
                    }
                }
                finally
                {
                    scene = default;
                    owner = null;
                    body = null;
                    motor = null;
                }
            }
        }

        private static void AssertVector(Vector3 actual, Vector3 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), "x");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), "y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance), "z");
        }
    }
}
