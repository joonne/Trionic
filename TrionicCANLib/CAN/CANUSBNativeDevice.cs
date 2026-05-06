using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Threading;
using NLog;
using TrionicCANLib.API;

namespace TrionicCANLib.CAN
{
    /// <summary>
    /// CANUSBNativeDevice communicates with the Lawicel CANUSB adapter directly via
    /// serial port using the SLCAN ASCII protocol. This bypasses canusbdrv.dll and
    /// the FTDI D2XX driver entirely.
    /// 
    /// On Linux (via Wine): the kernel's ftdi_sio module creates /dev/ttyUSB0,
    /// which Wine maps to a COM port. No Windows drivers needed.
    /// 
    /// SLCAN protocol reference: Lawicel CANUSB Operating Manual.
    /// </summary>
    public class CANUSBNativeDevice : ICANDevice
    {
        public const string CAN_BAUD_BTR_33K  = "8B2F"; //  33,333 kbit/s SAAB GMLAN
        public const string CAN_BAUD_BTR_47K  = "CB9A"; //  47,619 kbit/s SAAB T7 I-bus
        public const string CAN_BAUD_BTR_500K = "001C"; // 500,000 kbit/s standard CAN
        public const string CAN_BAUD_BTR_615K = "4037"; // 615,384 kbit/s SAAB Trionic 5 P-bus

        private SerialPort m_serialPort;
        private Thread m_readThread;
        private volatile bool m_endThread;
        private bool m_isOpen;
        private string m_portName;
        private static Logger logger = LogManager.GetCurrentClassLogger();

        // Receive buffer for accumulating partial SLCAN frames
        private readonly byte[] m_rxBuffer = new byte[4096];
        private int m_rxCount = 0;
        private readonly object m_rxLock = new object();

        private int m_forcedBaudrate = 115200;

        public override int ForcedBaudrate
        {
            get { return m_forcedBaudrate; }
            set { m_forcedBaudrate = value; }
        }

        private bool m_filterBypass = false;
        public override bool bypassCANfilters
        {
            get { return m_filterBypass; }
            set { m_filterBypass = value; }
        }

        /// <summary>
        /// Returns available serial port names as adapter names.
        /// </summary>
        public static new string[] GetAdapterNames()
        {
            try
            {
                return SerialPort.GetPortNames();
            }
            catch (Exception e)
            {
                logger.Debug("Error getting serial ports: " + e);
                return new string[0];
            }
        }

        private string m_selectedAdapter = null;

        public override void SetSelectedAdapter(string adapter)
        {
            m_selectedAdapter = adapter;
        }

        public CANUSBNativeDevice()
        {
        }

        public override float GetADCValue(uint channel)
        {
            return 0F;
        }

        public override float GetThermoValue()
        {
            return 0F;
        }

        /// <summary>
        /// Opens the CANUSB device via serial port and configures the CAN bitrate.
        /// Autodetects I-bus vs P-bus similar to CANUSBDevice.
        /// </summary>
        public override OpenResult open()
        {
            m_portName = m_selectedAdapter ?? "COM1";

            if (m_isOpen)
            {
                close();
            }
            Thread.Sleep(200);

            if (!UseOnlyPBus && TrionicECU != ECU.TRIONIC5)
            {
                string btr;
                if (TrionicECU == ECU.TRIONIC7)
                    btr = CAN_BAUD_BTR_47K;
                else
                    btr = CAN_BAUD_BTR_33K;

                if (OpenChannel(btr))
                {
                    // Check if I-bus is active by waiting for any message
                    CANMessage msg;
                    if (waitForMessage(0xFFFFFFFF, 1000, out msg) != 0)
                    {
                        logger.Debug("I bus connected (native)");
                        StartReadThread();
                        return OpenResult.OK;
                    }
                    CloseChannel();
                }
                Thread.Sleep(200);
            }

            // Try P-bus
            string pBusBtr;
            if (TrionicECU == ECU.TRIONIC5)
                pBusBtr = CAN_BAUD_BTR_615K;
            else
                pBusBtr = CAN_BAUD_BTR_500K;

            if (!OpenChannel(pBusBtr))
            {
                return OpenResult.OpenError;
            }

            logger.Debug("P bus connected (native)");
            StartReadThread();
            return OpenResult.OK;
        }

        public override CloseResult close()
        {
            m_endThread = true;
            if (m_readThread != null)
            {
                m_readThread.Join(2000);
                m_readThread = null;
            }

            CloseChannel();
            return CloseResult.OK;
        }

        public override bool isOpen()
        {
            return m_isOpen;
        }

        protected override bool sendMessageDevice(CANMessage a_message)
        {
            if (!m_isOpen || m_serialPort == null)
                return false;

            try
            {
                string frame = EncodeFrame(a_message);
                byte[] data = Encoding.ASCII.GetBytes(frame);
                m_serialPort.Write(data, 0, data.Length);
                return true;
            }
            catch (Exception e)
            {
                logger.Debug("tx error: " + e.Message);
                return false;
            }
        }

        public override uint waitForMessage(uint a_canID, uint timeout, out CANMessage canMsg)
        {
            canMsg = new CANMessage();
            int nrOfWait = 0;

            while (nrOfWait < timeout)
            {
                CANMessage received = TryReadFrame();
                if (received != null)
                {
                    if (received.getID() == 0x00)
                    {
                        nrOfWait++;
                        continue;
                    }

                    // 0xFFFFFFFF means accept any message (used for bus detection)
                    if (a_canID == 0xFFFFFFFF || received.getID() == a_canID)
                    {
                        canMsg.setID(received.getID());
                        canMsg.setLength(received.getLength());
                        canMsg.setFlags(received.getFlags());
                        canMsg.setData(received.getData());
                        canMsg.setTimeStamp(received.getTimeStamp());
                        return received.getID();
                    }
                }
                else
                {
                    Thread.Sleep(1);
                    nrOfWait++;
                }
            }
            return 0;
        }

        #region Private methods

        private bool OpenChannel(string btrValue)
        {
            try
            {
                m_serialPort = new SerialPort(m_portName, m_forcedBaudrate, Parity.None, 8, StopBits.One);
                m_serialPort.ReadTimeout = 100;
                m_serialPort.WriteTimeout = 100;
                m_serialPort.Open();

                // Clear any pending state
                SendSlcanCommand("\r");
                Thread.Sleep(10);
                DrainInput();

                // Close any previously open channel
                SendSlcanCommand("C\r");
                Thread.Sleep(50);
                DrainInput();

                // Set bitrate via BTR registers
                SendSlcanCommand("s" + btrValue + "\r");
                Thread.Sleep(100);
                if (!CheckResponse())
                {
                    logger.Debug("Failed to set bitrate: " + btrValue);
                    m_serialPort.Close();
                    m_serialPort = null;
                    return false;
                }

                // Open CAN channel
                SendSlcanCommand("O\r");
                Thread.Sleep(100);
                if (!CheckResponse())
                {
                    logger.Debug("Failed to open CAN channel");
                    m_serialPort.Close();
                    m_serialPort = null;
                    return false;
                }

                m_isOpen = true;
                m_endThread = false;
                return true;
            }
            catch (Exception e)
            {
                logger.Debug("OpenChannel error: " + e.Message);
                if (m_serialPort != null && m_serialPort.IsOpen)
                    m_serialPort.Close();
                m_serialPort = null;
                return false;
            }
        }

        private void CloseChannel()
        {
            m_isOpen = false;
            if (m_serialPort != null && m_serialPort.IsOpen)
            {
                try
                {
                    SendSlcanCommand("C\r");
                    Thread.Sleep(50);
                }
                catch { }

                try
                {
                    m_serialPort.Close();
                }
                catch { }
            }
            m_serialPort = null;
        }

        private void StartReadThread()
        {
            m_endThread = false;
            m_readThread = new Thread(ReadMessages) { Name = "CANUSBNativeDevice.ReadThread", IsBackground = true };
            m_readThread.Start();
        }

        /// <summary>
        /// Background reader thread: reads from serial port and dispatches to listeners.
        /// </summary>
        private void ReadMessages()
        {
            logger.Debug("ReadMessages started (native)");
            byte[] buffer = new byte[1024];

            while (!m_endThread)
            {
                try
                {
                    if (m_serialPort == null || !m_serialPort.IsOpen)
                    {
                        Thread.Sleep(10);
                        continue;
                    }

                    int bytesRead = 0;
                    try
                    {
                        bytesRead = m_serialPort.Read(buffer, 0, buffer.Length);
                    }
                    catch (TimeoutException)
                    {
                        continue;
                    }

                    if (bytesRead <= 0)
                        continue;

                    lock (m_rxLock)
                    {
                        // Append to accumulator
                        if (m_rxCount + bytesRead > m_rxBuffer.Length)
                            m_rxCount = 0; // overflow reset

                        Buffer.BlockCopy(buffer, 0, m_rxBuffer, m_rxCount, bytesRead);
                        m_rxCount += bytesRead;

                        // Process complete frames (terminated by CR = 0x0D)
                        int start = 0;
                        for (int i = 0; i < m_rxCount; i++)
                        {
                            if (m_rxBuffer[i] == 0x0D)
                            {
                                int frameLen = i - start;
                                if (frameLen > 0)
                                {
                                    string frame = Encoding.ASCII.GetString(m_rxBuffer, start, frameLen);
                                    CANMessage msg = DecodeFrame(frame);
                                    if (msg != null && acceptMessageId(msg.getID()))
                                    {
                                        receivedMessage(msg);
                                    }
                                }
                                start = i + 1;
                            }
                        }

                        // Shift remaining bytes
                        if (start > 0)
                        {
                            int remaining = m_rxCount - start;
                            if (remaining > 0)
                                Buffer.BlockCopy(m_rxBuffer, start, m_rxBuffer, 0, remaining);
                            m_rxCount = remaining;
                        }
                    }
                }
                catch (Exception e)
                {
                    if (!m_endThread)
                    {
                        logger.Debug("ReadMessages error: " + e.Message);
                        Thread.Sleep(10);
                    }
                }
            }
            logger.Debug("ReadMessages ended (native)");
        }

        /// <summary>
        /// Try to read a single frame (used by waitForMessage before reader thread starts).
        /// </summary>
        private CANMessage TryReadFrame()
        {
            if (m_serialPort == null || !m_serialPort.IsOpen)
                return null;

            try
            {
                byte[] buffer = new byte[256];
                int bytesRead;
                try
                {
                    bytesRead = m_serialPort.Read(buffer, 0, buffer.Length);
                }
                catch (TimeoutException)
                {
                    return null;
                }

                if (bytesRead <= 0)
                    return null;

                lock (m_rxLock)
                {
                    if (m_rxCount + bytesRead > m_rxBuffer.Length)
                        m_rxCount = 0;

                    Buffer.BlockCopy(buffer, 0, m_rxBuffer, m_rxCount, bytesRead);
                    m_rxCount += bytesRead;

                    // Look for a complete frame
                    for (int i = 0; i < m_rxCount; i++)
                    {
                        if (m_rxBuffer[i] == 0x0D)
                        {
                            if (i > 0)
                            {
                                string frame = Encoding.ASCII.GetString(m_rxBuffer, 0, i);
                                int remaining = m_rxCount - (i + 1);
                                if (remaining > 0)
                                    Buffer.BlockCopy(m_rxBuffer, i + 1, m_rxBuffer, 0, remaining);
                                m_rxCount = remaining;

                                return DecodeFrame(frame);
                            }
                            else
                            {
                                // Empty frame (just CR), skip
                                int remaining = m_rxCount - 1;
                                if (remaining > 0)
                                    Buffer.BlockCopy(m_rxBuffer, 1, m_rxBuffer, 0, remaining);
                                m_rxCount = remaining;
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                logger.Debug("TryReadFrame error: " + e.Message);
            }

            return null;
        }

        private void SendSlcanCommand(string command)
        {
            byte[] data = Encoding.ASCII.GetBytes(command);
            m_serialPort.Write(data, 0, data.Length);
        }

        private bool CheckResponse()
        {
            try
            {
                byte[] buf = new byte[64];
                int read = m_serialPort.Read(buf, 0, buf.Length);
                for (int i = 0; i < read; i++)
                {
                    if (buf[i] == 0x07) // BELL = error
                        return false;
                    if (buf[i] == 0x0D) // CR = OK
                        return true;
                }
            }
            catch (TimeoutException) { }
            catch (Exception e)
            {
                logger.Debug("CheckResponse error: " + e.Message);
            }
            return false;
        }

        private void DrainInput()
        {
            try
            {
                m_serialPort.DiscardInBuffer();
            }
            catch { }
        }

        #endregion

        #region SLCAN protocol encode/decode

        /// <summary>
        /// Encode a CANMessage into SLCAN transmit frame.
        /// Format: tIIILDDDDDDDDDDDDDDDD\r
        /// </summary>
        internal static string EncodeFrame(CANMessage msg)
        {
            StringBuilder sb = new StringBuilder(22);
            sb.Append('t');
            sb.Append(msg.getID().ToString("X3"));
            sb.Append(msg.getLength().ToString("X1"));
            ulong data = msg.getData();
            for (int i = 0; i < msg.getLength(); i++)
            {
                byte b = (byte)((data >> (i * 8)) & 0xFF);
                sb.Append(b.ToString("X2"));
            }
            sb.Append('\r');
            return sb.ToString();
        }

        /// <summary>
        /// Decode an SLCAN received frame into a CANMessage.
        /// Format: tIIILDDDDDDDDDDDDDDDD
        /// Returns null on parse failure.
        /// </summary>
        internal static CANMessage DecodeFrame(string frame)
        {
            if (string.IsNullOrEmpty(frame) || frame.Length < 5)
                return null;

            if (frame[0] != 't')
                return null;

            uint id;
            if (!uint.TryParse(frame.Substring(1, 3), NumberStyles.HexNumber, null, out id))
                return null;

            int len;
            if (!int.TryParse(frame.Substring(4, 1), NumberStyles.HexNumber, null, out len))
                return null;

            if (len < 0 || len > 8)
                return null;

            if (frame.Length < 5 + len * 2)
                return null;

            ulong data = 0;
            for (int i = 0; i < len; i++)
            {
                byte b;
                if (!byte.TryParse(frame.Substring(5 + i * 2, 2), NumberStyles.HexNumber, null, out b))
                    return null;
                data |= (ulong)b << (i * 8);
            }

            CANMessage msg = new CANMessage();
            msg.setID(id);
            msg.setLength((byte)len);
            msg.setData(data);
            return msg;
        }

        #endregion
    }
}
