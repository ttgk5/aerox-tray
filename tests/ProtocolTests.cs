using System;
using System.Collections.Generic;
using SteelSeriesCompatibleTool;
class ProtocolTests
{
    class FakeTransport : IAeroxTransport
    {
        public readonly Queue<byte[]> Replies = new Queue<byte[]>();
        public readonly List<byte[]> Writes = new List<byte[]>();
        public bool Disposed;
        public void WriteOutputReport(byte[] payload) { Writes.Add((byte[])payload.Clone()); }
        public bool TryReadInputReport(out byte[] payload, int timeoutMs)
        {
            payload = Replies.Count > 0 ? Replies.Dequeue() : null;
            return payload != null;
        }
        public void Dispose() { Disposed = true; }
    }
    static void Eq(object a, object b) { if (!Object.Equals(a,b)) throw new Exception("Expected " + b + ", got " + a); }
    static void Main()
    {
        Eq(BitConverter.ToString(AeroxProtocol.Dpi(100)), "6D-01-00-00");
        Eq(BitConverter.ToString(AeroxProtocol.Dpi(800)), "6D-01-00-09");
        Eq(BitConverter.ToString(AeroxProtocol.Dpi(18000)), "6D-01-00-D6");
        bool invalid = false; try { AeroxProtocol.Dpi(850); } catch (ArgumentException) { invalid = true; } Eq(invalid,true);
        int pct; bool charge;
        Eq(AeroxProtocol.TryBattery(new byte[] { 0xd2, 0x14 }, out pct, out charge), true); Eq(pct,95); Eq(charge,false);
        Eq(AeroxProtocol.TryBattery(new byte[] { 0xd2, 0x95 }, out pct, out charge), true); Eq(pct,100); Eq(charge,true);
        Eq(AeroxProtocol.TryBattery(new byte[] { 0xd2, 0 }, out pct, out charge), false);
        Eq(AeroxProtocol.TryBattery(new byte[] { 0x40, 0xff }, out pct, out charge), false);
        var actions = new [] { ButtonAction.LeftClick, ButtonAction.RightClick, ButtonAction.MiddleClick, ButtonAction.Back, ButtonAction.KeyA, ButtonAction.DpiCycle, ButtonAction.ScrollUp, ButtonAction.ScrollDown };
        var maps = new List<ButtonMapping>(); for (int i=0; i<8; i++) maps.Add(new ButtonMapping { ButtonIndex=i+1, Action=actions[i] });
        byte[] p = AeroxProtocol.Buttons(maps); Eq(p.Length,41); Eq(p[0],(byte)0x6a); Eq(p[1],(byte)1); Eq(p[21],(byte)0x51); Eq(p[22],(byte)0x04); Eq(p[26],(byte)0x30); Eq(p[31],(byte)0x31); Eq(p[36],(byte)0x32);
        maps[0].Action=ButtonAction.None; invalid=false; try { AeroxProtocol.Buttons(maps); } catch(ArgumentException) { invalid=true; } Eq(invalid,true);
        var hid = new FakeTransport();
        hid.Replies.Enqueue(new byte[] { 0x40, 0xff });
        hid.Replies.Enqueue(new byte[] { 0x61, 0x00 });
        hid.Replies.Enqueue(new byte[] { 0x51, 0x00 });
        Eq(DeviceService.Exchange(hid, new byte[] { 0x51, 0 }, 2, 100)[0], (byte)0x51);
        Eq(hid.Writes.Count, 1); Eq(hid.Writes[0][0], (byte)0x51); Eq(hid.Writes[0][1], (byte)0x00);
        var retry = new FakeTransport();
        retry.Replies.Enqueue(null);
        retry.Replies.Enqueue(new byte[] { 0x6d, 0 });
        Eq(DeviceService.Exchange(retry, new byte[] { 0x6d, 1, 0, 0x0b }, 4, 100)[0], (byte)0x6d);
        Eq(retry.Writes.Count, 2);
        var missing = new FakeTransport();
        Eq(DeviceService.Exchange(missing, new byte[] { 0x51, 0 }, 2, 100), null);
        Eq(missing.Writes.Count, 2);
        var setting = new FakeTransport(); setting.Replies.Enqueue(new byte[] { 0x6d, 0 });
        var save = new FakeTransport(); save.Replies.Enqueue(new byte[] { 0x51, 0 });
        var handles = new Queue<FakeTransport>(); handles.Enqueue(setting); handles.Enqueue(save);
        string error;
        Eq(DeviceService.WriteSettingCore(delegate { return handles.Dequeue(); }, new byte[] { 0x6d, 1, 0, 0x0b }, out error), true);
        Eq(setting.Disposed, true); Eq(save.Disposed, true);
        Eq(setting.Writes[0][0], (byte)0x6d); Eq(save.Writes[0][0], (byte)0x51); Eq(handles.Count, 0);
        var noSettingAck = new FakeTransport(); int opens = 0;
        Eq(DeviceService.WriteSettingCore(delegate { opens++; return noSettingAck; }, new byte[] { 0x6d }, out error), false);
        Eq(opens, 1); Eq(noSettingAck.Writes.Count, 4);
        byte[][] on = AeroxProtocol.Lighting(true), off = AeroxProtocol.Lighting(false);
        Eq(BitConverter.ToString(on[0]), "67-01-00"); Eq(BitConverter.ToString(on[1]), "62-FF");
        Eq(BitConverter.ToString(on[2]), "63-0F-01-00-00-00-00-00");
        Eq(BitConverter.ToString(off[0]), "67-00-00"); Eq(BitConverter.ToString(off[1]), "63-00-01-00-00-00-00-00");
        var lightingHandles = new Queue<FakeTransport>();
        foreach (byte[] command in on) { var h = new FakeTransport(); h.Replies.Enqueue(new byte[] { command[0], 0 }); lightingHandles.Enqueue(h); }
        var lightingSave = new FakeTransport(); lightingSave.Replies.Enqueue(new byte[] { 0x51, 0 }); lightingHandles.Enqueue(lightingSave);
        Eq(DeviceService.WriteSettingsCore(delegate { return lightingHandles.Dequeue(); }, on, out error), true);
        Eq(lightingHandles.Count, 0); Eq(lightingSave.Writes[0][0], (byte)0x51);
        var first = new FakeTransport(); first.Replies.Enqueue(new byte[] { 0x67, 0 });
        var second = new FakeTransport();
        var partialHandles = new Queue<FakeTransport>(); partialHandles.Enqueue(first); partialHandles.Enqueue(second);
        Eq(DeviceService.WriteSettingsCore(delegate { return partialHandles.Dequeue(); }, on, out error), false);
        Eq(partialHandles.Count, 0); Eq(second.Writes.Count, 4);
        Eq(error.Contains("一部"), true);
        Console.WriteLine("Protocol tests passed.");
    }
}
