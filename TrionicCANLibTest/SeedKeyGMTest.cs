using System;
using NUnit.Framework;
using TrionicCANLib.API;
using TrionicCANLib.SeedKey;

namespace TrionicCANLibTest
{
    [TestFixture]
    public class SeedKeyGMTest
    {
        [Test]
        public void TestT8KeySeedUsingByteArray()
        {
            byte[] seed = { 0x5F, 0x94 };
            byte[] expectedKey = { 0x5C, 0x84 };
            byte[] actualKey = SeedKeyGM.CalculateKey(ECU.TRIONIC8, seed);
            Assert.AreEqual(expectedKey, actualKey);
        }

        [Test]
        public void TestT8KeySeedUsingUInt16()
        {
            UInt16 seed = 0x5F94;
            UInt16 expectedKey = 0x5C84;
            UInt16 actualKey = SeedKeyGM.CalculateKey(ECU.TRIONIC8, seed);
            Assert.AreEqual(expectedKey, actualKey);
        }

        [Test]
        public void TestME96KeySeedUsingByteArray()
        {
            byte[] seed = { 0xC7, 0x2B };
            byte[] expectedKey = { 0x2C, 0x46 };
            byte[] actualKey = SeedKeyGM.CalculateKey(ECU.MOTRONIC96, seed);
            Assert.AreEqual(expectedKey, actualKey);
        }

        [Test]
        public void TestEDC16C39KeySeedUsingByteArray()
        {
            byte[] seed = { 0x68, 0x08 };
            byte[] expectedKey = { 0x40, 0x5F };
            byte[] actualKey = SeedKeyGM.CalculateKey(ECU.EDC16C39, seed);
            Assert.AreEqual(expectedKey, actualKey);
        }
    }
}
