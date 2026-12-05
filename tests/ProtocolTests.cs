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
        var duplicateMaps = new List<ButtonMapping>();
        for (int i=0; i<8; i++) duplicateMaps.Add(new ButtonMapping { ButtonIndex=i+1, Action=i==0 ? ButtonAction.LeftClick : ButtonAction.RightClick });
        duplicateMaps[7].ButtonIndex=7; invalid=false; try { AeroxProtocol.Buttons(duplicateMaps); } catch(ArgumentException) { invalid=true; } Eq(invalid,true);
        var malformedMaps = new List<ButtonMapping>();
        for (int i=0; i<8; i++) malformedMaps.Add(new ButtonMapping { ButtonIndex=i+1, Action=i==0 ? ButtonAction.LeftClick : ButtonAction.RightClick });
        malformedMaps[7].ButtonIndex=9; invalid=false; try { AeroxProtocol.Buttons(malformedMaps); } catch(ArgumentException) { invalid=true; } Eq(invalid,true);
        malformedMaps[7].ButtonIndex=8; malformedMaps[7].Action=(ButtonAction)999; invalid=false;
        try { AeroxProtocol.Buttons(malformedMaps); } catch(ArgumentException) { invalid=true; } Eq(invalid,true);

        HidTransport.HidDeviceInfo selected;
        Eq(DeviceService.TrySelectDevice(new List<HidTransport.HidDeviceInfo>(), out selected), false); Eq(selected, null);
        var soleDevice = new HidTransport.HidDeviceInfo("device-a", HidTransport.VendorId, HidTransport.WirelessProductId, HidTransport.ConfigurationUsagePage, 1, 65, 65, 0);
        Eq(DeviceService.TrySelectDevice(new List<HidTransport.HidDeviceInfo> { soleDevice }, out selected), true); Eq(selected, soleDevice);
        var anotherDevice = new HidTransport.HidDeviceInfo("device-b", HidTransport.VendorId, HidTransport.WirelessDragonLoreProductId, HidTransport.ConfigurationUsagePage, 1, 65, 65, 0);
        Eq(DeviceService.TrySelectDevice(new List<HidTransport.HidDeviceInfo> { soleDevice, anotherDevice }, out selected), false); Eq(selected, null);
        Eq(HidTransport.IsSupportedCollection(HidTransport.VendorId, HidTransport.WirelessProductId, HidTransport.ConfigurationUsagePage, 1, 65, 65), true);
        Eq(HidTransport.IsSupportedCollection(HidTransport.VendorId, HidTransport.WirelessDragonLoreProductId, HidTransport.ConfigurationUsagePage, 1, 65, 65), true);
        Eq(HidTransport.IsSupportedCollection(0x9999, HidTransport.WirelessProductId, HidTransport.ConfigurationUsagePage, 1, 65, 65), false);
        Eq(HidTransport.IsSupportedCollection(HidTransport.VendorId, 0x9999, HidTransport.ConfigurationUsagePage, 1, 65, 65), false);
        Eq(HidTransport.IsSupportedCollection(HidTransport.VendorId, HidTransport.WirelessProductId, 0x0001, 1, 65, 65), false);
        Eq(HidTransport.IsSupportedCollection(HidTransport.VendorId, HidTransport.WirelessProductId, HidTransport.ConfigurationUsagePage, 2, 65, 65), false);
        Eq(HidTransport.IsSupportedCollection(HidTransport.VendorId, HidTransport.WirelessProductId, HidTransport.ConfigurationUsagePage, 1, 64, 65), false);
        Eq(HidTransport.IsSupportedCollection(HidTransport.VendorId, HidTransport.WirelessProductId, HidTransport.ConfigurationUsagePage, 1, 65, 64), false);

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
        var acknowledgedSetting = new FakeTransport(); acknowledgedSetting.Replies.Enqueue(new byte[] { 0x6d, 0 });
        var missingSaveAck = new FakeTransport(); int saveOpens = 0;
        var missingSaveHandles = new Queue<FakeTransport>(); missingSaveHandles.Enqueue(acknowledgedSetting); missingSaveHandles.Enqueue(missingSaveAck);
        Eq(DeviceService.WriteSettingCore(delegate { saveOpens++; return missingSaveHandles.Dequeue(); }, new byte[] { 0x6d, 1, 0, 0x0b }, out error), false);
        Eq(saveOpens, 2); Eq(missingSaveAck.Writes.Count, 3); Eq(error.Contains("保存の応答"), true); Eq(error.Contains("保存された可能性"), true);
        var saveStageSetting = new FakeTransport(); saveStageSetting.Replies.Enqueue(new byte[] { 0x6d, 0 }); int stageOpens = 0;
        Eq(DeviceService.WriteSettingCore(delegate { stageOpens++; if (stageOpens == 1) return saveStageSetting; throw new InvalidOperationException("save handle failure"); }, new byte[] { 0x6d, 1, 0, 0x0b }, out error), false);
        Eq(stageOpens, 2); Eq(saveStageSetting.Disposed, true); Eq(error.Contains("保存の通信中"), true); Eq(error.Contains("save handle failure"), true);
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
        var lightingOffHandles = new Queue<FakeTransport>(); var lightingOffSequence = new List<FakeTransport>();
        foreach (byte[] command in off) { var h = new FakeTransport(); h.Replies.Enqueue(new byte[] { command[0], 0 }); lightingOffHandles.Enqueue(h); lightingOffSequence.Add(h); }
        var lightingOffSave = new FakeTransport(); lightingOffSave.Replies.Enqueue(new byte[] { 0x51, 0 }); lightingOffHandles.Enqueue(lightingOffSave);
        Eq(DeviceService.WriteSettingsCore(delegate { return lightingOffHandles.Dequeue(); }, off, out error), true);
        Eq(lightingOffHandles.Count, 0);
        Eq(lightingOffSequence[0].Writes[0][0], (byte)0x67); Eq(lightingOffSequence[0].Writes[0][1], (byte)0x00); Eq(lightingOffSequence[0].Writes[0][2], (byte)0x00);
        Eq(lightingOffSequence[1].Writes[0][0], (byte)0x63); Eq(lightingOffSequence[1].Writes[0][1], (byte)0x00); Eq(lightingOffSequence[1].Writes[0][2], (byte)0x01);
        Eq(lightingOffSequence[1].Writes[0][3], (byte)0x00); Eq(lightingOffSequence[1].Writes[0][7], (byte)0x00);
        Eq(lightingOffSave.Writes[0][0], (byte)0x51); Eq(lightingOffSave.Writes[0][1], (byte)0x00);
        for (int i=2; i<lightingOffSave.Writes[0].Length; i++) Eq(lightingOffSave.Writes[0][i], (byte)0x00);
        var first = new FakeTransport(); first.Replies.Enqueue(new byte[] { 0x67, 0 });
        var second = new FakeTransport();
        var partialHandles = new Queue<FakeTransport>(); partialHandles.Enqueue(first); partialHandles.Enqueue(second);
        Eq(DeviceService.WriteSettingsCore(delegate { return partialHandles.Dequeue(); }, on, out error), false);
        Eq(partialHandles.Count, 0); Eq(second.Writes.Count, 4);
        Eq(error.Contains("一部"), true);
        Console.WriteLine("Protocol tests passed.");
    }
}
