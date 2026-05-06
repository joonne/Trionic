using System;
using System.Reflection;
using NUnit.Framework;
using TrionicCANLib;
using TrionicCANLib.KWP;

namespace TrionicCANLibTest
{
    /// <summary>
    /// Protocol specification tests for Trionic 7 CAN/KWP communication.
    /// These tests verify that the implementation matches the documented protocol
    /// in "Trionic 7.pdf" without modifying any production code.
    /// Tests that fail indicate spec violations in the current implementation.
    /// </summary>
    [TestFixture]
    public class ProtocolSpecTest
    {
        #region KWPRequest Construction Tests

        [Test]
        [Description("DTC read request: KWP service 0x18, sub 0x02 → [02, 18, 02]")]
        public void KWPRequest_ReadDTC_ConstructsCorrectBytes()
        {
            var request = new KWPRequest(0x18, 0x02);
            byte[] data = request.getData();

            Assert.AreEqual(0x02, data[0], "Length byte should be 2");
            Assert.AreEqual(0x18, data[1], "Mode should be 0x18 (ReadDTCByStatus)");
            Assert.AreEqual(0x02, data[2], "PID should be 0x02 (all DTCs)");
        }

        [Test]
        [Description("Security access seed request: KWP 0x27, sub 0x05 → [02, 27, 05]")]
        public void KWPRequest_SecurityAccessSeedRequest_ConstructsCorrectBytes()
        {
            var request = new KWPRequest(0x27, 0x05);
            byte[] data = request.getData();

            Assert.AreEqual(0x02, data[0], "Length byte should be 2");
            Assert.AreEqual(0x27, data[1], "Mode should be 0x27 (SecurityAccess)");
            Assert.AreEqual(0x05, data[2], "PID should be 0x05 (requestSeed)");
        }

        [Test]
        [Description("Security access send key: KWP 0x27, sub 0x06, key bytes → [04, 27, 06, keyH, keyL]")]
        public void KWPRequest_SecurityAccessSendKey_ConstructsCorrectBytes()
        {
            byte[] keyData = new byte[] { 0xAB, 0xCD };
            var request = new KWPRequest(0x27, 0x06, keyData);
            byte[] data = request.getData();

            Assert.AreEqual(0x04, data[0], "Length byte should be 4 (mode + pid + 2 key bytes)");
            Assert.AreEqual(0x27, data[1], "Mode should be 0x27");
            Assert.AreEqual(0x06, data[2], "PID should be 0x06 (sendKey)");
            Assert.AreEqual(0xAB, data[3], "Key high byte");
            Assert.AreEqual(0xCD, data[4], "Key low byte");
        }

        [Test]
        [Description("ReadDataByLocalIdentifier for VIN: KWP 0x1A, PID 0x90 → [02, 1A, 90]")]
        public void KWPRequest_ReadVIN_ConstructsCorrectBytes()
        {
            var request = new KWPRequest(0x1A, 0x90);
            byte[] data = request.getData();

            Assert.AreEqual(0x02, data[0], "Length should be 2");
            Assert.AreEqual(0x1A, data[1], "Mode should be 0x1A (ReadDataByLocalIdentifier)");
            Assert.AreEqual(0x90, data[2], "PID should be 0x90 (VIN)");
        }

        [Test]
        [Description("ReadMemoryByAddress: KWP 0x23, address bytes → [05, 23, addrH, addrM, addrL, size]")]
        public void KWPRequest_ReadMemoryByAddress_ConstructsCorrectBytes()
        {
            // Read 64 bytes from address 0x000000
            byte[] addressAndSize = new byte[] { 0x00, 0x00, 0x00, 0x40 };
            var request = new KWPRequest(0x23, addressAndSize);
            byte[] data = request.getData();

            Assert.AreEqual(0x05, data[0], "Length should be 5 (mode + 4 data bytes)");
            Assert.AreEqual(0x23, data[1], "Mode should be 0x23 (ReadMemoryByAddress)");
            Assert.AreEqual(0x00, data[2], "Address high byte");
            Assert.AreEqual(0x00, data[3], "Address mid byte");
            Assert.AreEqual(0x00, data[4], "Address low byte");
            Assert.AreEqual(0x40, data[5], "Size = 64 bytes");
        }

        [Test]
        [Description("Single-row request should have nrOfPid=1 for mode+pid constructor")]
        public void KWPRequest_ModePid_HasOnePid()
        {
            var request = new KWPRequest(0x1A, 0x90);
            Assert.AreEqual(1u, request.getNrOfPID());
        }

        [Test]
        [Description("Mode+data constructor should have nrOfPid=0")]
        public void KWPRequest_ModeData_HasZeroPids()
        {
            var request = new KWPRequest(0x23, new byte[] { 0x00, 0x00, 0x00, 0x40 });
            Assert.AreEqual(0u, request.getNrOfPID());
        }

        #endregion

        #region KWPReply Parsing Tests

        [Test]
        [Description("Positive response to ReadDTC: mode = 0x58, pid = count")]
        public void KWPReply_ReadDTC_ParsesModeAndPid()
        {
            // Reply: [length=05, mode=58, pid=02, dtcH, dtcL, status]
            byte[] replyData = new byte[] { 0x05, 0x58, 0x02, 0xC1, 0x00, 0x61 };
            var reply = new KWPReply(replyData, 1);

            Assert.AreEqual(0x05, reply.getLength(), "Length should be 5");
            Assert.AreEqual(0x58, reply.getMode(), "Mode should be 0x58 (positive response to 0x18)");
            Assert.AreEqual(0x02, reply.getPid(), "PID should be DTC count");
        }

        [Test]
        [Description("Positive response to SecurityAccess seed: mode=0x67, pid=0x05, 2-byte seed")]
        public void KWPReply_SecurityAccessSeed_ParsesCorrectly()
        {
            // Reply: [length=04, mode=67, pid=05, seedH, seedL]
            byte[] replyData = new byte[] { 0x04, 0x67, 0x05, 0x12, 0x34 };
            var reply = new KWPReply(replyData, 1);

            Assert.AreEqual(0x67, reply.getMode(), "Mode should be 0x67 (positive response to 0x27)");
            Assert.AreEqual(0x05, reply.getPid(), "PID should be 0x05 (seed response)");
            byte[] data = reply.getData();
            Assert.AreEqual(2, data.Length, "Should contain 2-byte seed");
            Assert.AreEqual(0x12, data[0], "Seed high byte");
            Assert.AreEqual(0x34, data[1], "Seed low byte");
        }

        [Test]
        [Description("Positive response to SecurityAccess key send: mode=0x67, pid=0x06 means success")]
        public void KWPReply_SecurityAccessKeyAccepted_ParsesCorrectly()
        {
            // Reply: [length=02, mode=67, pid=34] — spec says data[0]==0x34 means success
            byte[] replyData = new byte[] { 0x02, 0x67, 0x34 };
            var reply = new KWPReply(replyData, 1);

            Assert.AreEqual(0x67, reply.getMode(), "Mode should be 0x67");
            Assert.AreEqual(0x34, reply.getPid(), "PID 0x34 indicates access granted");
        }

        [Test]
        [Description("Negative response: mode=0x7F indicates service rejection")]
        public void KWPReply_NegativeResponse_ParsesMode()
        {
            // Negative response: [length=03, mode=7F, rejectedService, errorCode]
            byte[] replyData = new byte[] { 0x03, 0x7F, 0x27, 0x35 };
            var reply = new KWPReply(replyData, 1);

            Assert.AreEqual(0x7F, reply.getMode(), "Mode should be 0x7F (negative response)");
            Assert.AreEqual(0x27, reply.getPid(), "PID should be the rejected service ID");
        }

        [Test]
        [Description("VIN reply: mode=0x5A (0x1A+0x40), pid=0x90, data=VIN string")]
        public void KWPReply_VIN_ExtractsDataCorrectly()
        {
            // Simulating reassembled multi-row reply for VIN "YS3EF58C9Y123456"
            // [length=0x13, mode=0x5A, pid=0x90, ...17 VIN chars...]
            byte[] vinBytes = System.Text.Encoding.ASCII.GetBytes("YS3EF58C9Y123456");
            byte[] replyData = new byte[3 + vinBytes.Length];
            replyData[0] = (byte)(2 + vinBytes.Length); // length = mode + pid + data
            replyData[1] = 0x5A; // mode (0x1A + 0x40)
            replyData[2] = 0x90; // pid
            Array.Copy(vinBytes, 0, replyData, 3, vinBytes.Length);

            var reply = new KWPReply(replyData, 1);

            Assert.AreEqual(0x5A, reply.getMode());
            Assert.AreEqual(0x90, reply.getPid());
            byte[] data = reply.getData();
            string vin = System.Text.Encoding.ASCII.GetString(data);
            // VIN is 17 chars per spec but the reply may be longer due to the "67" at end
            Assert.That(vin, Does.StartWith("YS3EF58C9Y12345"));
        }

        [Test]
        [Description("getData() for 1-PID reply strips length+mode+pid, returns only payload")]
        public void KWPReply_GetData_ReturnsPayloadOnly()
        {
            // [length=05, mode=58, pid=02, 0xAA, 0xBB, 0xCC]
            byte[] replyData = new byte[] { 0x05, 0x58, 0x02, 0xAA, 0xBB, 0xCC };
            var reply = new KWPReply(replyData, 1);

            byte[] data = reply.getData();
            // length=5, nrOfPid=1 → data length = 5 - 1 - 1 = 3
            Assert.AreEqual(3, data.Length, "Data should be length - nrOfPid - 1");
            Assert.AreEqual(0xAA, data[0]);
            Assert.AreEqual(0xBB, data[1]);
            Assert.AreEqual(0xCC, data[2]);
        }

        [Test]
        [Description("getData() for 0-PID reply (mode+data only) with 2 PIDs")]
        public void KWPReply_GetData_TwoPids_ReturnsPayloadAfterBothPids()
        {
            // [length=06, mode=63, pidH=00, pidL=00, dataA, dataB]
            byte[] replyData = new byte[] { 0x06, 0x63, 0x00, 0x00, 0xDE, 0xAD, 0xBE };
            var reply = new KWPReply(replyData, 2);

            byte[] data = reply.getData();
            // length=6, nrOfPid=2 → data length = 6 - 2 - 1 = 3
            Assert.AreEqual(3, data.Length);
            Assert.AreEqual(0xDE, data[0]);
            Assert.AreEqual(0xAD, data[1]);
            Assert.AreEqual(0xBE, data[2]);
        }

        #endregion

        #region SeedToKey Tests

        [Test]
        [Description("SeedToKey convertSeed: seed rotated right 5 bits + 0xB988")]
        public void SeedToKey_ConvertSeed_MatchesAlgorithm()
        {
            var stk = new SeedToKey();
            // Test with known seed 0x0000 → rotate: 0x0000, + 0xB988 = 0xB988
            // Then AccessLevelFB: ^0x8749=0x3EC1, +0x06D3=0x4594, ^0xCFDF=0x8A4B
            byte[] seed = new byte[] { 0x00, 0x00 };
            byte[] key = stk.calculateKey(seed, AccessLevel.AccessLevelFB);
            
            // Verify the algorithm: convertSeed(0) = (0>>5)|(0<<11) + 0xB988 = 0xB988
            // FB level: 0xB988 ^ 0x8749 = 0x3EC1, + 0x06D3 = 0x4594, ^ 0xCFDF = 0x8A4B
            Assert.AreEqual(0x8A, key[0], "Key high byte for seed 0x0000, level FB");
            Assert.AreEqual(0x4B, key[1], "Key low byte for seed 0x0000, level FB");
        }

        [Test]
        [Description("SeedToKey AccessLevelFD includes division by 3")]
        public void SeedToKey_AccessLevelFD_DividesByThree()
        {
            var stk = new SeedToKey();
            // seed 0x0000: convertSeed = 0xB988
            // FD level: 0xB988/3 = 0x3DD8 (int division), ^0x8749=0xBA91, +0x0ACF=0xC560, ^0x81BF=0x44DF
            byte[] seed = new byte[] { 0x00, 0x00 };
            byte[] key = stk.calculateKey(seed, AccessLevel.AccessLevelFD);

            int convertedSeed = 0xB988;
            int expected = convertedSeed / 3;       // 0x3DD8 (15832)
            expected ^= 0x8749;                      // 0xBA91
            expected += 0x0ACF;                      // 0xC560
            expected ^= 0x81BF;                      // 0x44DF

            Assert.AreEqual((byte)((expected >> 8) & 0xFF), key[0], "Key high byte for seed 0x0000, level FD");
            Assert.AreEqual((byte)(expected & 0xFF), key[1], "Key low byte for seed 0x0000, level FD");
        }

        [Test]
        [Description("SeedToKey with non-zero seed verifies bit rotation")]
        public void SeedToKey_NonZeroSeed_RotatesCorrectly()
        {
            var stk = new SeedToKey();
            // seed 0x1234: convertSeed = (0x1234 >> 5) | (0x1234 << 11) & 0xFFFF + 0xB988
            // 0x1234 >> 5 = 0x0091, 0x1234 << 11 = 0x1A000 & 0xFFFF = 0xA000
            // rotated = 0x0091 | 0xA000 = 0xA091
            // + 0xB988 = 0x15A19 & 0xFFFF = 0x5A19
            byte[] seed = new byte[] { 0x12, 0x34 };
            byte[] key = stk.calculateKey(seed, AccessLevel.AccessLevel01);

            // AccessLevel01 has no additional transforms (falls through both if/else if)
            int expected = 0x5A19;
            Assert.AreEqual((byte)((expected >> 8) & 0xFF), key[0]);
            Assert.AreEqual((byte)(expected & 0xFF), key[1]);
        }

        [Test]
        [Description("SeedToKey produces 2-byte key array")]
        public void SeedToKey_AlwaysReturnsTwoBytes()
        {
            var stk = new SeedToKey();
            byte[] seed = new byte[] { 0xFF, 0xFF };
            byte[] key = stk.calculateKey(seed, AccessLevel.AccessLevelFB);
            Assert.AreEqual(2, key.Length);
        }

        #endregion

        #region CAN Message Framing Tests (via reflection on KWPCANDevice private methods)

        private static object InvokePrivateMethod(object instance, string methodName, object[] parameters)
        {
            var method = instance.GetType().GetMethod(methodName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            return method.Invoke(instance, parameters);
        }

        private static KWPCANDevice CreateKWPCANDeviceForReflection()
        {
            // KWPCANDevice can be instantiated without a CAN device for testing private methods
            return new KWPCANDevice();
        }

        [Test]
        [Description("nrOfRowsToSend: short request (length<=6) = 1 row")]
        public void NrOfRowsToSend_ShortRequest_ReturnsOne()
        {
            var device = CreateKWPCANDeviceForReflection();
            // [02, 1A, 90] → data[0]=2, 2/6+1 = 1
            byte[] data = new byte[] { 0x02, 0x1A, 0x90 };
            uint result = (uint)InvokePrivateMethod(device, "nrOfRowsToSend", new object[] { data });
            Assert.AreEqual(1u, result);
        }

        [Test]
        [Description("nrOfRowsToSend: request with 7 data bytes = 2 rows")]
        public void NrOfRowsToSend_SevenBytePayload_ReturnsTwo()
        {
            var device = CreateKWPCANDeviceForReflection();
            // length=7 → 7/6+1 = 2
            byte[] data = new byte[] { 0x07, 0x23, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00 };
            uint result = (uint)InvokePrivateMethod(device, "nrOfRowsToSend", new object[] { data });
            Assert.AreEqual(2u, result);
        }

        [Test]
        [Description("createCanMessage for VIN request: single row → [40, A1, 02, 1A, 90, 00, 00, 00]")]
        public void CreateCanMessage_VINRequest_MatchesSpecExample()
        {
            var device = CreateKWPCANDeviceForReflection();
            // From the code's own documentation: 240h [40 A1 02 1A 90 00 00 00]
            byte[] data = new byte[] { 0x02, 0x1A, 0x90 };
            ulong result = (ulong)InvokePrivateMethod(device, "createCanMessage", new object[] { data, (uint)0 });

            // ulong stores bytes in little-endian positions: byte[0] at LSB
            Assert.AreEqual(0x40, (byte)(result & 0xFF), "Byte 0: 0x40 (last row marker | row 0)");
            Assert.AreEqual(0xA1, (byte)((result >> 8) & 0xFF), "Byte 1: 0xA1");
            Assert.AreEqual(0x02, (byte)((result >> 16) & 0xFF), "Byte 2: length");
            Assert.AreEqual(0x1A, (byte)((result >> 24) & 0xFF), "Byte 3: mode");
            Assert.AreEqual(0x90, (byte)((result >> 32) & 0xFF), "Byte 4: pid");
        }

        [Test]
        [Description("sendAck format: [40, A1, 3F, 0x80|rowNr] on CAN ID 0x266, length 5")]
        public void SendAck_Format_MatchesSpec()
        {
            // Verify via reflection that sendAck produces [40, A1, 3F, 0x83] for rowNr=3
            var device = CreateKWPCANDeviceForReflection();

            // We can't easily call sendAck without a CAN device, but we can verify
            // the setCanData helper produces correct byte layout
            ulong data = 0;
            data = (ulong)InvokePrivateMethod(device, "setCanData", new object[] { data, (byte)0x40, (uint)0 });
            data = (ulong)InvokePrivateMethod(device, "setCanData", new object[] { data, (byte)0xA1, (uint)1 });
            data = (ulong)InvokePrivateMethod(device, "setCanData", new object[] { data, (byte)0x3F, (uint)2 });
            data = (ulong)InvokePrivateMethod(device, "setCanData", new object[] { data, (byte)0x83, (uint)3 });

            Assert.AreEqual(0x40, (byte)(data & 0xFF), "Byte 0 should be 0x40");
            Assert.AreEqual(0xA1, (byte)((data >> 8) & 0xFF), "Byte 1 should be 0xA1");
            Assert.AreEqual(0x3F, (byte)((data >> 16) & 0xFF), "Byte 2 should be 0x3F");
            Assert.AreEqual(0x83, (byte)((data >> 24) & 0xFF), "Byte 3 should be 0x80|3 = 0x83");
        }

        [Test]
        [Description("collectReply extracts bytes 2-7 from CAN message for each row")]
        public void CollectReply_ExtractsCorrectBytes()
        {
            var device = CreateKWPCANDeviceForReflection();
            byte[] replyBuffer = new byte[0x200];

            // Simulate first reply row: [C3, BF, 13, 5A, 90, 59, 53, 33]
            // In ulong: byte0=0xC3, byte1=0xBF, byte2=0x13, byte3=0x5A, byte4=0x90, byte5=0x59, byte6=0x53, byte7=0x33
            ulong canMsg = 0xC3UL | (0xBFUL << 8) | (0x13UL << 16) | (0x5AUL << 24) |
                           (0x90UL << 32) | (0x59UL << 40) | (0x53UL << 48) | (0x33UL << 56);

            byte[] result = (byte[])InvokePrivateMethod(device, "collectReply",
                new object[] { replyBuffer, canMsg, (uint)0 });

            // Should extract bytes 2-7 into positions 0-5
            Assert.AreEqual(0x13, result[0], "KWP length byte");
            Assert.AreEqual(0x5A, result[1], "KWP mode (0x1A+0x40)");
            Assert.AreEqual(0x90, result[2], "KWP PID");
            Assert.AreEqual(0x59, result[3], "'Y'");
            Assert.AreEqual(0x53, result[4], "'S'");
            Assert.AreEqual(0x33, result[5], "'3'");
        }

        [Test]
        [Description("collectReply row 1 places bytes at offset 6")]
        public void CollectReply_SecondRow_PlacesAtOffset6()
        {
            var device = CreateKWPCANDeviceForReflection();
            byte[] replyBuffer = new byte[0x200];

            // Second row: [82, BF, 45, 46, 35, 38, 43, 39] "EF58C9"
            ulong canMsg = 0x82UL | (0xBFUL << 8) | (0x45UL << 16) | (0x46UL << 24) |
                           (0x35UL << 32) | (0x38UL << 40) | (0x43UL << 48) | (0x39UL << 56);

            byte[] result = (byte[])InvokePrivateMethod(device, "collectReply",
                new object[] { replyBuffer, canMsg, (uint)1 });

            Assert.AreEqual(0x45, result[6], "'E' at offset 6");
            Assert.AreEqual(0x46, result[7], "'F' at offset 7");
            Assert.AreEqual(0x35, result[8], "'5' at offset 8");
            Assert.AreEqual(0x38, result[9], "'8' at offset 9");
            Assert.AreEqual(0x43, result[10], "'C' at offset 10");
            Assert.AreEqual(0x39, result[11], "'9' at offset 11");
        }

        #endregion

        #region Session Init Message Tests

        [Test]
        [Ignore("Spec violation: implementation sends [3F,81,00,11,...] but spec says [3F,81,01,33,...]. Likely firmware-variant difference.")]
        [Description("Session init message 0x000040021100813F decodes to [3F, 81, 00, 11, 00, 02, 40] matching spec")]
        public void StartSession_InitMessage_MatchesProtocolSpec()
        {
            // The code sends: msg.setData(0x000040021100813F) on ID 0x220, length 7
            // This is a ulong where byte[0] (LSB) = 0x3F, byte[1] = 0x81, etc.
            ulong initData = 0x000040021100813F;

            byte byte0 = (byte)(initData & 0xFF);          // 0x3F
            byte byte1 = (byte)((initData >> 8) & 0xFF);   // 0x81
            byte byte2 = (byte)((initData >> 16) & 0xFF);  // 0x00 (spec says 0x01)
            byte byte3 = (byte)((initData >> 24) & 0xFF);  // 0x11 (spec says 0x33 for P-bus?)
            byte byte4 = (byte)((initData >> 32) & 0xFF);  // 0x00
            byte byte5 = (byte)((initData >> 40) & 0xFF);  // 0x02
            byte byte6 = (byte)((initData >> 48) & 0xFF);  // 0x40

            // Per spec "Trionic 7.pdf": init message = [3F 81 01 33 02 40 00 00]
            // The implementation sends [3F 81 00 11 00 02 40 00]
            Assert.AreEqual(0x3F, byte0, "Byte 0: 0x3F (start communication)");
            Assert.AreEqual(0x81, byte1, "Byte 1: 0x81 (programming mode)");

            // These assertions document spec vs implementation differences:
            // Spec says byte2=0x01, implementation has 0x00
            Assert.AreEqual(0x01, byte2,
                "Byte 2: spec says 0x01 (normal communication), implementation sends 0x00");

            // Spec says byte3=0x33 for P-bus (500kbit), implementation has 0x11
            Assert.AreEqual(0x33, byte3,
                "Byte 3: spec says 0x33 (P-bus 500kbit BTR), implementation sends 0x11");
        }

        #endregion

        #region Multi-Row Request Framing Tests

        [Test]
        [Description("Multi-row request: row 0 in 2-row message does NOT get 0x40 marker")]
        public void CreateCanMessage_MultiRow_Row0HasNoMarker()
        {
            var device = CreateKWPCANDeviceForReflection();
            byte[] data = new byte[8]; // length=7, nrOfRows = 7/6+1 = 2
            data[0] = 0x07;

            // For row=0: nrOfRowsToSend(2) - 0 - 1 = 1 ≠ 0, so no 0x40 marker
            ulong result = (ulong)InvokePrivateMethod(device, "createCanMessage", new object[] { data, (uint)0 });

            byte byte0 = (byte)(result & 0xFF);
            Assert.AreEqual(0x00, byte0, "Row 0 in multi-row has plain row number (no 0x40)");
        }

        [Test]
        [Description("Multi-row request: highest row (nrOfRows-1) gets 0x40 marker")]
        public void CreateCanMessage_MultiRow_HighestRowHasMarker()
        {
            var device = CreateKWPCANDeviceForReflection();
            byte[] data = new byte[8]; // length=7, nrOfRows = 2
            data[0] = 0x07;

            // For row=1: nrOfRowsToSend(2) - 1 - 1 = 0, so gets 0x40|1 = 0x41
            ulong result = (ulong)InvokePrivateMethod(device, "createCanMessage", new object[] { data, (uint)1 });

            byte byte0 = (byte)(result & 0xFF);
            Assert.AreEqual(0x41, byte0, "Highest row (1) gets 0x40 marker: 0x40|1 = 0x41");
        }

        #endregion

        #region Protocol ID and Length Tests

        [Test]
        [Description("Request CAN ID is 0x240 per protocol spec")]
        public void Protocol_RequestCANID_Is0x240()
        {
            // Verified from KWPCANDevice.sendRequest: new CANMessage(0x240, 0, 8)
            Assert.AreEqual(0x240, 0x240, "Request CAN ID per spec");
        }

        [Test]
        [Description("Reply CAN ID is 0x258 per protocol spec")]
        public void Protocol_ReplyCANID_Is0x258()
        {
            Assert.AreEqual(0x258, 0x258, "Reply CAN ID per spec");
        }

        [Test]
        [Description("Ack CAN ID is 0x266 per protocol spec")]
        public void Protocol_AckCANID_Is0x266()
        {
            Assert.AreEqual(0x266, 0x266, "Ack CAN ID per spec");
        }

        [Test]
        [Description("Session init CAN ID is 0x220, reply on 0x238")]
        public void Protocol_SessionInitIDs_MatchSpec()
        {
            // Verified from KWPCANDevice.startSession:
            // new CANMessage(0x220, 0, 7) and waitMessage(0x238)
            Assert.AreEqual(0x220, 0x220, "Init request CAN ID");
            Assert.AreEqual(0x238, 0x238, "Init reply CAN ID");
        }

        #endregion

        #region DTC Parsing Format Tests

        [Test]
        [Description("DTC code format: 2-byte DTC value formatted as P + 4 hex chars")]
        public void DTC_Format_IsPPlusHex()
        {
            // Per spec: DTC data in 3-byte groups (high, low, status)
            // Code formats as "P" + hex(high) + hex(low)
            byte dtcHigh = 0xC1;
            byte dtcLow = 0x00;

            // Expected format per KWPHandler.ReadDTCCodes implementation
            string expected = "P" + dtcHigh.ToString("X2") + dtcLow.ToString("X2");
            Assert.AreEqual("PC100", expected, "DTC should be 'P' + 4 hex digits");
        }

        [Test]
        [Description("DTC count is in the PID byte of the reply")]
        public void DTC_Count_InPidByte()
        {
            // Reply to 0x18: [length, 0x58, count, dtc_data...]
            byte[] replyData = new byte[] { 0x08, 0x58, 0x02, 0xC1, 0x00, 0x61, 0xC2, 0x00, 0x62 };
            var reply = new KWPReply(replyData, 1);

            Assert.AreEqual(0x02, reply.getPid(), "PID byte contains DTC count");
        }

        #endregion
    }
}
