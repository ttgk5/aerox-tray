using System;
using System.Collections.Generic;

namespace SteelSeriesCompatibleTool
{
    // TrueMove Air DPI table adapted from rivalcfg, originally licensed under WTFPL-2.0:
    // https://github.com/flozz/rivalcfg/blob/189ff05f4022d58b9bac5cf388ad4a4b4892fc7f/rivalcfg/devices/dpi/truemove_air.py
    internal static class AeroxProtocol
    {
        private static readonly byte[] DpiCodes = {
            0x00, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x09, 0x0A, 0x0B, 0x0C, 0x0D,
            0x0E, 0x10, 0x11, 0x12, 0x13, 0x14, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B,
            0x1D, 0x1E, 0x1F, 0x20, 0x21, 0x23, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2A,
            0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x32, 0x33, 0x34, 0x35, 0x36, 0x38, 0x39,
            0x3A, 0x3B, 0x3C, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x44, 0x45, 0x46, 0x47,
            0x48, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x50, 0x51, 0x52, 0x53, 0x54, 0x56,
            0x57, 0x58, 0x59, 0x5A, 0x5C, 0x5D, 0x5E, 0x5F, 0x60, 0x62, 0x63, 0x64,
            0x65, 0x66, 0x68, 0x69, 0x6A, 0x6B, 0x6C, 0x6E, 0x6F, 0x70, 0x71, 0x72,
            0x74, 0x75, 0x76, 0x77, 0x78, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x80, 0x81,
            0x82, 0x83, 0x84, 0x86, 0x87, 0x88, 0x89, 0x8A, 0x8C, 0x8D, 0x8E, 0x8F,
            0x90, 0x92, 0x93, 0x94, 0x95, 0x96, 0x98, 0x99, 0x9A, 0x9B, 0x9C, 0x9E,
            0x9F, 0xA0, 0xA1, 0xA2, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8, 0xAA, 0xAB, 0xAC,
            0xAD, 0xAE, 0xB0, 0xB1, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9,
            0xBA, 0xBB, 0xBC, 0xBD, 0xBF, 0xC0, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7,
            0xC9, 0xCA, 0xCB, 0xCC, 0xCD, 0xCF, 0xD0, 0xD1, 0xD2, 0xD3, 0xD5, 0xD6,
        };
        public static byte[] Dpi(int value)
        {
            if (value < 100 || value > 18000 || value % 100 != 0)
                throw new ArgumentOutOfRangeException("value");
            return new byte[] { 0x6d, 1, 0, DpiCodes[value / 100 - 1] };
        }
        // Use the onboard default rainbow for ON, and the off startup mode for OFF.
        // 0x63 also sets smart lighting and the dim timer; neither can be read back.
        public static byte[][] Lighting(bool enabled)
        {
            if (enabled) return new byte[][] {
                new byte[] { 0x67, 0x01, 0x00 },
                new byte[] { 0x62, 0xff },
                new byte[] { 0x63, 0x0f, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00 }
            };
            return new byte[][] {
                new byte[] { 0x67, 0x00, 0x00 },
                new byte[] { 0x63, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00 }
            };
        }
        public static byte[] Buttons(IList<ButtonMapping> mappings)
        {
            if (mappings == null || mappings.Count != 8) throw new ArgumentException("8 個の割り当てが必要です。");
            byte[] packet = new byte[41]; packet[0] = 0x6a;
            bool[] seen = new bool[8]; bool left = false;
            foreach (ButtonMapping mapping in mappings)
            {
                int index = mapping.ButtonIndex - 1;
                if (index < 0 || index >= 8 || seen[index]) throw new ArgumentException("ボタン番号が正しくありません。");
                seen[index] = true;
                int pos = 1 + index * 5;
                ButtonAction action = mapping.Action;
                if (action == ButtonAction.LeftClick) left = true;
                if (action >= ButtonAction.LeftClick && action <= ButtonAction.Forward) packet[pos] = (byte)((int)action - (int)ButtonAction.LeftClick + 1);
                else if (action == ButtonAction.None) packet[pos] = 0;
                else if (action == ButtonAction.DpiCycle) packet[pos] = 0x30;
                else if (action == ButtonAction.ScrollUp) packet[pos] = 0x31;
                else if (action == ButtonAction.ScrollDown) packet[pos] = 0x32;
                else
                {
                    packet[pos] = 0x51;
                    if (action >= ButtonAction.KeyA && action <= ButtonAction.KeyZ) packet[pos+1] = (byte)(0x04 + action - ButtonAction.KeyA);
                    else if (action >= ButtonAction.Digit1 && action <= ButtonAction.Digit9) packet[pos+1] = (byte)(0x1e + action - ButtonAction.Digit1);
                    else if (action == ButtonAction.Digit0) packet[pos+1] = 0x27;
                    else if (action >= ButtonAction.F1 && action <= ButtonAction.F12) packet[pos+1] = (byte)(0x3a + action - ButtonAction.F1);
                    else switch (action)
                    {
                        case ButtonAction.Enter: packet[pos+1] = 0x28; break;
                        case ButtonAction.Escape: packet[pos+1] = 0x29; break;
                        case ButtonAction.Backspace: packet[pos+1] = 0x2a; break;
                        case ButtonAction.Tab: packet[pos+1] = 0x2b; break;
                        case ButtonAction.Space: packet[pos+1] = 0x2c; break;
                        case ButtonAction.Insert: packet[pos+1] = 0x49; break;
                        case ButtonAction.Home: packet[pos+1] = 0x4a; break;
                        case ButtonAction.PageUp: packet[pos+1] = 0x4b; break;
                        case ButtonAction.Delete: packet[pos+1] = 0x4c; break;
                        case ButtonAction.End: packet[pos+1] = 0x4d; break;
                        case ButtonAction.PageDown: packet[pos+1] = 0x4e; break;
                        case ButtonAction.Right: packet[pos+1] = 0x4f; break;
                        case ButtonAction.Left: packet[pos+1] = 0x50; break;
                        case ButtonAction.Down: packet[pos+1] = 0x51; break;
                        case ButtonAction.Up: packet[pos+1] = 0x52; break;
                        default: throw new ArgumentException("未対応のキーです。");
                    }
                }
            }
            if (!left) throw new ArgumentException("左クリックを少なくとも 1 つ割り当ててください。");
            return packet;
        }
        public static bool TryBattery(byte[] reply, out int percent, out bool charging)
        {
            percent = 0; charging = false;
            if (reply == null || reply.Length < 2 || reply[0] != 0xd2) return false;
            int raw = reply[1] & 0x7f;
            if (raw < 1 || raw > 21) return false;
            percent = (raw - 1) * 5;
            charging = (reply[1] & 0x80) != 0;
            return true;
        }
    }
}
