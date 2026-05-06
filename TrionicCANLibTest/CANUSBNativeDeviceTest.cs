using System;
using NUnit.Framework;
using TrionicCANLib.CAN;
using TrionicCANLib.API;

namespace TrionicCANLibTest
{
    [TestFixture]
    public class CANUSBNativeEncodeFrameTest
    {
        [Test]
        public void EncodeFrame_StandardMessage_ProducesCorrectSlcan()
        {
            var msg = new CANMessage(0x220, 0, 0, 8, 0x0000000000FE0140);
            string frame = CANUSBNativeDevice.EncodeFrame(msg);
            Assert.AreEqual("t22084001FE0000000000\r", frame);
        }

        [Test]
        public void EncodeFrame_ZeroLengthMessage_ProducesHeaderOnly()
        {
            var msg = new CANMessage(0x7FF, 0, 0, 0, 0);
            string frame = CANUSBNativeDevice.EncodeFrame(msg);
            Assert.AreEqual("t7FF0\r", frame);
        }

        [Test]
        public void EncodeFrame_SingleByte_ProducesCorrectLength()
        {
            var msg = new CANMessage(0x100, 0, 0, 1, 0xAB);
            string frame = CANUSBNativeDevice.EncodeFrame(msg);
            Assert.AreEqual("t1001AB\r", frame);
        }

        [Test]
        public void EncodeFrame_AllFF_DataBytesAreCorrect()
        {
            var msg = new CANMessage(0x000, 0, 0, 8, 0xFFFFFFFFFFFFFFFF);
            string frame = CANUSBNativeDevice.EncodeFrame(msg);
            Assert.AreEqual("t0008FFFFFFFFFFFFFFFF\r", frame);
        }

        [Test]
        public void EncodeFrame_ByteOrder_IsLittleEndian()
        {
            var msg = new CANMessage(0x123, 0, 0, 8, 0x0807060504030201);
            string frame = CANUSBNativeDevice.EncodeFrame(msg);
            Assert.AreEqual("t12380102030405060708\r", frame);
        }

        [Test]
        public void EncodeFrame_ThreeBytes_OnlyEncodesRequestedLength()
        {
            var msg = new CANMessage(0x7E0, 0, 0, 3, 0x00FFFFFF003A0201);
            string frame = CANUSBNativeDevice.EncodeFrame(msg);
            Assert.AreEqual("t7E0301023A\r", frame);
        }
    }

    [TestFixture]
    public class CANUSBNativeDecodeFrameTest
    {
        [Test]
        public void DecodeFrame_StandardMessage_ParsesCorrectly()
        {
            string frame = "t22084001FE0000000000";

            // When
            CANMessage msg = CANUSBNativeDevice.DecodeFrame(frame);

            // Then
            Assert.IsNotNull(msg);
            Assert.AreEqual((uint)0x220, msg.getID());
            Assert.AreEqual((byte)8, msg.getLength());
            Assert.AreEqual((ulong)0x0000000000FE0140, msg.getData());
        }

        [Test]
        public void DecodeFrame_ZeroLength_ParsesCorrectly()
        {
            string frame = "t7FF0";
            CANMessage msg = CANUSBNativeDevice.DecodeFrame(frame);
            Assert.IsNotNull(msg);
            Assert.AreEqual((uint)0x7FF, msg.getID());
            Assert.AreEqual((byte)0, msg.getLength());
            Assert.AreEqual((ulong)0, msg.getData());
        }

        [Test]
        public void DecodeFrame_SingleByte_ParsesCorrectly()
        {
            string frame = "t1001AB";
            CANMessage msg = CANUSBNativeDevice.DecodeFrame(frame);
            Assert.IsNotNull(msg);
            Assert.AreEqual((uint)0x100, msg.getID());
            Assert.AreEqual((byte)1, msg.getLength());
            Assert.AreEqual((ulong)0xAB, msg.getData());
        }

        [Test]
        public void DecodeFrame_ByteOrder_IsLittleEndian()
        {
            string frame = "t12380102030405060708";
            CANMessage msg = CANUSBNativeDevice.DecodeFrame(frame);
            Assert.IsNotNull(msg);
            Assert.AreEqual((ulong)0x0807060504030201, msg.getData());
        }

        [Test]
        public void DecodeFrame_Null_ReturnsNull()
        {
            Assert.IsNull(CANUSBNativeDevice.DecodeFrame(null));
        }

        [Test]
        public void DecodeFrame_Empty_ReturnsNull()
        {
            Assert.IsNull(CANUSBNativeDevice.DecodeFrame(""));
        }

        [Test]
        public void DecodeFrame_TooShort_ReturnsNull()
        {
            Assert.IsNull(CANUSBNativeDevice.DecodeFrame("t220"));
        }

        [Test]
        public void DecodeFrame_WrongPrefix_ReturnsNull()
        {
            Assert.IsNull(CANUSBNativeDevice.DecodeFrame("T2208400100FE00000000"));
        }

        [Test]
        public void DecodeFrame_InvalidHexInId_ReturnsNull()
        {
            Assert.IsNull(CANUSBNativeDevice.DecodeFrame("tXYZ8400100FE00000000"));
        }

        [Test]
        public void DecodeFrame_LengthExceeds8_ReturnsNull()
        {
            Assert.IsNull(CANUSBNativeDevice.DecodeFrame("t2209112233445566778899"));
        }

        [Test]
        public void DecodeFrame_DataTruncated_ReturnsNull()
        {
            Assert.IsNull(CANUSBNativeDevice.DecodeFrame("t22081122"));
        }

        [Test]
        public void DecodeFrame_TrailingData_StillParsesCorrectly()
        {
            string frame = "t22081122334455667788ABCD";
            CANMessage msg = CANUSBNativeDevice.DecodeFrame(frame);
            Assert.IsNotNull(msg);
            Assert.AreEqual((uint)0x220, msg.getID());
            Assert.AreEqual((byte)8, msg.getLength());
        }
    }

    [TestFixture]
    public class CANUSBNativeRoundTripTest
    {
        [Test]
        public void EncodeAndDecode_StandardMessage_Roundtrips()
        {
            var original = new CANMessage(0x238, 0, 0, 8, 0x0000000040FE0140);
            string frame = CANUSBNativeDevice.EncodeFrame(original);
            CANMessage decoded = CANUSBNativeDevice.DecodeFrame(frame.TrimEnd('\r'));
            Assert.IsNotNull(decoded);
            Assert.AreEqual(original.getID(), decoded.getID());
            Assert.AreEqual(original.getLength(), decoded.getLength());
            Assert.AreEqual(original.getData(), decoded.getData());
        }

        [Test]
        public void EncodeAndDecode_ZeroLength_Roundtrips()
        {
            var original = new CANMessage(0x000, 0, 0, 0, 0);
            string frame = CANUSBNativeDevice.EncodeFrame(original);
            CANMessage decoded = CANUSBNativeDevice.DecodeFrame(frame.TrimEnd('\r'));
            Assert.IsNotNull(decoded);
            Assert.AreEqual(original.getID(), decoded.getID());
            Assert.AreEqual(original.getLength(), decoded.getLength());
        }

        [Test]
        public void EncodeAndDecode_MaxValues_Roundtrips()
        {
            var original = new CANMessage(0x7FF, 0, 0, 8, 0xFFFFFFFFFFFFFFFF);
            string frame = CANUSBNativeDevice.EncodeFrame(original);
            CANMessage decoded = CANUSBNativeDevice.DecodeFrame(frame.TrimEnd('\r'));
            Assert.IsNotNull(decoded);
            Assert.AreEqual(original.getID(), decoded.getID());
            Assert.AreEqual(original.getLength(), decoded.getLength());
            Assert.AreEqual(original.getData(), decoded.getData());
        }

        [Test]
        public void EncodeAndDecode_AllDataLengths_Roundtrip()
        {
            for (byte len = 0; len <= 8; len++)
            {
                ulong data = 0;
                for (int i = 0; i < len; i++)
                    data |= (ulong)(i + 1) << (i * 8);

                var original = new CANMessage(0x100, 0, 0, len, data);
                string frame = CANUSBNativeDevice.EncodeFrame(original);
                CANMessage decoded = CANUSBNativeDevice.DecodeFrame(frame.TrimEnd('\r'));

                Assert.IsNotNull(decoded, "Failed for length " + len);
                Assert.AreEqual(original.getID(), decoded.getID(), "ID mismatch for length " + len);
                Assert.AreEqual(original.getLength(), decoded.getLength(), "Length mismatch for length " + len);
                Assert.AreEqual(original.getData(), decoded.getData(), "Data mismatch for length " + len);
            }
        }
    }

    [TestFixture]
    public class CANUSBNativeDeviceConfigTest
    {
        [Test]
        public void SetSelectedAdapter_StoresAdapterName()
        {
            var device = new CANUSBNativeDevice();
            device.SetSelectedAdapter("COM3");
        }

        [Test]
        public void ForcedBaudrate_DefaultIs115200()
        {
            var device = new CANUSBNativeDevice();
            Assert.AreEqual(115200, device.ForcedBaudrate);
        }

        [Test]
        public void ForcedBaudrate_CanBeChanged()
        {
            var device = new CANUSBNativeDevice();
            device.ForcedBaudrate = 230400;
            Assert.AreEqual(230400, device.ForcedBaudrate);
        }

        [Test]
        public void BypassCANfilters_DefaultIsFalse()
        {
            var device = new CANUSBNativeDevice();
            Assert.IsFalse(device.bypassCANfilters);
        }

        [Test]
        public void IsOpen_DefaultIsFalse()
        {
            var device = new CANUSBNativeDevice();
            Assert.IsFalse(device.isOpen());
        }

        [Test]
        public void GetADCValue_ReturnsZero()
        {
            var device = new CANUSBNativeDevice();
            Assert.AreEqual(0F, device.GetADCValue(0));
        }

        [Test]
        public void GetThermoValue_ReturnsZero()
        {
            var device = new CANUSBNativeDevice();
            Assert.AreEqual(0F, device.GetThermoValue());
        }
    }

    [TestFixture]
    public class CANUSBNativeBaudRateConstantsTest
    {
        [Test]
        public void BaudRateConstants_AreDefinedCorrectly()
        {
            Assert.AreEqual("8B2F", CANUSBNativeDevice.CAN_BAUD_BTR_33K);
            Assert.AreEqual("CB9A", CANUSBNativeDevice.CAN_BAUD_BTR_47K);
            Assert.AreEqual("001C", CANUSBNativeDevice.CAN_BAUD_BTR_500K);
            Assert.AreEqual("4037", CANUSBNativeDevice.CAN_BAUD_BTR_615K);
        }
    }

    [TestFixture]
    public class GetAdapterNamesDispatchTest
    {
        [Test]
        public void GetAdapterNames_CANUSB_NATIVE_DoesNotThrow()
        {
            string[] adapters = ITrionic.GetAdapterNames(CANBusAdapter.CANUSB_NATIVE);
            Assert.IsNotNull(adapters);
        }
    }

    [TestFixture]
    public class SetCANDeviceFactoryTest
    {
        [Test]
        public void SetCANDevice_CANUSB_NATIVE_CreatesCorrectDeviceType()
        {
            var trionic7 = new Trionic7();
            trionic7.setCANDevice(CANBusAdapter.CANUSB_NATIVE);
            float adc = trionic7.GetADCValue(0);
            Assert.AreEqual(0F, adc);
        }

        [Test]
        public void SetCANDevice_CANUSB_NATIVE_DeviceIsNotOpenByDefault()
        {
            var trionic7 = new Trionic7();
            trionic7.setCANDevice(CANBusAdapter.CANUSB_NATIVE);
            Assert.IsFalse(trionic7.isOpen());
        }
    }
}
