using System;
using System.Buffers.Binary;
using System.Globalization;
using NUnit.Framework;

namespace ControllerFusion.Samples
{
    public class ChallengeRecordCodecTests
    {
        [Test]
        public void CultureIndependentRoundTrip()
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var input = new ChallengeRecord("路线", 3, 7, new[] { double.Epsilon, Math.PI, double.MaxValue });
                var bytes = ChallengeRecordCodec.Encode(input);
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                Assert.IsTrue(ChallengeRecordCodec.TryDecode(bytes, "路线", 3, 2, out var result));
                Assert.AreEqual(7, result.RetryCount);
                CollectionAssert.AreEqual(input.CumulativeSeconds, result.CumulativeSeconds);
                CollectionAssert.AreEqual(bytes, ChallengeRecordCodec.Encode(result));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        private static void Reject(byte[] bytes, string id = "A", int revision = 1, int count = 1)
        {
            Assert.IsFalse(ChallengeRecordCodec.TryDecode(bytes, id, revision, count, out var result));
            Assert.IsNull(result);
        }

        [Test]
        public void RejectMalformedOrUnrelatedRecords()
        {
            var bytes = ChallengeRecordCodec.Encode(new ChallengeRecord("A", 1, 0, new[] { 1d, 2d }));
            Reject(null);
            Reject(new byte[600000]);
            Reject(bytes, "B");
            Reject(bytes, revision: 0);
            Reject(bytes, count: 2);
            for (int i = 0; i < bytes.Length; i++)
                Reject(bytes.AsSpan(0, i).ToArray());
            var extra = new byte[bytes.Length + 1];
            bytes.CopyTo(extra, 0);
            Reject(extra);
            foreach (int offset in new[] { 0, 4, 8, 15, 16, 20 })
            {
                var bad = (byte[])bytes.Clone();
                bad[offset] = 255;
                Reject(bad);
            }
            foreach (double value in new[] { -1, 0.5, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(29), BitConverter.DoubleToInt64Bits(value));
                Reject(bytes);
            }
        }
    }
}
