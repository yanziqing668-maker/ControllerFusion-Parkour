using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class SwingProfileTests
    {
        [Test]
        public void ExistingDemoProfilePreservesBothPoleRoutes()
        {
            var profile = AssetDatabase.LoadAssetAtPath<FusionMovementProfile>(
                "Packages/com.controllerfusion.parkour/Runtime/Configuration/FusionMovement_Default.asset");
            Assert.That(profile, Is.Not.Null);
            var pole = profile.CapturePole();
            Assert.That(pole.MaxSpeed(.6f, true), Is.EqualTo(.6f * 5.65f));
            Assert.That(pole.MaxSpeed(.6f, false), Is.EqualTo(.6f * 4.85f));
            Assert.That(pole.Launch(Vector3.forward, true), Is.EqualTo(new Vector3(0, 6.6f, 13.2f)));
            Assert.That(pole.Launch(Vector3.forward, false), Is.EqualTo(new Vector3(0, 3.8f, 10.8f)));
            Assert.That(pole.RelaySpeed, Is.EqualTo(7.6f));
            Assert.That(pole.RecatchDelay, Is.EqualTo(.45f));
        }

        [Test]
        public void InspectorEditsTakeEffectOnlyOnNextCatch()
        {
            var profile = ScriptableObject.CreateInstance<FusionMovementProfile>();
            try
            {
                var first = profile.CapturePole();
                var serialized = new SerializedObject(profile);
                var pole = serialized.FindProperty("verticalSwing");
                pole.FindPropertyRelative("freeSpeed").floatValue = 17;
                pole.FindPropertyRelative("recatchDelay").floatValue = .9f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var next = profile.CapturePole();
                Assert.That(first.Launch(Vector3.right, true).x, Is.EqualTo(13.2f));
                Assert.That(first.RecatchDelay, Is.EqualTo(.45f));
                Assert.That(next.Launch(Vector3.right, true).x, Is.EqualTo(17));
                Assert.That(next.RecatchDelay, Is.EqualTo(.9f));
                Assert.That(next.Launch(Vector3.right, false), Is.EqualTo(first.Launch(Vector3.right, false)));
            }
            finally { Object.DestroyImmediate(profile); }
        }

        [Test]
        public void InvalidValuesAreBoundedWithoutMutatingSettings()
        {
            var values = new VerticalSwingSettings { freeSpeed = float.NaN, freeLift = 99,
                relayAngularSpeed = float.PositiveInfinity, recatchDelay = -1 };
            var pole = new PoleTuning(values);
            Assert.That(pole.MaxSpeed(1, false), Is.EqualTo(4.85f));
            Assert.That(pole.Launch(Vector3.forward, true), Is.EqualTo(new Vector3(0, 9, 13.2f)));
            Assert.That(pole.RecatchDelay, Is.Zero);
            Assert.That(values.freeLift, Is.EqualTo(99));
            Assert.That(values.recatchDelay, Is.EqualTo(-1));
        }

        [Test]
        public void MissingSettingsUseDefaultsWithoutWritingBack()
        {
            var profile = ScriptableObject.CreateInstance<FusionMovementProfile>();
            try
            {
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance;
                var horizontal = typeof(FusionMovementProfile).GetField("horizontalSwing", flags);
                var vertical = typeof(FusionMovementProfile).GetField("verticalSwing", flags);
                horizontal.SetValue(profile, null);
                vertical.SetValue(profile, null);
                Assert.That(profile.CaptureSwing().Rate, Is.EqualTo(3.2f));
                Assert.That(profile.CapturePole().RelaySpeed, Is.EqualTo(7.6f));
                Assert.That(horizontal.GetValue(profile), Is.Null);
                Assert.That(vertical.GetValue(profile), Is.Null);
            }
            finally { Object.DestroyImmediate(profile); }
        }
    }
}
